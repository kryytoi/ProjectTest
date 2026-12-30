using System;
using System.Collections.Generic;
using ProjectTest.Mobile;
using UnityEngine;

namespace ProjectTest.Gameplay
{
    [Serializable] public sealed class RoadSave
    {
        [Serializable] public class Truck
        {
            public int id;
            public Vector3 point;
            public float heading,fuel;
        }
        [Serializable] public class Drum
        {
            public int id;
            public float hp;
            public long respawn;
        }
        public List<Truck> parking=new();
        public List<Drum> drums=new();
    }

    [DefaultExecutionOrder(251)]
    public sealed partial class RoadEconomy:MonoBehaviour
    {
        internal const float Tank=100;
        internal class Car
        {
            public RoadSave.Truck state;
            public Transform root;
            public Collider hull;
        }
        internal readonly struct Pump
        {
            public readonly Vector3 point;
            public readonly bool working;
            public Pump(Vector3 point,bool working){this.point=point;this.working=working;}
        }
        internal readonly List<Pump> pumps=new();
        internal readonly List<Car> fleet=new();
        readonly List<(int id,int kind,Vector3 position,OilDrum drum)> sites=new();
        readonly Dictionary<int,RoadSave.Drum> damage=new();
        readonly Collider[] space=new Collider[32];
        Transform depot;
        MobilePlayerController motor;
        CharacterController capsule;
        PlayerInventory bag;
        Car driver,nearby;
        int pump=-1;
        float speed,survey;
        Vector3 lastExit;
        static RoadEconomy current;
        public static bool Driving=>current && current.driver!=null;

        internal void Bind(PlayerInventory inventory){
            current=this;bag=inventory;
            motor=bag.GetComponent<MobilePlayerController>();
            capsule=bag.GetComponent<CharacterController>();
            depot=new GameObject("Roadside").transform;
            depot.SetParent(CoastWorld.Instance.transform,false);
            grove=CoastWorld.Instance.GetComponent<CoastResources>();
            var save=bag.Road;
            save.parking??=new();
            save.drums??=new();
            save.drums.RemoveAll(d=>d==null || d.hp<=0 && d.respawn<=CoastRules.Now);
            foreach(var d in save.drums)damage[d.id]=d;
            var collision=CoastWorld.Instance.transform.Find("Collision");
            var ruins=new List<Vector3>();
            foreach(Transform t in collision){
                var n=t.name;
                if(n.StartsWith("P2_RoadFuel_") && (n.EndsWith(" Pump COL") || n.EndsWith(" Dry COL")))
                    pumps.Add(new Pump(t.GetComponent<Collider>().bounds.center,n.EndsWith(" Pump COL")));
                if(n.Contains("Woodshed ") || n.Contains("Broken supply hand truck") || n.Contains("Foreman shed") || n.Contains("Fuel kiosk"))
                    ruins.Add(t.GetComponent<Collider>().bounds.center);
            }
            // Stable IDs follow the source geometry even if a candidate is unsuitable.
            for(int i=0;i<ruins.Count;i++)AddGroup(9000+3*i,ruins[i]+Vector3.right*6,Vector3.forward);
            for(int j=0;j+1<pumps.Count;j+=2){
                var a=pumps[j];var b=pumps[j+1];
                var axis=(b.point-a.point).normalized;
                var side=Vector3.Cross(axis,Vector3.up);
                if(a.working)Park(j+1,(a.point+b.point)*.5f-Vector3.up*.9f,axis,side);
                AddGroup(10000+3*j,a.point-axis*5,side);
            }
            Roadside();
            PreserveBases();
            Stream();
            Physics.SyncTransforms();
        }
        static bool Land(Vector3 p,out Vector3 ground){
            ground=p;
            if(!Physics.Raycast(new Vector3(p.x,560,p.z),Vector3.down,out var hit,670,1<<CoastRules.LandLayer,QueryTriggerInteraction.Ignore) ||
                hit.point.y<.6f || hit.normal.y<.86f)return false;
            ground=hit.point;
            return !Physics.Raycast(ground+Vector3.up*5,Vector3.down,5,1<<4,QueryTriggerInteraction.Collide);
        }
        void Roadside(){
            using var r=CoastData.Open("Roads");
            int count=r.ReadInt32();
            float best=float.MaxValue;Vector3 first=default,along=default;
            for(int i=0;i<count;i++){
                int length=r.ReadInt32();float halfWidth=r.ReadSingle()*.5f;
                Vector3 prior=default;float gap=28;int cluster=0;
                float rem=54+Roll(i+149)*53;
                int layout=0,extra=0;
                float spill=88+Roll(i+967)*63;
                for(int j=0;j<length;j++){
                    var p=new Vector3(r.ReadSingle(),0,r.ReadSingle());
                    if(j>0){
                        var d=p-prior;
                        float delta=d.magnitude;
                        gap-=delta;
                        rem-=delta;
                        spill-=delta;
                        if(rem<=0 && delta>.1f){
                            int seed=2811+i*257+layout++*11;
                            Shoulder(seed,p,d.normalized,halfWidth);
                            rem=82+Roll(seed+58)*92;
                        }
                        if(spill<=0 && delta>.1f){
                            int seed=20000+i*500+extra++*3;
                            var verge=Vector3.Cross(d.normalized,Vector3.up)*(Roll(seed)>.5f?1:-1);
                            AddGroup(seed,p+verge*(halfWidth+3.45f+Roll(seed+1)*3),d.normalized);
                            spill=99+Roll(seed+7)*75;
                        }
                        float reach=(p-new Vector3(CoastWorld.Spawn.x,0,CoastWorld.Spawn.z)).sqrMagnitude;
                        if(d.sqrMagnitude>.01f && reach<best){
                            first=p;along=d.normalized;best=reach;
                        }
                        if(gap<=0 && d.sqrMagnitude>.01f){
                            int sign=(i+cluster)%2==0?1:-1;
                            var edge=p+Vector3.Cross(d.normalized,Vector3.up)*sign*(halfWidth+2.6f);
                            AddGroup(i*300+cluster*3,edge,d.normalized);
                            cluster++;gap=180+(cluster*31+i*17)%90;
                        }
                    }
                    prior=p;
                }
            }
            if(best<float.MaxValue && Land(first,out var start)){
                var right=Vector3.Cross(along,Vector3.up);
                Park(0,start,along,right);
                AddGroup(11000,start+right*4,along);
            }
        }
        void AddGroup(int id,Vector3 anchor,Vector3 forward){
            float ratio=Roll(id+719);
            int total=ratio<.46f?1:ratio<.83f?2:3;
            forward.y=0;forward.Normalize();
            for(int k=0;k<total;k++){
                float angle=Roll(id+431)*360+k*(81+37*Roll(id+36));
                var p=k==0?anchor:anchor+Quaternion.Euler(0,angle,0)*forward*(.94f+.48f*Roll(id+k+17));
                if(!Land(p,out var spot)||CoastWorld.Instance.OnRoad(spot)||KanePort.Restricted(spot))continue;
                if(grove && grove.TouchesResource(spot,Quaternion.identity,Vector3.one*.32f))continue;
                bool taken=false;
                foreach(var site in sites)if((site.position-spot).sqrMagnitude<.8f*.8f){taken=true;break;}
                if(!taken)foreach(var plot in yard){
                    var local=Quaternion.Inverse(plot.orientation)*(spot-plot.point);
                    if(Mathf.Abs(local.x)<plot.half.x+.58f && Mathf.Abs(local.z)<plot.half.z+.58f){taken=true;break;}
                }
                if(taken)continue;
                if(CoastRules.Ground(spot,out var surface) && surface.y-spot.y<.65f)spot=surface;
                if(Physics.CheckCapsule(spot+Vector3.up*.415f,spot+Vector3.up*.71f,.344f,1<<CoastRules.ShellLayer,QueryTriggerInteraction.Ignore))continue;
                sites.Add((id+k,(k+id/3)%3,spot,null));
            }
        }
        float Durability(RoadSave.Drum d,float maximum){
            if(d.hp>0)return Mathf.Min(maximum,d.hp);
            if(CoastRules.Now<d.respawn)return 0;
            damage.Remove(d.id);bag.Road.drums.Remove(d);
            return maximum;
        }
        internal float Durability(int id,float maximum)=>damage.TryGetValue(id,out var d)?Durability(d,maximum):maximum;
        internal void Damage(int id,float hp){
            if(!damage.TryGetValue(id,out var d)){
                d=new RoadSave.Drum{id=id};bag.Road.drums.Add(d);damage.Add(id,d);
            }
            d.hp=hp;
            if(hp<=0)d.respawn=CoastRules.Now+CoastRules.Config.lootSeconds;
            else bag.Save();
        }
        internal void Collect(string item,int number,Vector3 p){
            if(bag.TryAdd(item,number))GameplayHud.ShowToast("+"+number+"  "+ItemCatalog.Get(item).Name);
            else{
                WorldPickup.Spawn(item,number,p+Vector3.up*.37f);
                GameplayHud.ShowToast("Рюкзак полон. Добыча на земле");
            }
            CoastSession.Active?.Save();
        }
        void Stream(){
            survey=Time.unscaledTime+.55f;
            StreamSalvage();
            for(int i=0;i<sites.Count;i++){
                var site=sites[i];
                float dist=(site.position-transform.position).sqrMagnitude;
                if(site.drum){
                    if(dist>100*100 || site.drum.HP<=0){Destroy(site.drum.gameObject);site.drum=null;sites[i]=site;}
                }else if(dist<85*85 && Durability(site.id,site.kind==1?35:25)>0){
                    var obj=RoadModels.Drum(site.kind,depot);
                    obj.transform.SetPositionAndRotation(site.position,Quaternion.Euler(0,site.id*137.5f,0));
                    site.drum=obj.AddComponent<OilDrum>();site.drum.Place(this,site.id,site.kind);
                    sites[i]=site;
                }
            }
        }
        void Update(){
            if(Time.unscaledTime>=survey)Stream();
            if(SharedCoast.Current)UpdateVisit();
        }

        // Re-use the rigged canvas-bodied truck, its authored wheel centres and tyres.
        void Park(int id,Vector3 anchor,Vector3 axis,Vector3 side){
            var record=bag.Road.parking.Find(v=>v!=null && v.id==id);
            Quaternion facing=Quaternion.LookRotation(axis);
            Vector3 spot=default;
            bool found=record!=null && float.IsFinite(record.point.sqrMagnitude) && record.point.y>.35f;
            if(found){
                spot=record.point;
                facing=Quaternion.Euler(0,record.heading,0);
            }else{
                for(int k=0;k<24;k++){
                    var p=anchor+side*(k%2==0?1:-1)*(2.85f+.39f*(k/2))+axis*((k/4)%3-1)*1.1f;
                    if(!Land(p,out spot))continue;
                    p.y=id==0?spot.y:anchor.y;
                    if(CoastRules.Ground(p,out var ground) && Mathf.Abs(ground.y-p.y)<1.1f)spot=ground;
                    if(Mathf.Abs(spot.y-p.y)>1.3f || !Room(spot,facing,null))continue;
                    found=true;break;
                }
                if(!found)return;
                if(record==null){record=new RoadSave.Truck{id=id,fuel=42};bag.Road.parking.Add(record);}
                record.point=spot;record.heading=facing.eulerAngles.y;
            }
            record.fuel=Mathf.Clamp(record.fuel,0,Tank);
            var model=FieldKit.Convoy(depot);model.gameObject.layer=0;model.name="Грузовик "+id;
            model.SetPositionAndRotation(spot,facing);
            var hull=model.gameObject.AddComponent<BoxCollider>();hull.center=new Vector3(0,1.34f,0);
            hull.size=new Vector3(2.24f,2.1f,5.19f);
            fleet.Add(new Car{state=record,root=model,hull=hull});Physics.SyncTransforms();
        }
        bool Room(Vector3 spot,Quaternion facing,Car except){
            var query=spot+facing*Vector3.up*1.41f;
            int n=Physics.OverlapBoxNonAlloc(query,new Vector3(1.13f,1,2.6f),space,facing,
                 ~(1<<CoastRules.LandLayer),QueryTriggerInteraction.Ignore);
            if(n>=space.Length)return false;
            for(int i=0;i<n;i++){
                var c=space[i];
                if(except!=null && c==except.hull || c.transform.IsChildOf(transform))continue;
                return false;
            }
            return true;
        }

        static int Percent(Car c)=>Mathf.CeilToInt(c.state.fuel);
        static bool Eligible()=>current && current.motor && !current.motor.InWater && !current.motor.IsAirborne &&
            !current.motor.IsCrouching && current.motor.RideInput==null;
        internal static string Prompt(){
            if(!current)return null;
            if(Driving)return "Выйти   •   Бак "+Percent(current.driver)+"%   •   "+Mathf.RoundToInt(Mathf.Abs(current.speed)*3.6f)+" км/ч";
            current.nearby=null;current.pump=-1;
            if(!Eligible() || (ConstructionSystem.Instance && ConstructionSystem.Instance.IsPlacing))return null;
            var combat=current.GetComponent<PlayerCombat>();
            if(combat && (combat.Reloading || combat.Aiming))return null;
            Vector3 eye=current.transform.position+Vector3.up*1.15f;
            float best=2.2f;
            foreach(var truck in current.fleet){
                if(truck==current.remoteCar || truck.state.id==current.occupied)continue;
                var p=truck.hull.ClosestPoint(eye);
                float dist=(p-eye).magnitude;
                if(dist>=best || Physics.Linecast(eye,p,CoastRules.FloorMask,QueryTriggerInteraction.Ignore))continue;
                current.nearby=truck;best=dist;
            }
            for(int i=0;i<current.pumps.Count;i++){
                var station=current.pumps[i];
                // At the door boarding takes precedence. Walk up to a pump to refill.
                if((station.point-eye).sqrMagnitude>4f || current.nearby!=null && best<.45f)continue;
                current.pump=i;current.nearby=null;
                if(!station.working)return "Колонка неисправна";
                foreach(var c in current.fleet)
                    if(CanReach(station,c)){current.nearby=c;break;}
                return current.nearby==null?"Подгони машину к колонке":
                       "Заправить   •   Бак "+Percent(current.nearby)+"%   •   Нефть "+current.bag.Count("oil");
            }
            return current.nearby!=null?"За руль   •   Бак "+Percent(current.nearby)+"%":null;
        }
        static bool CanReach(Pump pump,Car c)=>(pump.point-c.hull.ClosestPoint(pump.point)).sqrMagnitude<=4.2f*4.2f;
        internal static bool Use(){
            if(!current)return false;
            if(Driving){
                if(!current.Leave(false))GameplayHud.ShowToast("Нет безопасного места для выхода");
                return true;
            }
            if(Prompt()==null)return false;
            if(current.pump>=0){
                var s=current.pumps[current.pump];
                if(!s.working)GameplayHud.ShowToast("Эта колонка неисправна");
                else if(current.nearby==null)GameplayHud.ShowToast("Припаркуйся рядом с колонкой");
                else if(SharedCoast.Visiting)SharedCoast.Request(new CoastRequest{op="refill",index=current.nearby.state.id,slot=current.pump});
                else if(!Refill(current.bag,s,current.nearby))
                    GameplayHud.ShowToast(current.nearby.state.fuel>=Tank?"Бак полон":"Нужна нефть из красных бочек");
                else GameplayHud.ShowToast("Бак   "+Percent(current.nearby)+"%");
                return true;
            }
            if(SharedCoast.Visiting)return SharedCoast.Request(new CoastRequest{op="drive",index=current.nearby.state.id});
            current.Board(current.nearby);return true;
        }
        internal static bool Refill(PlayerInventory bag,Pump s,Car car){
            if(!s.working || car==null || !CanReach(s,car) || car.state.fuel>=Tank)return false;
            int cost=Mathf.Min(bag.Count("oil"),Mathf.CeilToInt((Tank-car.state.fuel)/5));
            if(cost<=0)return false;
            float before=car.state.fuel;car.state.fuel=Mathf.Min(Tank,before+cost*5);
            if(!bag.Consume("oil",cost)){car.state.fuel=before;return false;}
            PlayerPrefs.Save();
            return true;
        }
        internal void Board(Car car){
            lastExit=transform.position;
            driver=car;speed=0;
            capsule.enabled=false;
            motor.MountRoot=car.root;
            if(motor.VisualRoot!=transform)motor.VisualRoot.gameObject.SetActive(false);
            motor.RideInput=Steer;
            Follow();
        }
        void Follow(){
            motor.FaceDirection(driver.root.forward);
            transform.position=driver.root.position+Vector3.up*1.56f;
        }
        static bool Track(Vector3 p,out Vector3 point){
            if(!Physics.Raycast(p+Vector3.up*1.15f,Vector3.down,out var hit,2.5f,CoastRules.FloorMask|(1<<4),QueryTriggerInteraction.Collide) ||
               hit.collider.gameObject.layer==4 || hit.normal.y<.8f){
                point=default;return false;
            }
            point=hit.point;return point.y>.4f;
        }
        internal void Steer(Vector3 direction,float dt){
            if(driver==null)return;
            if(SharedCoast.Visiting){
                SharedCoast.SteerMount(MobilePlayerController.UIBlocked?Vector3.zero:direction);
                Follow();return;
            }
            DriveCar(driver,ref speed,direction,dt,false);
        }
        void DriveCar(Car driver,ref float speed,Vector3 direction,float dt,bool external){
            var truck=driver.root;dt=Mathf.Min(.08f,dt);
            bool reversing=Vector3.Dot(direction.normalized,truck.forward)<-.69f;
            float throttle=driver.state.fuel>0 && (external || !MobilePlayerController.UIBlocked)?direction.magnitude:0;
            float target=throttle*(reversing?-4:11);
            speed=Mathf.MoveTowards(speed,target,dt*(throttle>0?5:12));
            if(Mathf.Abs(speed)<.01f)return;
            var yaw=Quaternion.Euler(0,driver.state.heading,0);
            if(throttle>.01f){
                var desired=Quaternion.LookRotation(reversing?-direction:direction);
                yaw=Quaternion.RotateTowards(yaw,desired,dt*Mathf.Min(76,Mathf.Abs(speed)*28));
            }
            Vector3 pos=truck.position+yaw*Vector3.forward*speed*dt;
            var f=yaw*Vector3.forward*1.78f;var side=yaw*Vector3.right;
            if(!Track(pos+f,out var head)||!Track(pos-f,out var tail)||!Track(pos+side,out var right)||!Track(pos-side,out var left)
               || Mathf.Abs(head.y-tail.y)>1.25f || Mathf.Abs(right.y-left.y)>.68f){speed=0;return;}
            var orientation=Quaternion.LookRotation(head-tail,Vector3.Cross(head-tail,right-left));
            pos.y=(head.y+tail.y+right.y+left.y)*.25f;
            if(Mathf.Abs(pos.y-truck.position.y)>.55f || !Room(pos,orientation,driver)){speed=0;return;}
            var distance=Vector3.Distance(truck.position,pos);
            driver.state.fuel=Mathf.Max(0,driver.state.fuel-distance*.0125f);
            driver.state.heading=yaw.eulerAngles.y;driver.state.point=pos;
            truck.SetPositionAndRotation(pos,orientation);
            foreach(Transform wheel in truck)if(wheel.name=="All terrain tyre")wheel.Rotate(Vector3.right,distance*(reversing?-126:126));
            if(!external)Follow();
        }
        bool ExitPoint(out Vector3 point){
            var t=driver.root;
            for(int j=0;j<12;j++){
                var p=t.position+t.right*(j%2==0?-1.87f:1.87f)+t.forward*(1.56f-(j/2)*.74f);
                if(!Track(p,out var g) || Physics.CheckCapsule(g+Vector3.up*.4f,g+Vector3.up*1.58f,.31f,~0,QueryTriggerInteraction.Ignore))continue;
                point=g+Vector3.up*.08f;return true;
            }
            point=lastExit;return false;
        }
        internal bool Leave(bool forced){
            if(driver==null)return true;
            if(!ExitPoint(out var p) && !forced)return false;
            if(SharedCoast.Visiting)SharedCoast.ReleaseMount();
            driver=null;speed=0;
            motor.RideInput=null;motor.MountRoot=null;transform.position=p;
            if(motor.VisualRoot!=transform)motor.VisualRoot.gameObject.SetActive(true);
            capsule.enabled=true;
            bag.Save();
            return true;
        }
        public static void ExitVehicle(){if(Driving)current.Leave(true);}
        public static Vector3 SafePosition(PlayerInventory bag){
            if(!Driving || current.bag!=bag)return bag.transform.position;
            current.ExitPoint(out var p);return p;
        }
        void OnDestroy(){
            if(current!=this)return;
            current=null;
            DisposeSalvage();
            RoadModels.Clear();
        }
    }
}
