using System;
using System.Collections.Generic;
using System.IO;
using ProjectTest.Menu;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectTest.Gameplay
{
    // One deterministic layout for solo, owner and visitor. Neither the active
    // renderer cells nor a player's current position seed world placement.
    public sealed partial class RoadEconomy
    {
        sealed class Derelict
        {
            public string kind;
            public Vector3 point,half;
            public Quaternion orientation;
            public Transform root;
            public MeshRenderer renderer;
            public MeshFilter filter;
            public bool allowed=true;
            public bool tall=>kind=="Watch";
            public bool vehicle=>kind=="Freighter"||kind=="Cistern"||kind=="Estate"||kind=="Wreck";
        }
        readonly List<Derelict> yard=new();
        readonly Dictionary<string,Mesh> steelwork=new();
        Material patina;
        CoastResources grove;
        static readonly string[] catalogue={"Freighter","Watch","Estate","Breaker","Cistern","Barrier","Shed","Wreck","Estate","Barrier","Shed","Cistern","Freighter","Breaker","Watch","Estate"};
        static float Roll(int seed){
            unchecked{
                uint a=(uint)seed+13271u;
                a^=a>>16;a*=0x7feb352du;a^=a>>15;a*=0x846ca68bu;a^=a>>16;
                return (a&0xffff)/65536f;
            }
        }
        static Vector3 Footprint(string key)=>key switch{
            "Breaker"=>new Vector3(1.37f,1.31f,1.16f),
            "Barrier"=>new Vector3(.84f,1.09f,2.77f),
            "Shed"=>new Vector3(2.51f,1.95f,2.04f),
            "Watch"=>new Vector3(1.8f,4.06f,2.65f),
            "Wreck"=>new Vector3(1.08f,.75f,2.19f),
            "Estate"=>new Vector3(1.08f,.88f,2.38f),
            _=>new Vector3(1.53f,1.64f,4.02f)
        };
        // With baked vertices we can share one material and mesh per model,
        // even for separate instances placed kilometres apart.
        void LoadSalvage(){
            var bytes=Resources.Load<TextAsset>("CoastLink/Scrapyard");
            using(var r=new BinaryReader(new MemoryStream(bytes.bytes,false))){
                int count=r.ReadInt32();
                for(int i=0;i<count;i++){
                    var name=r.Label();
                    steelwork.Add(name,CoastInteriors.Read(r,name));
                }
            }
            Resources.UnloadAsset(bytes);
            patina=new Material(Resources.Load<Shader>("CoastLink/Weather")){enableInstancing=true};
            patina.SetTexture("_Wear",Resources.Load<Texture2D>("CoastLink/Weathering"));
        }
        void DisposeSalvage(){
            foreach(var mesh in steelwork.Values)if(mesh)Destroy(mesh);
            steelwork.Clear();
            if(patina)Destroy(patina);
        }
        static bool Reserved(Vector3 p)=>CoastWorld.Instance.OnRoad(p)||CoastLootSystem.IsRestricted(p)||KanePort.Restricted(p);
        static bool HeightAt(Vector3 center,Vector3 offset,out float height){
            var p=center+offset;height=0;
            if(Reserved(p)||!Land(p,out var land))return false;
            height=land.y-center.y;
            return true;
        }
        bool ClearYard(Vector3 point,Quaternion bearing,Vector3 half){
            var inv=Quaternion.Inverse(bearing);
            foreach(var other in yard){
                var d=other.point-point;
                if(d.sqrMagnitude<15*15)return false;
            }
            foreach(var drum in sites){
                var d=inv*(drum.position-point);
                if(Mathf.Abs(d.x)<half.x+.62f && Mathf.Abs(d.z)<half.z+.62f)return false;
            }
            if(grove && grove.TouchesResource(point,inv,half))return false;
            return !Physics.CheckBox(point+Vector3.up*(half.y+.22f),half,bearing,1<<CoastRules.ShellLayer,QueryTriggerInteraction.Ignore);
        }
        bool Reserve(string key,Vector3 p,Vector3 ahead){
            if(Reserved(p)||!Land(p,out p))return false;
            Vector3 h=Footprint(key);
            var rot=Quaternion.LookRotation(ahead);
            var side=rot*Vector3.right*h.x;
            var front=rot*Vector3.forward*h.z;
            if(!HeightAt(p,front-side,out float fl)||!HeightAt(p,front+side,out float fr)||
               !HeightAt(p,-front-side,out float bl)||!HeightAt(p,-front+side,out float br)||
               !HeightAt(p,side,out float right)||!HeightAt(p,-side,out float left)||
               !HeightAt(p,front,out float nose)||!HeightAt(p,-front,out float rear))return false;
            float dx=((fr+br-fl-bl)*.25f+(right-left)*.5f)*.5f;
            float dz=((fl+fr-bl-br)*.25f+(nose-rear)*.5f)*.5f;
            bool house=key=="Watch"||key=="Shed";
            float flex=house?.25f:.145f;
            if(Mathf.Abs(fl+dx-dz)>flex||Mathf.Abs(fr-dx-dz)>flex||
               Mathf.Abs(bl+dx+dz)>flex||Mathf.Abs(br-dx+dz)>flex||
               Mathf.Abs(right-dx)>flex||Mathf.Abs(left+dx)>flex||
               Mathf.Abs(nose-dz)>flex||Mathf.Abs(rear+dz)>flex)return false;
            if(house){
                if(Mathf.Abs(dx)+Mathf.Abs(dz)>.23f)return false;
            }else{
                var up=rot*new Vector3(-dx/h.x,1,-dz/h.z).normalized;
                if(up.y<.975f)return false;
                rot=Quaternion.LookRotation(Vector3.ProjectOnPlane(ahead,up),up);
            }
            if(!ClearYard(p,rot,h))return false;
            float y=house?-.028f:Mathf.Min(.03f,(fl+fr+bl+br+right+left+nose+rear)*.09375f)-.025f;
            yard.Add(new Derelict{kind=key,point=p+Vector3.up*y,orientation=rot,half=h});
            return true;
        }
        void Shoulder(int seed,Vector3 p,Vector3 ahead,float width){
            string key=catalogue[(int)(Roll(seed+211)*catalogue.Length)];
            var extent=Footprint(key);
            for(int j=0;j<6;j++){
                int k=seed+j*17;
                Vector3 side=Vector3.Cross(ahead,Vector3.up)*(((j+seed)&1)==1?-1:1);
                bool building=key=="Watch"||key=="Shed"||key=="Breaker";
                float margin=key=="Barrier"?2.9f:building?6.6f:4.15f;
                var point=p+side*(width+margin+extent.x+Roll(k+2)*(building?9:4))+ahead*(Roll(k+3)-.5f)*22;
                Vector3 dir=building?-side:key=="Barrier"?Vector3.Cross(-side,Vector3.up):Roll(k+1)>.55f?ahead:-ahead;
                float skew=(Roll(k+4)-.5f)*(key=="Barrier"?9:38);
                if(Reserve(key,point,Quaternion.Euler(0,skew,0)*dir))return;
            }
        }
        // Only a cached old base can occupy a surveyed plot. Give that base
        // priority, including when rebuilding a visitor's world on first join.
        internal void PreserveBases(){
            var build=ConstructionSystem.Instance;
            if(!build || build.Structures==null)return;
            foreach(var plot in yard){
                if(!plot.allowed)continue;
                var inv=Quaternion.Inverse(plot.orientation);
                foreach(var piece in build.Structures){
                    var d=inv*(piece.position-plot.point);
                    if(Mathf.Abs(d.x)>plot.half.x+2 || Mathf.Abs(d.z)>plot.half.z+2)continue;
                    plot.allowed=false;
                    if(plot.root)plot.root.gameObject.SetActive(false);
                    break;
                }
            }
        }
        void SpawnSalvage(Derelict plot){
            if(!patina)LoadSalvage();
            var key=plot.kind;
            var root=plot.root=key=="Wreck"?RoadModels.Wreck(depot).transform:
                CoastInteriors.Place(depot,steelwork[key+"_L"],patina,Vector3.zero);
            root.name="Road / "+key;
            root.SetPositionAndRotation(plot.point,plot.orientation);
            plot.renderer=root.GetComponent<MeshRenderer>();
            plot.filter=root.GetComponent<MeshFilter>();
            void Solid(float x,float y,float z,float w,float h,float depth){
                var hit=root.gameObject.AddComponent<BoxCollider>();
                hit.center=new Vector3(x,y,z);hit.size=new Vector3(w,h,depth);
            }
            switch(key){
                case "Watch":
                    for(int i=-1;i<=1;i+=2){
                        Solid(i*1.29f,2.4f,0,.26f,4.76f,2.92f);
                        Solid(0,2.4f,i*1.23f,2.74f,4.6f,.2f);
                    }
                    Solid(0,2.36f,2.08f,.63f,4.52f,.24f);
                    Solid(0,4.86f,0,2.57f,1.02f,2.48f);
                    Solid(0,6.65f,0,3.04f,.43f,3.03f);
                    break;
                case "Shed":
                    Solid(-2.01f,1.22f,0,.22f,2.59f,3.16f);
                    Solid(2.01f,.64f,0,.23f,1.31f,3.16f);
                    Solid(1.86f,1.36f,1.04f,.57f,2.31f,.55f);
                    Solid(0,1.27f,-1.52f,4.18f,2.7f,.17f);
                    Solid(0,.66f,-1.04f,1.76f,1.35f,.86f);
                    Solid(0,2.87f,0,4.54f,.64f,3.48f);
                    break;
                case "Barrier":
                    Solid(-.151f,.44f,0,.36f,.81f,5.52f);
                    Solid(-.46f,1.3f,-1.81f,.23f,1.32f,.65f);
                    break;
                case "Breaker": Solid(0,1,0,2.42f,2.1f,1.69f);break;
                case "Wreck": Solid(0,.59f,0,1.76f,1.15f,3.98f);break;
                case "Estate":
                    Solid(0,.48f,0,1.76f,.86f,4.24f);
                    Solid(0,1.17f,-.41f,1.54f,.66f,2.83f);break;
                default:
                    Solid(0,.64f,0,2.43f,1.08f,7.36f);
                    Solid(0,2,2.61f,2.37f,1.76f,2.04f);
                    Solid(0,key=="Cistern"?2.02f:1.75f,-1.07f,2.31f,key=="Cistern"?1.94f:1.26f,4.9f);
                    break;
            }
        }
        void StreamSalvage(){
            var partner=SharedCoast.Other;
            Vector3 eye=transform.position;
            int quality=GamePreferences.Quality;
            float radius=Mathf.Min(180,GamePreferences.Distance*.68f);
            float near=quality*10+27;
            bool sun=GamePreferences.Shadows>0;
            foreach(var plot in yard){
                if(!plot.allowed)continue;
                float d=(eye-plot.point).sqrMagnitude;
                float range=plot.tall ? radius*1.32f:radius;
                if(plot.root && plot.root.gameObject.activeSelf)range+=15;
                bool visible=d<range*range;
                bool active=visible || partner && (partner.position-plot.point).sqrMagnitude<125*125;
                if(!active){
                    if(plot.root && plot.root.gameObject.activeSelf)plot.root.gameObject.SetActive(false);
                    continue;
                }
                if(!plot.root)SpawnSalvage(plot);
                if(!plot.root.gameObject.activeSelf)plot.root.gameObject.SetActive(true);
                if(plot.renderer.enabled!=visible)plot.renderer.enabled=visible;
                if(!visible)continue;
                bool high=d<near*near;
                if(plot.kind!="Wreck"){
                    var target=steelwork[high?plot.kind:plot.kind+"_L"];
                    if(plot.filter.sharedMesh!=target)plot.filter.sharedMesh=target;
                }
                plot.renderer.shadowCastingMode=sun && d<66*66?ShadowCastingMode.On:ShadowCastingMode.Off;
            }
        }
    }
}