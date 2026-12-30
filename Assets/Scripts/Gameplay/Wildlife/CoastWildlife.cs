using System;
using System.Collections.Generic;
using UnityEngine;
namespace ProjectTest.Gameplay
{
    public enum WildKind { Cow, Hen, Horse, Lion, Lioness }
    public sealed partial class CoastWildlife : MonoBehaviour
    {
        public static CoastWildlife Instance {get; private set;}
        public static Action<Transform,string,bool> Voice;
        public static Action<Transform,bool> Hoof;
        public Transform Player {get;private set;}
        internal CoastVitals Vitals;
        [Serializable] public class Entry {
            public int id;public WildKind kind;
            public Vector3 home,point;
            public bool saddled;
            public long respawn;
            public float yaw,hp;
            [NonSerialized] public WildAnimal actor;
        }
        [Serializable] public class Herd { public List<Entry> list=new List<Entry>(); }
        readonly Dictionary<WildKind,AnimalSkin> skins=new();
        Material material;
        Herd herd;
        float tick;
        const string FileName="wildlife.json";
        public void Bind(Transform player,CoastVitals vitals){
            Player=player;Vitals=vitals;Instance=this;
            material=new Material(Resources.Load<Shader>("Wildlife/Coat")){name="Coast animal coat"};
            herd=CoastRules.Read<Herd>(FileName);
            herd.list??=new List<Entry>();
            if(SharedCoast.Visiting)return;
            if(herd.list.Count==0){
                // Group centres in Unity metres. The source has no desert biome:
                // lions use the open dry southern lowlands, away from the starter village.
                void Group(WildKind k,int n,float x,float z){
                    for(int i=0;i<n;i++){
                        float a=i*2.4f;var p=new Vector3(x+Mathf.Cos(a)*i*2,0,z+Mathf.Sin(a)*i*2);
                        herd.list.Add(new Entry{id=herd.list.Count,kind=k,home=p,point=p,yaw=herd.list.Count*137.5f%360});
                    }
                }
                Group(WildKind.Horse,1,1301,777);
                Group(WildKind.Hen,3,1269,793);Group(WildKind.Cow,2,1282,823);
                Group(WildKind.Hen,3,1178,797);Group(WildKind.Hen,3,1148,749);
                Group(WildKind.Cow,3,1129,854);Group(WildKind.Horse,2,1102,705);
                Group(WildKind.Hen,3,598,42);Group(WildKind.Hen,2,557,7);
                Group(WildKind.Horse,2,681,52);Group(WildKind.Cow,3,665,119);
                Group(WildKind.Cow,3,840,518);Group(WildKind.Horse,2,941,487);
                Group(WildKind.Cow,2,1389,-175);Group(WildKind.Horse,2,1442,-214);
                Group(WildKind.Hen,3,118,670);Group(WildKind.Cow,3,223,705);
                Group(WildKind.Horse,3,76,727);Group(WildKind.Horse,2,-330,710);
                Group(WildKind.Cow,3,-1300,93);Group(WildKind.Horse,2,-1176,12);
                Group(WildKind.Horse,3,-591,-36);Group(WildKind.Cow,3,-552,13);
                Group(WildKind.Lion,1,965,1003);Group(WildKind.Lioness,2,958,1001);
                Group(WildKind.Lion,1,617,1016);Group(WildKind.Lioness,1,625,1012);
                Group(WildKind.Lioness,2,-226,946);Group(WildKind.Lion,1,-235,952);
                Group(WildKind.Lioness,2,257,1082);Group(WildKind.Lion,1,249,1086);
                Group(WildKind.Lioness,2,-397,735);Group(WildKind.Lion,1,-412,725);
            }
        }
        internal static bool Surface(Vector3 p,out RaycastHit hit){
            if(!Physics.Raycast(new Vector3(p.x,550,p.z),Vector3.down,out hit,580,1<<CoastRules.LandLayer,QueryTriggerInteraction.Ignore)
                ||hit.point.y<.38f||hit.normal.y<.88f)return false;
            return !Physics.Raycast(new Vector3(p.x,550,p.z),Vector3.down,550-hit.point.y+.07f,1<<4,QueryTriggerInteraction.Collide);
        }
        WildAnimal Wake(Entry e,bool test=false){
            for(int i=0;i<24;i++){
                float a=i*2.4f+e.id;
                var p=e.point+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*(i*.68f);
                if(!Surface(p,out var ground))continue;
                p=ground.point;
                if(!test&&!e.saddled&&(CoastWorld.Instance.OnRoad(p)||CoastLootSystem.IsRestricted(p)))continue;
                float r=e.kind==WildKind.Hen?.24f:.83f;
                if(Physics.CheckCapsule(p+Vector3.up*(r+.12f),p+Vector3.up*(r+.58f),r,~(1<<CoastRules.LandLayer),QueryTriggerInteraction.Ignore))continue;
                if(!skins.TryGetValue(e.kind,out var skin))skins[e.kind]=skin=new AnimalSkin(e.kind);
                e.point=p;
                var go=new GameObject(e.kind+" / "+e.id);
                go.transform.SetParent(transform,false);
                go.transform.SetPositionAndRotation(p,Quaternion.Euler(0,e.yaw,0));
                e.actor=go.AddComponent<WildAnimal>();e.actor.Bind(this,e,skin.Attach(go.transform,material));
                return e.actor;
            }
            return null;
        }
        public WildAnimal Spawn(WildKind kind,Vector3 point){
            var entry=new Entry{id=herd.list.Count,kind=kind,home=point,point=point};
            var animal=Wake(entry,true);
            if(animal)herd.list.Add(entry);
            return animal;
        }
        public WildAnimal NearestHorse(Vector3 point,float range=2.8f){
            WildAnimal nearest=null;
            if(herd==null)return null;
            float best=range*range;
            foreach(var e in herd.list){
                if(e.kind!=WildKind.Horse||!e.actor||!e.actor.Alive)continue;
                float d=(point-e.actor.transform.position).sqrMagnitude;
                if(d>=best||Physics.Linecast(point+Vector3.up,e.actor.transform.position+Vector3.up,CoastRules.FloorMask,QueryTriggerInteraction.Ignore))continue;
                best=d;nearest=e.actor;
            }
            return nearest;
        }
        public void Noise(Vector3 source,float radius){
            if(herd==null)return;
            foreach(var e in herd.list)if(e.actor&&(e.actor.transform.position-source).sqrMagnitude<radius*radius)e.actor.Startle(source);
        }
        void Update(){
            if(!Player||SharedCoast.Visiting||Time.time<tick)return;
            tick=Time.time+.37f;
            var pos=Player.position;
            int budget=SharedCoast.Other?18:10;
            float Distance(Vector3 p)=>SharedCoast.Other?Mathf.Min((SharedCoast.Other.position-p).sqrMagnitude,(pos-p).sqrMagnitude):(pos-p).sqrMagnitude;
            int spawned=0,count=0;
            foreach(var e in herd.list){
                if(!e.actor)continue;
                if(!e.actor.Mounted&&Distance(e.actor.transform.position)>105*105){
                    e.actor.Sync();Destroy(e.actor.gameObject);e.actor=null;
                }else count++;
            }
            if(count>=budget)return;
            foreach(var e in herd.list){
                if(e.actor||e.respawn>CoastRules.Now|| Distance(e.point)>86*86)continue;
                if(Wake(e)){if(++spawned>=2||++count>=budget)break;}
            }
        }
        public void Save(){
            if(herd==null)return;
            foreach(var e in herd.list)if(e.actor)e.actor.Sync();
            CoastRules.Write(FileName,herd);
        }
        void OnDisable(){if(Instance==this){Save();Instance=null;}}
        void OnDestroy(){
            foreach(var entry in skins.Values)if(entry.mesh)Destroy(entry.mesh);
            if(material)Destroy(material);
        }
    }
}
