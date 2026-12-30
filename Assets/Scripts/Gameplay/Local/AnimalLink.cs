using System.Collections.Generic;
using UnityEngine;
namespace ProjectTest.Gameplay
{
    public sealed partial class WildAnimal
    {
        internal int NetworkId=>entry.id;
        internal Transform Focus=>SharedCoast.Nearer(transform.position,manager.Player);
        ActorPose poseFromOwner;
        internal ActorPose ReadActor()=>new ActorPose{
            id=entry.id,kind=(int)Kind,point=transform.position,heading=transform.eulerAngles.y,
            speed=Speed,hp=Health,tilt=tilt,flags=(Airborne?16:0)|(Mounted?1:0)|(Saddled?2:0)|(Alarmed?4:0)|(Time.time-kick<.22f?8:0)
        };
        internal void MirrorRider(){Mounted=true;}
        internal void MirrorAnimal(ActorPose p)
        {
            if(p.hp<=0 && entry.hp>0){
                dead=Time.time;
                foreach(var c in GetComponentsInChildren<Collider>())c.enabled=false;
                Call(true);
            }
            entry.hp=p.hp;
            if((p.flags&2)!=0 && !Saddled && Seat){
                entry.saddled=true;gameObject.AddComponent<Bridle>().Fit(this,head,manager.Player);
            }
            if((p.flags&4)!=0 && !Alarmed)Call(true);
            if((p.flags&4)!=0)alarm=Time.time+.45f;
            if((p.flags&8)!=0 && (poseFromOwner==null || (poseFromOwner.flags&8)==0))kick=Time.time;
            Mounted=(p.flags&1)!=0;
            Airborne=(p.flags&16)!=0;
            Speed=p.speed;tilt=p.tilt;poseFromOwner=p;
        }
        void ReplicaStep(float time,float dt)
        {
            if(poseFromOwner==null)return;
            var t=1-Mathf.Exp(-dt*24);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position,poseFromOwner.point,t),
                Quaternion.Slerp(transform.rotation,Quaternion.Euler(0,poseFromOwner.heading,0),t));
            float rate=Speed/(bird?.32f:cat?2.2f:Kind==WildKind.Horse?3.38f:2.4f);
            phase=(phase+dt*rate)%1;
            if(!Airborne && Kind==WildKind.Horse && Speed>.24f){
                step+=dt*rate*4;
                if(step>=1){step-=1;CoastWildlife.Hoof?.Invoke(transform,Running);}
            }
            pose=Mathf.MoveTowards(pose,Mathf.Clamp01(Speed/Walk),dt*6);
            Animate(time);
        }
    }

    public sealed partial class CoastWildlife
    {
        internal WildAnimal ById(int id){
            if(herd==null)return null;
            foreach(var e in herd.list)if(e.id==id)return e.actor;
            return null;
        }
        internal void ReadFrame(ActorFrame frame,Vector3 position)
        {
            foreach(var e in herd.list)if(e.actor && (e.actor.transform.position-position).sqrMagnitude<114*114)
                frame.wild.Add(e.actor.ReadActor());
        }
        readonly HashSet<int> seenAnimals=new();
        internal void SyncWildlife(List<ActorPose> incoming)
        {
            seenAnimals.Clear();
            foreach(var p in incoming){
                seenAnimals.Add(p.id);
                var target=ById(p.id);
                if(!target){
                    if(p.hp<=0 || p.kind<0 || p.kind>4)continue;
                    var e=new Entry{id=p.id,kind=(WildKind)p.kind,point=p.point,home=p.point,hp=p.hp,yaw=p.heading};
                    if(!skins.TryGetValue(e.kind,out var skin))skins[e.kind]=skin=new AnimalSkin(e.kind);
                    var go=new GameObject(e.kind+" / "+e.id);
                    go.transform.SetParent(transform,false);
                    go.transform.SetPositionAndRotation(p.point,Quaternion.Euler(0,p.heading,0));
                    target=e.actor=go.AddComponent<WildAnimal>();
                    target.Bind(this,e,skin.Attach(go.transform,material));
                    herd.list.Add(e);
                }
                target.MirrorAnimal(p);
            }
            for(int i=herd.list.Count-1;i>=0;i--){
                var e=herd.list[i];
                if(seenAnimals.Contains(e.id))continue;
                if(e.actor)Destroy(e.actor.gameObject);
                herd.list.RemoveAt(i);
            }
        }
    }
    public sealed partial class SharedCoast
    {
        WildAnimal visitorHorse;
        Vector3 mountSteer;
        internal static void SteerMount(Vector3 direction){if(Current)Current.mountSteer=Vector3.ClampMagnitude(direction,1);}
        internal static void JumpMount(){if(Current)Current.room.Send("j");}
        internal static void ReleaseMount(){if(Current){Current.mountSteer=Vector3.zero;Current.room.Send("Y");}}
        bool HorseAction(CoastRequest req,LinkReceipt r){
            var horse=wildlife.ById(req.index);
            if(!horse || !horse.Alive || horse.Kind!=WildKind.Horse || visitorHorse ||
                (horse.transform.position-peer.Pose.point).sqrMagnitude>9 || horse.Mounted)return false;
            if(req.op=="saddle"){
                if(visitor.Count("saddle")<1){r.message="Нужно седло";return false;}
                if(!horse.TrySaddle())return false;
                visitor.Consume("saddle",1);
            }else{
                if(!horse.TryMount())return false;
                visitorHorse=horse;r.horse=req.index;
            }
            BroadcastActors();
            return true;
        }
        void Dismount(){if(visitorHorse)visitorHorse.Dismount();visitorHorse=null;}
    }
}
