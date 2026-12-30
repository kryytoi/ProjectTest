using System.Collections.Generic;
using UnityEngine;
namespace ProjectTest.Gameplay
{
    public sealed partial class WildAnimal:MonoBehaviour
    {
        public WildKind Kind=>entry.kind;
        public bool Alive=>entry.hp>0;
        public bool Saddled=>entry.saddled;
        public bool Mounted {get;private set;}
        public bool Airborne {get;private set;}
        float jumpVelocity, groundY, nextJump, fold;
        public bool TryJump(){
            if(!Mounted || Kind!=WildKind.Horse || !Alive || Airborne || Time.time<nextJump || SharedCoast.Visiting)return false;
            var p=transform.position;
            if(!CoastWildlife.Surface(p,out var ground) || Mathf.Abs(p.y-ground.point.y)>.19f)return false;
            if(Physics.SphereCast(p+Vector3.up*2.25f,.34f,Vector3.up,out _,1.24f,CoastRules.FloorMask,QueryTriggerInteraction.Ignore))return false;
            Airborne=true;groundY=ground.point.y;jumpVelocity=6.9f;
            CoastWildlife.Hoof?.Invoke(transform,true);
            return true;
        }
        void FlightStep(float dt){
            const float gravity=19.5f;
            var p=transform.position;
            float y=p.y+jumpVelocity*dt-.5f*gravity*dt*dt;
            jumpVelocity-=gravity*dt;
            if(y>p.y && Physics.SphereCast(p+Vector3.up*2.25f,.34f,Vector3.up,out _,y-p.y,CoastRules.FloorMask,QueryTriggerInteraction.Ignore)){
                jumpVelocity=0;y=p.y;
            }
            transform.position=new Vector3(p.x,Mathf.Max(groundY,y),p.z);
            tilt=Mathf.Clamp(-jumpVelocity*3,-18,18);
            if(y<=groundY && jumpVelocity<=0){
                Airborne=false;nextJump=Time.time+.22f;step=0;tilt=0;
                CoastWildlife.Hoof?.Invoke(transform,true);
            }
        }
        public Transform Seat {get;private set;}
        public float Speed {get;private set;}
        public float Health=>entry.hp;
        public bool Running=>Speed>Walk*1.4f;
        public bool Alarmed=>Time.time<alarm;
        CoastWildlife manager;
        CoastWildlife.Entry entry;
        Transform body,head,neck,tail,tip;
        readonly Transform[] leg=new Transform[12];
        Renderer view;
        Vector3 bodyPoint,heading,goal,input,fear;
        float phase,alarm,roam,thinking,strike,lastCall,dead,rideAt,radius,run,tilt,kick=-1,pose,step;
        bool cat,bird;
        float Walk=>bird?.48f:cat?1.62f:1.4f;
        readonly Collider[] overlap=new Collider[12];
        internal void Bind(CoastWildlife owner,CoastWildlife.Entry record,Dictionary<string,Transform> bones){
            manager=owner;entry=record;cat=Kind==WildKind.Lion||Kind==WildKind.Lioness;bird=Kind==WildKind.Hen;
            if(entry.hp<=0)entry.hp=bird?16:cat?165:Kind==WildKind.Cow?145:180;
            entry.respawn=0;
            run=bird?2.3f:cat?6.9f:Kind==WildKind.Cow?4.15f:8.25f;
            radius=bird?.14f:cat?.28f:.36f;
            body=bones["body"];head=bones["head"];neck=bones["neck"];bodyPoint=body.localPosition;
            bones.TryGetValue("tail",out tail);bones.TryGetValue("tailTip",out tip);
            bones.TryGetValue("saddle",out var saddle);Seat=saddle;
            if(Seat && Saddled)gameObject.AddComponent<Bridle>().Fit(this,head,manager.Player);
            int i=0;
            foreach(string end in new[]{"fl","fr","bl","br"}){
                if(!bones.ContainsKey(end))break;
                leg[i++]=bones[end];leg[i++]=bones[end+"k"];leg[i++]=bones[end+"a"];
            }
            var hull=gameObject.AddComponent<CapsuleCollider>();
            hull.direction=2;hull.radius=radius;hull.height=bird?.48f:cat?1.68f:2.05f;
            hull.center=bodyPoint;
            var skull=head.gameObject.AddComponent<SphereCollider>();
            skull.radius=bird?.075f:cat?.19f:.24f;
            skull.center=bird?new Vector3(0,.035f,.024f):cat?new Vector3(0,0,.145f):new Vector3(0,-.135f,.186f);
            view=GetComponent<Renderer>();
            goal=transform.position;
            phase=(entry.id*.21f)%1;roam=Time.time+Random.Range(.8f,3);
            thinking=Time.time+Random.value*.29f;
        }
        internal void Sync(){
            if(!Alive)return;
            entry.point=transform.position;if(Airborne)entry.point.y=groundY;entry.yaw=transform.eulerAngles.y;
        }
        public bool TrySaddle(){
            if(Kind!=WildKind.Horse||!Alive||Saddled||!Near())return false;
            gameObject.AddComponent<Bridle>().Fit(this,head,manager.Player);
            entry.saddled=true;alarm=0;heading=Vector3.zero;
            manager.Save();Call(false);return true;
        }
        bool Near()=>manager.Player && (Focus.position-transform.position).sqrMagnitude<=3*3;
        public bool TryMount(){
            if(!Alive||!Saddled||Mounted||!Near())return false;
            Mounted=true;heading=input=Vector3.zero;Speed=0;Call(false);return true;
        }
        public void Dismount(){
            if(!Mounted)return;
            Mounted=false;heading=input=Vector3.zero;Speed=0;
            manager.Save();
        }
        public void Ride(Vector3 direction){
            if(!Mounted)return;
            direction.y=0;input=Vector3.ClampMagnitude(direction,1);
            rideAt=Time.time;
        }
        public void Hit(float damage){
            if(!Alive||damage<=0)return;
            if(SharedCoast.Visiting){SharedCoast.EnemyHit("wild",entry.id,transform.position+bodyPoint);return;}
            entry.hp=Mathf.Max(0,entry.hp-damage);
            if(Alive){Startle(Focus.position);return;}
            Mounted=false;entry.saddled=false;entry.respawn=CoastRules.Now+240;
            dead=Time.time;entry.point=entry.home;
            foreach(var c in GetComponentsInChildren<Collider>())c.enabled=false;
            Call(true);manager.Save();Destroy(gameObject,2.7f);
        }
        internal void Startle(Vector3 source){
            if(Mounted||Saddled||!Alive)return;
            if(!Alarmed)Call(true);
            alarm=Time.time+3.1f;fear=source;thinking=0;
        }
        void Call(bool alarmed){
            if(Time.time<lastCall)return;
            CoastWildlife.Voice?.Invoke(transform,Kind.ToString(),alarmed);
            lastCall=Time.time+3.8f;
        }
        void Think(float now,float distance){
            thinking=now+(distance<22?.17f:.43f);
            var pos=transform.position;
            var to=Focus.position-pos;to.y=0;
            if(Saddled){heading=Vector3.zero;return;}
            bool sight=distance<(cat?26:bird?3:Kind==WildKind.Horse?1.15f:2.2f) &&
                !Physics.Linecast(pos+bodyPoint,Focus.position+Vector3.up,CoastRules.FloorMask,QueryTriggerInteraction.Ignore);
            if(sight&&!cat)Startle(Focus.position);
            if(cat && (sight||Alarmed)){
                if(!Alarmed)Call(true);
                if(sight){alarm=now+2;fear=Focus.position;}
                heading=sight?to:fear-pos;heading.y=0;
                if(sight&&to.sqrMagnitude<2.9f){
                    heading=Vector3.zero;
                    if(strike<=now&&Vector3.Dot(to.normalized,transform.forward)>.45f){
                        strike=now+1.68f;kick=now;SharedCoast.Hurt(Focus,manager.Vitals,16,ArmorSlot.Chestplate,transform.position);Call(true);
                    }
                }
                return;
            }
            if(Alarmed){heading=pos-fear;heading.y=0;roam=now+.56f;return;}
            if(now>=roam){
                bool graze=Random.value<.29f;
                var range=bird?5:cat?26:16;
                goal=pos;
                if(!graze){
                    for(int j=0;j<5;j++){
                        var u=Random.insideUnitCircle*range;
                        var point=entry.home+new Vector3(u.x,0,u.y);
                        if(!CoastWildlife.Surface(point,out var ground)||CoastWorld.Instance.OnRoad(point))continue;
                        if(Physics.Linecast(pos+bodyPoint,ground.point+bodyPoint,CoastRules.FloorMask,QueryTriggerInteraction.Ignore))continue;
                        goal=ground.point;break;
                    }
                }else if(distance<15)Call(false);
                roam=now+Random.Range(2.5f,6.6f);
            }
            heading=goal-pos;heading.y=0;
            if(heading.sqrMagnitude<.36f)heading=Vector3.zero;
        }
        bool Path(Vector3 position,Vector3 dir,float distance,out RaycastHit floor){
            var probe=position+dir*distance;
            floor=default;
            if(!CoastWildlife.Surface(probe,out floor)||Mathf.Abs(floor.point.y-(Airborne?groundY:position.y))>.12f+distance*.48f)return false;
            var centre=probe+Vector3.up*(bird?.225f:cat?.64f:1.02f);
            float reach=bird?.104f:cat?.58f:.775f;
            int count=Physics.OverlapCapsuleNonAlloc(centre-transform.forward*reach,centre+transform.forward*reach,radius+.03f,
                overlap,~((1<<CoastRules.LandLayer)|(1<<4)),QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++){
                var p=overlap[i].transform;
                if(p.IsChildOf(transform)||Mounted && (p.IsChildOf(manager.Player) || SharedCoast.Other && p.IsChildOf(SharedCoast.Other)))continue;
                if(cat&&p.IsChildOf(manager.Player))continue;
                return false;
            }
            if(Mounted&&Physics.CheckCapsule(probe+Vector3.up*1.6f,probe+Vector3.up*2.28f,.33f,CoastRules.FloorMask,QueryTriggerInteraction.Ignore))return false;
            return true;
        }
        void Update(){
            if(!manager||!manager.Player)return;
            float now=Time.time,dt=Mathf.Min(.075f,Time.deltaTime);
            if(dt<=0)return;
            if(!Alive){
                float t=Mathf.SmoothStep(0,1,(now-dead)/.71f);
                body.localRotation=Quaternion.Euler(0,0,t*87);body.localPosition=bodyPoint*(1-t*.62f);return;
            }
            var pos=transform.position;
            float d=(Focus.position-pos).magnitude;
            if(SharedCoast.Visiting){ReplicaStep(now,dt);return;}
            if(Mounted)heading=now-rideAt<.32f?input:Vector3.zero;
            else if(now>=thinking)Think(now,d);
            float target=Mounted?heading.magnitude*run:heading.sqrMagnitude>.001f?(Alarmed?run:Walk):0;
            if(heading.sqrMagnitude>.001f){
                var face=Quaternion.LookRotation(heading.normalized);
                transform.rotation=Quaternion.RotateTowards(transform.rotation,face,dt*(bird?255:Mounted?154:136));
                target*=Mathf.Clamp01(Vector3.Dot(heading.normalized,transform.forward)*1.35f);
            }
            Speed=Mathf.MoveTowards(Speed,target,dt*(target<Speed?run*3:run*1.6f));
            if(Speed>.01f){
                Vector3 travel=transform.forward;
                if(Path(pos,travel,Speed*dt,out var hit)){
                    if(Airborne){
                        groundY=hit.point.y;
                        transform.position=new Vector3(hit.point.x,pos.y,hit.point.z);
                    }else transform.position=hit.point;
                    tilt=Mathf.Clamp(Vector3.Dot(hit.normal,travel)*57,-16,16);
                }else{
                    Speed=0;
                    if(!Mounted){
                        var off=Quaternion.Euler(0,Random.value>.5f?76:-76,0)*travel;
                        heading=off;goal=pos+off*3;thinking=now+.85f;roam=now+1;
                    }
                }
            }
            if(Airborne)FlightStep(dt);
            float rate=Speed/(bird?.32f:cat?2.2f:Kind==WildKind.Horse?3.38f:2.4f);
            phase=(phase+dt*rate)%1;
            if(!Airborne&&Kind==WildKind.Horse&&Speed>.24f&&d<25){
                step+=dt*rate*4;
                if(step>=1){step-=1;CoastWildlife.Hoof?.Invoke(transform,Running);}
            }
            pose=Mathf.MoveTowards(pose,Mathf.Clamp01(Speed/Walk),dt*6);
            if(Mounted||d<32||view.isVisible)Animate(now);
        }
        void Animate(float time){
            fold=Mathf.MoveTowards(fold,Airborne?1f:0f,Time.deltaTime*6);
            float angle=phase*6.2831853f;
            float fast=Mathf.InverseLerp(Walk,run,Speed);
            float t=time+entry.id;
            float dip=bird?Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*4)),4):Mathf.Max(0,Mathf.Sin(t*.71f));
            float pulse=Mathf.Sin(Mathf.Clamp01((time-kick)/.46f)*Mathf.PI);
            body.localPosition=bodyPoint+Vector3.up*((.004f*Mathf.Sin(t*2.5f)+pose*(.018f+.036f*fast)*Mathf.Sin(angle*2))*(bird?.23f:1)+pulse*.14f);
            body.localRotation=Quaternion.Euler(tilt*.48f+Mathf.Sin(angle*2)*pose*(bird?4:2)-pulse*17,0,Mathf.Sin(angle)*pose*2);
            neck.localRotation=Quaternion.Euler((1-pose)*(Mounted?1:bird?32:cat?6:26)*dip+pose*6*Mathf.Sin(angle*2),Mathf.Sin(t*.83f)*(Mounted?1:7),0);
            head.localRotation=Quaternion.Euler(Mathf.Sin(t*1.4f)*3-pulse*14,3*Mathf.Sin(t*2),0);
            if(tail)tail.localRotation=Quaternion.Euler(-5*pose+2*Mathf.Sin(t),18*Mathf.Sin(t*1.45f),7*Mathf.Sin(t*1.7f));
            if(tip)tip.localRotation=Quaternion.Euler(10*Mathf.Sin(t+angle*pose),11*Mathf.Cos(t*1.7f),17*Mathf.Sin(t*1.4f));
            for(int i=0;i<(bird?2:4);i++){
                float a=angle+(i%2==1?Mathf.PI:0)+(i>1?Mathf.Lerp(1.58f,Mathf.PI,fast):0);
                float lift=Mathf.Max(0,Mathf.Cos(a));
                float stride=(bird?33:cat?24:18)+fast*14;
                float hip=-Mathf.Sin(a)*stride*pose;
                float knee=(i<2&&!bird?-1:1)*lift*(21+fast*18)*pose;
                hip-=knee*.55f;
                if(fold>0){
                    hip=Mathf.Lerp(hip,i<2?32:-27,fold);
                    knee=Mathf.Lerp(knee,i<2?-76:61,fold);
                }
                leg[i*3].localRotation=Quaternion.Euler(hip,0,0);
                leg[i*3+1].localRotation=Quaternion.Euler(knee,0,0);
                leg[i*3+2].localRotation=Quaternion.Euler(-hip-knee+lift*pose*9,0,0);
            }
        }
    }
}
