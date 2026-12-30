using UnityEngine;
using System.Collections.Generic;
namespace ProjectTest.Gameplay
{
    public sealed partial class CoastFront:MonoBehaviour
    {
        internal Transform Player;
        internal CoastVitals Vitals;
        internal Vector3 Eye=>Player.position+Vector3.up*1.23f;
        internal bool Healing=>boss && boss.Healing && boss.gameObject.activeInHierarchy && Vitals.State.guardianReturn<=CoastRules.Now;
        CoastGuardian boss;
        static readonly Vector3 centre=new(-857,29.73f,76.57f);
        internal static bool AtAirfield(Vector3 point)
        {
            // Runway marker and hangars, excluding the western settlement and the port.
            Vector3 local=Quaternion.Inverse(orientation)*(point-new Vector3(-833f,28f,35f));
            return Mathf.Abs(local.x)<=88 && Mathf.Abs(local.z)<=108;
        }
        static readonly Quaternion orientation=Quaternion.Euler(0,-30,0);
        static Vector3 Local(float x,float y,float z)=>centre+orientation*new Vector3(x,y,z);
        // Only sites on the early route and Nelson's factory.
        static readonly Vector3[] sites={new(1351,42,-227.5f),new(1183,26,791),new(602,40,24.5f),new(147,21,682.5f),new(1134,73,203)};
        readonly CoastTarget[] turrets=new CoastTarget[10];
        readonly List<(CoastTarget gun,Renderer renderer)> gunBodies=new();
        internal void Register(Transform t){
            if(!t.name.StartsWith("P2_Breach_") || !int.TryParse(t.name.Substring(10,2),out int id) || id<6 || id>24 || id%2!=0)return;
            var gun=turrets[(id-6)/2];
            if(!gun || !t.TryGetComponent<Renderer>(out var view))return;
            view.enabled=false;
            gunBodies.Add((gun,view));
        }
        internal void RefreshGuns(){
            gunBodies.RemoveAll(e=>!e.renderer);
            foreach(var pair in gunBodies)pair.renderer.enabled=false;
            foreach(var gun in turrets)if(gun){gun.GetComponent<Collider>().enabled=!gun.Broken;gun.RestoreMount();}
        }
        readonly List<CoastTarget> live=new();
        // Unloading a streamed settlement must not count as defeating its patrol.
        // Remember damage per original post. Reinforcements do not own posts.
        readonly Dictionary<(int,CoastRole),(float hp,float reset)> posts=new();
        internal void Remember(CoastTarget actor){
            if(actor.Post<0)return;
            posts[(actor.Post,actor.Role)]=(actor.HP,Time.time+120);
        }
        void Post(CoastRole role,Vector3 point){
            if(posts.TryGetValue((site,role),out var state) && state.hp<=0 && Time.time<state.reset)return;
            queue.Enqueue((role,point));
        }
        readonly Queue<(CoastRole role,Vector3 point)> queue=new();
        Transform bay,truck;
        float scan,spawnTime,arrival;
        bool healing,convoy;
        int pending,site=-1;
        public int Pending=>pending;
        public int GunCount=>turrets.Length;
        public CoastTarget Sentry(int i)=>turrets[i];
        public int Living=>live.Count;
        public int Unloaded {get;private set;}
        public int Launched {get;private set;}
        public Transform Transport=>truck;
        Transform parked;
        readonly Queue<Vector3> escorts=new();
        public void Bind(PlayerInventory bag,CoastVitals vitals,CoastGuardian guardian){
            Player=bag.transform;Vitals=vitals;boss=guardian;boss.front=this;
            if(vitals.State.sentryHp==null||vitals.State.sentryHp.Length!=10){
                vitals.State.sentryHp=new float[10];
                for(int j=0;j<10;j++)vitals.State.sentryHp[j]=1000;
            }else if(!vitals.State.upgradedGuns){
                for(int j=0;j<10;j++)vitals.State.sentryHp[j]=Mathf.Clamp(vitals.State.sentryHp[j]*1000f/300f,0,1000);
            }
            vitals.State.upgradedGuns=true;
            var col=transform.Find("Collision");
            int idx=0;
            foreach(Transform t in col){
                if(!t.name.StartsWith("P2_Breach_"))continue;
                if(t.name.Contains("Gate COL"))continue;
                if(!t.name.Contains(" Auto ")&&!t.name.Contains(" Mortar ")&&!t.name.Contains(" Sniper "))continue;
                idx=(int.Parse(t.name.Substring(10,2))-6)/2;
                var turret=t.gameObject.AddComponent<CoastTarget>();
                turret.Mount(this,idx,t.GetComponent<Collider>().bounds.center);
                turrets[idx]=turret;
            }
            foreach(var renderer in GetComponentsInChildren<MeshRenderer>(true))Register(renderer.transform);
            RefreshGuns();
        }
        internal bool Clear(Vector3 from)=>!Physics.Linecast(from,SharedCoast.Nearer(from,Player).position+Vector3.up*1.23f,CoastRules.FloorMask,QueryTriggerInteraction.Ignore);
        internal void Fire(Vector3 start,float power,float miss){
            CoastAudio.Fire(start); CoastWildlife.Instance?.Noise(start,32);
            var focus=SharedCoast.Nearer(start,Player);
            var target=focus.position+Vector3.up*(1.23f+Random.Range(-.43f,.19f));
            if(Random.value<miss)target+=focus.right*(Random.value>.5f?.86f:-.86f);
            var delta=target-start;
            if(Physics.Raycast(start,delta.normalized,out var hit,delta.magnitude+1,~0,QueryTriggerInteraction.Ignore)){
                target=hit.point;
                if(SharedCoast.HitPlayer(hit.transform,Player))SharedCoast.Hurt(hit.transform,Vitals,power,ArmorSlot.Chestplate,start);
                else hit.transform.GetComponentInParent<WildAnimal>()?.Hit(power);
            }
            GameplayEffects.Tracer(start,target);GameplayEffects.Flash(start);
        }
        internal void RequestGuard()=>pending++;
        #if UNITY_EDITOR
        public CoastTarget ReviewEnemy(CoastRole role,Vector3 point)=>CoastRules.TestMode?Deploy(role,point):null;
#endif
        // The calibrated skin and clothing regions are identical across the patrol.
        // Keep their source alive until this scene closes. Each fighter still gets
        // its own bones, animation state, equipment, hit reaction and clothing tint.
        GameObject bodyTemplate;
        internal GameObject NewFighterBody(Transform parent){
            if(!bodyTemplate){
                bodyTemplate=ProjectTest.Mobile.PlayerIdleAnimation.TryBuild(transform);
                bodyTemplate.name="Patrol body template";
                bodyTemplate.SetActive(false);
            }
            var body=Instantiate(bodyTemplate,parent,false);
            body.name="Idle body";
            var clips=body.GetComponent<Animation>();
            foreach(AnimationState state in bodyTemplate.GetComponent<Animation>())
                if(!clips.GetClip(state.name))clips.AddClip(state.clip,state.name);
            body.SetActive(true);
            clips.Play(ProjectTest.Mobile.PlayerIdleAnimation.StateIdle);
            return body;
        }
        internal CoastTarget Deploy(CoastRole role,Vector3 point){
            var go=new GameObject(role.ToString());go.transform.SetParent(transform,false);go.transform.position=point;
            var npc=go.AddComponent<CoastTarget>();npc.StartLife(this,role);npc.NetworkId=++serial;live.Add(npc);return npc;
        }
        bool Open(Vector3 spot,out Vector3 result){
            result=spot;
            for(int i=0;i<19;i++){
                var r=new Vector2(Mathf.Cos(i*2.4f),Mathf.Sin(i*2.4f))*(i*.48f);
                var candidate=spot+new Vector3(r.x,0,r.y);
                if(site!=10){
                    if(!CoastWildlife.Surface(candidate,out var terrain))continue;
                    candidate=terrain.point;
                }
                if(!CoastRules.Ground(candidate,out var floor)||Mathf.Abs(floor.y-candidate.y)>1.65f)continue;
                if((floor-Player.position).sqrMagnitude<9 || Physics.CheckCapsule(floor+Vector3.up*.39f,floor+Vector3.up*1.55f,.31f,~0,QueryTriggerInteraction.Ignore))continue;
                result=floor+Vector3.up*.045f;return true;
            }
            return false;
        }
        void ChangeSite(int key){
            foreach(var enemy in live)if(enemy)Destroy(enemy.gameObject);
            live.Clear();queue.Clear();pending=0;site=key;
            if(truck)Destroy(truck.gameObject);
            if(parked)Destroy(parked.gameObject);
            escorts.Clear();Unloaded=Launched=0;
            if(bay)bay.gameObject.SetActive(key==10);
            convoy=false;healing=false;arrival=Time.time+Random.Range(12,30);
            if(key<0)return;
            if(key==10 && !bay)bay=FieldKit.Hangar(transform,centre,orientation,turrets);
            if(key==10){
                Post(CoastRole.Guard,Local(6,0,-15));
                Post(CoastRole.Sniper,Local(11,4,-9));
                Post(CoastRole.Sharpshooter,Local(-11,4,6));
                Post(CoastRole.Heavy,Local(-6,0,-4));
                Post(CoastRole.Loki,Local(7,0,7));
            }else{
                for(int i=0;i<4;i++){
                    float a=i*1.57f+.38f;
                    Post((CoastRole)(5+i),sites[key]+new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*(16+i*3));
                }
            }
        }
        void Update(){
            if(!Player)return;
            if(SharedCoast.Visiting){GuestHangar();return;}
            float now=Time.time;
            Populate(now);
            if(now>=scan){
                scan=now+.35f;
                int near=NearSite(Player);
                int companion=NearSite(SharedCoast.Other);
                if(companion==10 || near<0){int swap=near;near=companion;companion=swap;}
                if(near!=site)ChangeSite(near);
                SecondPatrol(companion>=0 && companion!=near?companion:-1,now);
                gunBodies.RemoveAll(e=>!e.renderer);
                if(near<0)return;
                live.RemoveAll(t=>!t);
                if(near==10){
                    if(Healing&&!healing){
                        for(int k=0;k<2;k++){
                            var dock=Local(8+k*2,4.05f,5.1f);
                            if(Physics.CheckSphere(dock,.42f,CoastRules.FloorMask,QueryTriggerInteraction.Ignore))dock-=orientation*Vector3.forward*1.66f;
                            Deploy(CoastRole.Drone,dock);Launched++;
                        }
                    }
                    healing=Healing;
                    if(!convoy && now>=arrival && (SharedCoast.Nearer(boss.transform.position,Player).position-boss.transform.position).sqrMagnitude<32*32 &&
                        Vitals.State.guardianHealth>0 && Vitals.State.guardianHealth<15000)CallTransport();
                }
            }
            if(site<0)return;
            if(truck)Drive();
            if(now<spawnTime || live.Count>=15)return;
            spawnTime=now+.3f;
            if(escorts.Count>0){
                var anchor=escorts.Dequeue();
                if(Open(anchor,out var spot)){Deploy(CoastRole.Guard,spot);Unloaded++;return;}
                escorts.Enqueue(anchor);
            }
            if(pending>0 && Open(Local(Random.value>.5f?7:-7,0,3),out var p)){Deploy(CoastRole.Guard,p);pending--;return;}
            if(queue.Count==0)return;
            var (role,point)=queue.Dequeue();
            var postPoint=point;
            if(role!=CoastRole.Sniper && role!=CoastRole.Sharpshooter &&
               !Open(postPoint,out point) && !Open(site==10?Local(-7,0,-13):sites[site],out point)){
                // Vehicles and doors can temporarily block both patrol starts.
                queue.Enqueue((role,postPoint));return;
            }
            if(site!=10){
                bool seen=false;
                for(int n=0;n<10;n++){
                    var camera=Camera.main;
                    Vector3 screen=camera?camera.WorldToViewportPoint(point+Vector3.up):Vector3.back;
                    seen=(point-Player.position).sqrMagnitude<11*11 ||
                      (screen.z>0 && screen.x>-.08f && screen.x<1.08f && screen.y>0 && screen.y<1 &&
                       !Physics.Linecast(camera.transform.position,point+Vector3.up,CoastRules.FloorMask,QueryTriggerInteraction.Ignore));
                    if(!seen)break;
                    float angle=(int)role*1.57f+n*2.4f;
                    if(!Open(sites[site]+new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle))*(22+2*n),out var alt))continue;
                    point=alt;
                }
                if(seen){queue.Enqueue((role,point));return;}
            }
            var actor=Deploy(role,point);actor.Post=site;
            if(posts.TryGetValue((site,role),out var post) && post.hp>0 && Time.time<post.reset)
                actor.RestoreHealth(post.hp);
        }
        public bool CallTransport(){
            if(convoy || site!=10)return false;
            arrival=Time.time+4;
            Vector3 ground=default;bool found=false;
            for(int i=0;i<7;i++){
                float lane=(i%2==1?1:-1)*((i+1)/2)*3.4f;
                var start=Local(lane,0,-65);
                if(!CoastRules.Ground(start,out ground) || Mathf.Abs(ground.y-centre.y)>1.3f ||
                   (Player.position-ground).sqrMagnitude<32*32 ||
                   Physics.CheckBox(ground+Vector3.up*1.3f,new Vector3(1.24f,1.13f,2.68f),orientation,~0,QueryTriggerInteraction.Ignore) ||
                   Physics.BoxCast(ground+Vector3.up*1.36f,new Vector3(1.17f,1,2.6f),orientation*Vector3.forward,out _,orientation,7,CoastRules.FloorMask))continue;
                found=true;break;
            }
            if(!found)return false;
            truck=FieldKit.Convoy(transform);truck.SetPositionAndRotation(ground,orientation);convoy=true;
            GameplayHud.ShowToast("Аэродром  •  Подходит подкрепление");
            return true;
        }
        void Drive(){
            var t=truck;var step=t.forward*(7*Mathf.Min(.08f,Time.deltaTime));
            if(Vector3.Dot(Local(0,0,-25)-t.position,t.forward)>0 &&
                !Physics.BoxCast(t.position+Vector3.up*1.32f,new Vector3(1,.89f,2.35f),t.forward,out _,orientation,step.magnitude+.15f,CoastRules.FloorMask)
                &&CoastRules.Ground(t.position+step,out var pt)&&Mathf.Abs(pt.y-t.position.y)<.5f){
                var distance=Vector3.Distance(t.position,pt);
                foreach(Transform wheel in t)wheel.Rotate(Vector3.right,distance/.455f*Mathf.Rad2Deg);
                t.position=pt;return;
            }
            for(int i=0;i<5;i++)escorts.Enqueue(t.TransformPoint((i%2==0?1:-1)*1.9f,0,-2+i*.85f));
            var box=t.gameObject.AddComponent<BoxCollider>();box.size=new(2.2f,2.1f,4.9f);box.center=Vector3.up*1.1f;
            parked=t;Destroy(t.gameObject,75);truck=null;
        }
    }
}
