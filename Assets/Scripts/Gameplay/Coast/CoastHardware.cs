using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ProjectTest.Gameplay
{
    // One library per scene. Mesh instances and damage poses share the same resources.
    internal sealed class CoastHardware:MonoBehaviour
    {
        static CoastHardware current;
        readonly Dictionary<string,(Mesh mesh,Bounds[] boxes)> models=new();
        Material finish;
        Texture2D grain;
        public static Material Surface=>Current.finish;
        void LoadGrain(){
            var bytes=Resources.Load<TextAsset>("Outlands/Grain");
            grain=new Texture2D(512,512,TextureFormat.RGBA32,true,true){
                name="Timber stone and metal",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=2};
            grain.SetPixelData(bytes.bytes,0);
            grain.Apply(true,true);
            finish.SetTexture("_Workshop",grain);
            Resources.UnloadAsset(bytes);
        }
        static CoastHardware Current{
            get{
                if(!current){
                    current=new GameObject("Coastal workshops").AddComponent<CoastHardware>();
                    current.finish=new Material(Resources.Load<Shader>("Interiors/Surface")){enableInstancing=true};
                    current.LoadGrain();
                    current.Load("Hardware");
                }
                return current;
            }
        }
        bool panels;
        void Load(string file){
            var bytes=Resources.Load<TextAsset>("Outlands/"+file);
            using var reader=new BinaryReader(new MemoryStream(bytes.bytes,false));
            int count=reader.ReadInt32();
            for(int i=0;i<count;i++){
                string name=reader.Label();
                var mesh=CoastInteriors.Read(reader,name);
                var boxes=new Bounds[reader.ReadInt32()];
                for(int j=0;j<boxes.Length;j++)boxes[j]=new Bounds(reader.Vec(),reader.Vec());
                models.Add(name,(mesh,boxes));
            }
            Resources.UnloadAsset(bytes);
        }
        public static Transform Make(string name,Transform root,Vector3 position,bool collision=false){
            var pool=Current;
            if(name.StartsWith("Grade/") && !pool.panels){pool.Load("Panels");pool.panels=true;}
            if(!pool.models.TryGetValue(name,out var model))return null;
            var t=CoastInteriors.Place(root,model.mesh,pool.finish,position);
            if(collision)foreach(var bounds in model.boxes){
                var box=t.gameObject.AddComponent<BoxCollider>();box.center=bounds.center;box.size=bounds.size;
            }
            return t;
        }
        void OnDestroy(){
            foreach(var pair in models.Values)if(pair.mesh)Destroy(pair.mesh);
            if(finish)Destroy(finish);
            if(grain)Destroy(grain);
            if(current==this)current=null;
        }
    }

    public sealed partial class CoastTarget
    {
        Transform mount,barrel,wreck;
        float acquired=-1,nextSightCheck;
        bool tracking;
        public bool Tracking=>tracking;
        public Transform Barrel=>barrel;
        internal void RestoreMount(){
            if(!mount)return;
            mount.gameObject.SetActive(!Broken);
            wreck.gameObject.SetActive(Broken);
            if(Broken){acquired=-1;tracking=false;}
        }
        void EquipSentry(){
            mount=CoastHardware.Make("Pivot",transform,home);
            mount.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(new Vector3(-857,0,76.57f)-home,Vector3.up));
            barrel=CoastHardware.Make(slot%5==0?"Mortar":slot%5>=3?"Sniper":"Auto",mount,Vector3.zero);
            wreck=CoastHardware.Make("Burnt pivot",transform,home);
            gameObject.AddComponent<WalkerBar>();
            RestoreMount();
        }
        internal void Kick(){
            lastShot=Time.time;
            if(SharedCoast.Visiting){
                var origin=barrel.position+barrel.forward*(slot%5>=3?1.84f:1.34f);
                CoastAudio.Fire(origin);GameplayEffects.Flash(origin);
                GameplayEffects.Tracer(origin,SharedCoast.Nearer(home,front.Player).position+Vector3.up*1.17f);
            }
        }
        static readonly RaycastHit[] barrelHits=new RaycastHit[12];
        bool ClearBarrel(Vector3 muzzle){
            var v=muzzle-home;
            int n=Physics.RaycastNonAlloc(home,v.normalized,barrelHits,v.magnitude,CoastRules.FloorMask,QueryTriggerInteraction.Ignore);
            if(n==barrelHits.Length)return false;
            for(int i=0;i<n;i++)if(barrelHits[i].collider.GetComponentInParent<CoastTarget>()!=this)return false;
            return true;
        }
        void UpdateSentry(float time,float dt){
            if(!ActiveGun || !mount){tracking=false;acquired=-1;return;}
            var focus=SharedCoast.Nearer(home,front.Player);
            var aim=focus.position+Vector3.up*1.17f-home;
            if(aim.sqrMagnitude>range*range || aim.sqrMagnitude<.25f){
                tracking=false;acquired=-1;return;
            }
            var flat=Vector3.ProjectOnPlane(aim,Vector3.up);
            if(flat.sqrMagnitude>.001f)
                mount.rotation=Quaternion.RotateTowards(mount.rotation,Quaternion.LookRotation(flat),dt*115);
            float pitch=Mathf.Atan2(-aim.y,flat.magnitude)*Mathf.Rad2Deg;
            barrel.localRotation=Quaternion.RotateTowards(barrel.localRotation,Quaternion.Euler(Mathf.Clamp(pitch,-55,78),0,0),dt*95);
            barrel.localPosition=-(barrel.localRotation*Vector3.forward)*(.12f*Mathf.Clamp01(1-(time-lastShot)*6));
            if(time<nextSightCheck)return;
            nextSightCheck=time+.12f;
            float tube=slot%5>=3?1.84f:1.34f;
            Vector3 muzzle=barrel.position+barrel.forward*tube;
            tracking=Vector3.Dot(barrel.forward,aim.normalized)>.993f &&
                ClearBarrel(muzzle) &&
                !Physics.Linecast(muzzle,home+aim,CoastRules.FloorMask,QueryTriggerInteraction.Ignore);
            if(!tracking){acquired=-1;return;}
            if(acquired<0){acquired=time;next=time+.62f+.14f*(slot%5);}
            if(SharedCoast.Visiting || time<next || !front.ReserveShot(time))return;
            front.Fire(muzzle,power,slot%5>=3?.13f:.22f);
            Kick();front.SentShot(slot);
            next=time+(slot%5==0?3.15f:slot%5>=3?2.45f:1.32f)*(front.Healing?.75f:1);
        }
    }
    public sealed partial class CoastFront
    {
        float gunReady;
        internal int salvo;
#if UNITY_EDITOR
        public int ReviewShotCount=>salvo>>4;
#endif
        internal bool ReserveShot(float now){
            if(now<gunReady)return false;
            gunReady=now+(Healing?.19f:.34f);
            return true;
        }
        internal void SentShot(int slot)=>salvo=((salvo&~15)+16)|slot;
        internal void MirrorShot(int value){
            if(value==salvo)return;
            salvo=value;
            if(value!=0 && (value&15)<turrets.Length)turrets[value&15]?.Kick();
        }
    }
}
