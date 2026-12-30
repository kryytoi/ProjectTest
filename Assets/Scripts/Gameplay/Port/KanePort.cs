using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using ProjectTest.Menu;
using ProjectTest.Mobile;

namespace ProjectTest.Gameplay {
 [Serializable] public sealed class KaneState{
    public float hp=5000,drone=140;
    public bool unlocked,engaged;
    public float[] sentries={500,500,500,500};
 }
 public sealed partial class KanePort:MonoBehaviour{
    // Match the centre and yaw of the two outer deck corners of P2_KanePort_02.
    static readonly Vector3 Tip=new(-574.975f,5.97f,752.835f);
    public static readonly Quaternion Bearing=Quaternion.Euler(0,-21f,0);
    public static readonly Vector3 Entrance=Tip+Bearing*new Vector3(0,.045f,11.4f);
    public static Vector3 PointAt(float x,float y,float z)=>Entrance+Bearing*new Vector3(x,y,z);
    public static event Action<Vector3> Defeated;
    public static bool Restricted(Vector3 pos){
        var d=Quaternion.Inverse(Bearing)*(pos-Entrance);return Mathf.Abs(d.x)<22 && d.z>-14 && d.z<81;
    }
    static KanePort current;
    public PortTarget Boss{get;private set;}
    public PortTarget Drone{get;private set;}
    public PortTarget[] Guns{get;}=new PortTarget[4];
    public bool Open{get;private set;}
    KaneState state;
    Transform dock,bridge,lever,doorA,doorB;
    readonly Transform[] props=new Transform[4];
    readonly float[] cooldown=new float[4];
    readonly List<Mesh> owned=new();
    Material steel,glass;
    Texture2D grain;
    Transform player;
    CoastVitals vitals;
    CharacterController body;
    Animation gait;
    PlayerEquipmentView gear;
    float moveAt,openDoor,fire,death=-1,check,droneTurn;
    int burst,lastHP=-1;
    public static string Prompt(Vector3 p)=>current && !current.state.unlocked && (p-PointAt(-1.28f,0,0)).sqrMagnitude<7 ? "Опустить мост К-17":null;
    public static bool Pull(Vector3 p){
        if(Prompt(p)==null)return false;
        if(SharedCoast.Visiting)return SharedCoast.Request(new CoastRequest{op="lever"});
        current.state.unlocked=true;current.moveAt=Time.time+1;
        ImpactSounds.Switch(Entrance);
        current.GetComponent<CoastSession>().Save();
        return true;
    }
    public void Prepare(CoastPlayerState saved){
        current=this;state=saved.port;
        if(state.sentries==null||state.sentries.Length!=4)state.sentries=new float[]{500,500,500,500};
        dock=new GameObject("К-17 • Порт Кейна").transform;dock.SetParent(transform,false);dock.SetPositionAndRotation(Entrance,Bearing);
        Open=state.unlocked;
        steel=new Material(Resources.Load<Shader>("Scorpion/Finish"));
        grain=ScorpionSkin.PortGrain();steel.SetTexture("_BaseMap",grain);
        glass=new Material(Resources.Load<Shader>("Port/Prism"));
        using var r=new BinaryReader(new GZipStream(new MemoryStream(Resources.Load<TextAsset>("Port/K17").bytes,false),CompressionMode.Decompress));
        Vector3 Point()=>new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
        int sectors=r.ReadInt32();
        for(int j=0;j<sectors;j++){
            var name=System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadByte()));
            var go=new GameObject(name);go.layer=CoastRules.ShellLayer;
            var t=go.transform;t.SetParent(dock,false);t.localPosition=Point();
            int n=r.ReadInt32();Vector3[] v=new Vector3[n],norm=new Vector3[n];Color32[] c=new Color32[n];Vector2[] uv=new Vector2[n];
            for(int i=0;i<n;i++){
                v[i]=Point();norm[i]=new Vector3(r.ReadInt16(),r.ReadInt16(),r.ReadInt16())/32767;
                c[i]=new Color32(r.ReadByte(),r.ReadByte(),r.ReadByte(),r.ReadByte());
                uv[i]=new Vector2(v[i].x+v[i].z*.71f,v[i].y+v[i].z*.46f);
            }
            Mesh mesh=new Mesh{name="K17/"+name};owned.Add(mesh);
            if(n>=65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices=v;mesh.normals=norm;mesh.colors32=c;mesh.uv=uv;
            bool pane=false;
            for(int s=0;s<2;s++){
                int length=r.ReadInt32();if(length==0)continue;
                int[] ix=new int[length];for(int i=0;i<length;i++)ix[i]=r.ReadInt32();
                mesh.subMeshCount=s+1;mesh.SetTriangles(ix,s);pane=s==1;
            }
            mesh.UploadMeshData(true);go.AddComponent<MeshFilter>().sharedMesh=mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials=pane?new[]{steel,glass}:new[]{steel};
            int boxes=r.ReadInt32();for(int k=0;k<boxes;k++){var box=go.AddComponent<BoxCollider>();box.center=Point();box.size=Point();}
            switch(name){
                case "Bridge":bridge=t;break;
                case "Switch":lever=t;break;
                case "Shutter-1":doorA=t;break;
                case "Shutter1":doorB=t;break;
                case "Sentry":case "Sniper":
                    int id=name=="Sniper"?2:0;
                    // Clone the bare mesh first. Cloning the equipped left gun
                    // copied its PortTarget and made right-side hits damage the left.
                    var mirror=Instantiate(t,dock,false);
                    for(int i=0;i<2;i++){
                        Transform gun=i==0?t:mirror;
                        if(i==1)gun.localPosition=Vector3.Scale(gun.localPosition,new Vector3(-1,1,1));
                        var hitbox=gun.gameObject.AddComponent<BoxCollider>();
                        hitbox.size=new Vector3(1.02f,.88f,1.04f);
                        var tube=gun.gameObject.AddComponent<BoxCollider>();
                        tube.center=new Vector3(0,0,id==0?-.75f:-1f);
                        tube.size=new Vector3(.28f,.29f,id==0?.58f:1.04f);
                        CoastHardware.Make("K17 optics",gun,Vector3.zero);
                        Guns[id+i]=Target(gun,id+i);
                    }break;
                case "Drone":
                    go.AddComponent<SphereCollider>().radius=.48f;Drone=Target(t,4);break;
                case "Blade":
                    for(int i=0;i<4;i++){
                        var blade=props[i]=i==0?t:Instantiate(t,dock,false);
                        blade.SetParent(Drone.transform,false);blade.localPosition=new Vector3(i%2==0?.46f:-.46f,.19f,i<2?.44f:-.44f);
                    }break;
            }
        }
        // Quay equipment stays outside the central drive lane, observation glass
        // and tower ladders. The dock parent streams the visual and collision together.
        void OnDeck(string model,float x,float z,float yaw){
            var equipment=CoastHardware.Make(model,dock,new Vector3(x,.012f,z),true);
            equipment.localRotation=Quaternion.Euler(0,yaw,0);
        }
        foreach(int side in new[]{-1,1}){
            OnDeck("Dock cleats",side*14.35f,34,90);
            OnDeck("Dock cleats",side*14.35f,52,90);
            OnDeck("Service mast",side*13.9f,56,180);
            OnDeck("Caged tank",side*13.7f,65,-side*90);
            OnDeck("Caged tank",side*13.7f,66.65f,-side*90);
            OnDeck("Manifold",side*9.5f,68,-side*90);
        }
        OnDeck("Cable reel",-12.2f,37.75f,-23);
        OnDeck("Cable reel",-13.6f,40,30);
        OnDeck("Service mast",-12.77f,47.94f,145);
        OnDeck("Manifold",12.17f,49,-90);
        SetBridge(Open?1:0);openDoor=state.engaged?1:0;Doors();
        Drone.gameObject.SetActive(state.engaged && state.drone>0 && state.hp>0);
        var glow=new GameObject("Under glass").AddComponent<Light>();glow.transform.SetParent(dock,false);glow.transform.localPosition=new Vector3(-8,-.4f,43.5f);
        glow.type=LightType.Point;glow.range=5;glow.color=new Color(.39f,.55f,.52f);glow.intensity=1.3f;
        dock.gameObject.SetActive((saved.position-Entrance).sqrMagnitude<300*300);
    }
    PortTarget Target(Transform t,int id){
        t.gameObject.layer=0;
        var target=t.gameObject.AddComponent<PortTarget>();target.port=this;target.slot=id;
        t.gameObject.SetActive(Health(id)>0);
        return target;
    }
    public void Stream(Vector3 p){
        bool active=(p-PointAt(0,0,36)).sqrMagnitude<290*290 || (SharedCoast.OwnerOnline && SharedCoast.Other && (SharedCoast.Other.position-PointAt(0,0,36)).sqrMagnitude<184*184);
        if(dock && dock.gameObject.activeSelf!=active)dock.gameObject.SetActive(active);
    }
    void SetBridge(float t){
        bridge.localRotation=Quaternion.Euler(-71*(1-t),0,0);
        lever.localRotation=Quaternion.Euler(state.unlocked?45:-24,0,0);
    }
    void Doors(){
        float x=.738f+Mathf.SmoothStep(0,1.52f,openDoor);
        doorA.localPosition=new Vector3(-x,0,62);doorB.localPosition=new Vector3(x,0,62);
    }
    public void Bind(PlayerInventory bag,CoastVitals hud){player=bag.transform;vitals=hud;}
    internal float Health(int slot)=>slot==5?state.hp:slot==4?state.drone:state.sentries[slot];
    internal void Strike(int id,float amount){
        if((id>=4 && !Open) || Health(id)<=0)return;
        float rest=Mathf.Max(Health(id)-amount,0);
        if(id==5)state.hp=rest;
        else if(id==4)state.drone=rest;
        else state.sentries[id]=rest;
        if(rest>0){if(id<4)GameplayEffects.Chips(Guns[id].transform.position,Vector3.up,true);return;}
        var actor=id==5?Boss:id==4?Drone:Guns[id];
        var p=actor.transform.position;
        GameplayEffects.Chips(p,Vector3.up,true);
        if(id==5){
            vitals.BossLabel("");death=Time.time;
            body.enabled=false;gear.enabled=false;gait.Stop();
            Drone.gameObject.SetActive(false);
            Defeated?.Invoke(p);
        }else actor.gameObject.SetActive(false);
        GetComponent<CoastSession>().Save();
    }
    void Spawn(){
        var pawn=new GameObject("Кейн").transform;pawn.SetParent(dock,false);pawn.localPosition=new Vector3(0,.04f,66);pawn.localRotation=Quaternion.Euler(0,180,0);
        body=pawn.gameObject.AddComponent<CharacterController>();body.radius=.35f;body.height=1.86f;body.center=Vector3.up*.94f;
        Boss=Target(pawn,5);
        var visual=new GameObject("Костюм К-17").transform;visual.SetParent(pawn,false);
        var model=PlayerIdleAnimation.TryBuild(visual);
        gait=model.GetComponent<Animation>();gait.cullingType=AnimationCullingType.AlwaysAnimate;gait.Sample();
        visual.gameObject.AddComponent<ScorpionSkin>().FitKane(model.GetComponent<MaleTextureClothing>());
        gear=visual.gameObject.AddComponent<PlayerEquipmentView>();gear.Guard(visual,"arx",null);
        Drone.gameObject.SetActive(state.drone>0);fire=Time.time+1.9f;
    }
    bool Sees(Vector3 start,Vector3 end)=>!Physics.Linecast(start,end,CoastRules.FloorMask,QueryTriggerInteraction.Ignore);
    void Fire(Vector3 start,Vector3 end,float damage){
        var delta=end-start;
        if(Physics.Raycast(start,delta.normalized,out var hit,delta.magnitude+.6f,~0,QueryTriggerInteraction.Ignore)){
            end=hit.point;
            if(SharedCoast.HitPlayer(hit.transform,player))SharedCoast.Hurt(hit.transform,vitals,damage,ArmorSlot.Chestplate,start);
        }
        CoastAudio.Fire(start);GameplayEffects.Tracer(start,end);GameplayEffects.Flash(start);
    }
    void Flight(Vector3 eye,float dt){
        if(!Drone.gameObject.activeSelf)return;
        var t=Drone.transform;var v=eye-t.position;
        foreach(var blade in props)blade.Rotate(0,dt*1960,0);
        t.rotation=Quaternion.LookRotation(-v.normalized);
        if(v.sqrMagnitude<1.6f && Sees(t.position,eye)){
            SharedCoast.Hurt(SharedCoast.Nearer(t.position,player),vitals,35,ArmorSlot.None,t.position);GameplayEffects.Flash(t.position);
            Strike(4,999);return;
        }
        if(v.sqrMagnitude>16)v.y+=1.55f+Mathf.Sin(Time.time*3)*.33f;
        if(Physics.SphereCast(t.position,.31f,v.normalized,out _,1,CoastRules.FloorMask,QueryTriggerInteraction.Ignore)){
            droneTurn=Time.time+.31f;v=Vector3.up;
        }else if(Time.time<droneTurn)v.y+=2;
        t.position+=v.normalized*5.7f*dt;
    }
    void Update(){
        if(!player)return;
        float t=Time.time,dt=Mathf.Min(Time.deltaTime,.08f);
        if(t>=check){check=t+.4f;Stream(player.position);}
        if(SharedCoast.Visiting){MirrorKane(dt);return;}
        if(!Open && state.unlocked){
            float k=Mathf.Clamp01((t-moveAt)/4);
            SetBridge(Mathf.SmoothStep(0,1,k));
            if(k>=1){Open=true;ImpactSounds.Switch(PointAt(0,0,30));}
        }
        if(!Open || !dock.gameObject.activeSelf)return;
        if(death>=0 && Boss){var q=Mathf.SmoothStep(0,1,(t-death)/.84f);Boss.transform.GetChild(0).localRotation=Quaternion.Euler(87*q,0,0);if(q>=1)Boss.gameObject.SetActive(false);}
        var focus=SharedCoast.Nearer(Boss?Boss.transform.position:PointAt(0,0,52),player);
        var loc=dock.InverseTransformPoint(focus.position);
        var eye=focus.position+Vector3.up*1.18f;
        bool inside=loc.z>29 && loc.z<74 && Mathf.Abs(loc.x)<16 && loc.y>-.6f;
        if(!inside && lastHP!=-1){lastHP=-1;vitals.BossLabel("");}
        for(int i=0;i<4;i++){
            if(!Guns[i].gameObject.activeSelf||loc.z<7||loc.z>82 || Mathf.Abs(loc.x)>23)continue;
            var mount=Guns[i].transform; Vector3 delta=eye-mount.position;
            if(delta.sqrMagnitude>58*58)continue;
            mount.rotation=Quaternion.RotateTowards(mount.rotation,Quaternion.LookRotation(-delta),dt*130);
            if(t<cooldown[i] || Vector3.Dot(-mount.forward,delta.normalized)<.97f)continue;
            cooldown[i]=t+.19f;
            Vector3 muzzle=mount.position-mount.forward*(i<2?1.09f:1.6f);
            if(!Sees(mount.position,eye)||!Sees(muzzle,eye))continue;
            cooldown[i]=t+(i<2?.62f:3.3f);
            portSalvo=((portSalvo&~3)+4)|i;
            Fire(muzzle,eye+UnityEngine.Random.insideUnitSphere*(i<2?.65f:.26f),i<2?5:18);
        }
        if(state.hp<=0)return;
        if(!inside){if(Boss)PlayerIdleAnimation.ApplyStride(gait,0,3,false);return;}
        if(!state.engaged){state.engaged=true;GetComponent<CoastSession>().Save();}
        if(openDoor<1){openDoor=Mathf.Min(1,openDoor+dt);Doors();return;}
        if(!Boss)Spawn();
        int hp=Mathf.CeilToInt(state.hp);
        if((player.position-PointAt(0,0,52)).sqrMagnitude>35*35){if(lastHP!=-1)vitals.BossLabel("");lastHP=-1;}
        else if(lastHP!=hp){
            lastHP=hp;
            vitals.BossHealth("КЕЙН",hp,5);
        }
        Flight(eye,dt);
        var pawn=Boss.transform;
        var flat=focus.position-pawn.position;flat.y=0;
        bool exiting=pawn.localPosition.z>60;
        var path=exiting?dock.TransformPoint(0,0,58)-pawn.position:flat;
        path.y=0;
        if(path.sqrMagnitude>.04f)pawn.rotation=Quaternion.RotateTowards(pawn.rotation,Quaternion.LookRotation(path),dt*220);
        var step=exiting||flat.magnitude>7?path.normalized*(exiting?2.45f:3.25f):pawn.right*Mathf.Sin(t*1.3f)*1.1f;
        step=dock.InverseTransformDirection(step);
        if(Mathf.Abs(pawn.localPosition.x)>14 && step.x*pawn.localPosition.x>0)step.x=0;
        if(pawn.localPosition.z<31 && step.z<0)step.z=0;
        step=dock.TransformDirection(step);
        body.Move((step-Vector3.up*3)*dt);PlayerIdleAnimation.ApplyStride(gait,new Vector2(body.velocity.x,body.velocity.z).magnitude,3,false);
        if(t<fire || exiting || !Sees(pawn.position+Vector3.up*1.45f,eye))return;
        if(flat.magnitude<1.9f){SharedCoast.Hurt(focus,vitals,16,ArmorSlot.Chestplate,pawn.position);fire=t+1.5f;}
        else{
            shotNumber++;gear.Recoil();Fire(gear.MuzzlePosition,eye+UnityEngine.Random.insideUnitSphere*.39f,9);
            fire=t+(++burst%3==0?1.8f:.19f);
        }
    }
    void OnDestroy(){
        if(current==this)current=null;
        foreach(var m in owned)Destroy(m);
        if(steel)Destroy(steel);if(glass)Destroy(glass);if(grain)Destroy(grain);
    }
 }
}
