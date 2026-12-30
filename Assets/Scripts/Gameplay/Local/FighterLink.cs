using System;
using System.Collections.Generic;
using ProjectTest.Mobile;
using UnityEngine;
namespace ProjectTest.Gameplay
{
    [Serializable]internal sealed class ActorPose
    {
        public int id,kind,flags;
        public float heading,speed,hp,tilt;
        public Vector3 point;
    }
    [Serializable]internal sealed class ActorFrame
    {
        public List<ActorPose> fighters=new(),wild=new();
        public bool hangar;
    }
    public sealed partial class CoastTarget
    {
        internal int NetworkId;
        Transform Focus=>SharedCoast.Nearer(transform.position,front.Player);
        Vector3 FocusEye=>Focus.position+Vector3.up*1.23f;
        ActorPose remotePose;
        internal ActorPose ReadActor()=>new ActorPose{
            id=NetworkId,kind=(int)Role,point=transform.position,heading=transform.eulerAngles.y,
            speed=move.magnitude,hp=HP,tilt=gear?gear.npcPitch:0,
            flags=(alerted?1:0)|(Firing?2:0)|(Time.time-flinch<.17f?4:0)
        };
        internal void AcceptActor(ActorPose p)
        {
            if(p.hp<=0 && HP>0){
                down=Time.time;HP=0;
                if(motor)motor.enabled=false;
                else if(TryGetComponent<Collider>(out var c))c.enabled=false;
                if(clips)clips.Stop();
                if(gear)gear.enabled=false;
            }
            if(p.hp>0)HP=p.hp;
            alerted=(p.flags&1)!=0;
            if((p.flags&2)!=0 && (remotePose==null || (remotePose.flags&2)==0)){
                lastShot=Time.time;
                if(melee)CoastAudio.Call(transform,"Zombie",true);
                else if(gear){gear.Recoil();GameplayEffects.Flash(gear.MuzzlePosition);CoastAudio.Fire(gear.MuzzlePosition);}
            }
            if((p.flags&4)!=0 && (remotePose==null || (remotePose.flags&4)==0))flinch=Time.time;
            if(gear)gear.npcPitch=p.tilt;
            if(clips)PlayerIdleAnimation.ApplyStride(clips,p.speed,3,false);
            remotePose=p;
        }
        void MoveReplica()
        {
            if(remotePose==null)return;
            var t=1-Mathf.Exp(-Time.deltaTime*23);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position,remotePose.point,t),
                Quaternion.Slerp(transform.rotation,Quaternion.Euler(0,remotePose.heading,0),t));
            if(blades!=null)foreach(var disk in blades)disk.Rotate(0,Time.deltaTime*1440,0);
            if(spinner && Firing)spinner.Rotate(0,0,Time.deltaTime*940);
        }
    }
    public sealed partial class CoastFront
    {
        int serial,second=-1,secondIndex;
        readonly List<CoastTarget> extra=new();
        readonly Dictionary<int,CoastTarget> replicas=new();
        readonly HashSet<int> visibleFighters=new();
        readonly List<int> staleFighters=new();
        static int NearSite(Transform actor){
            if(!actor)return -1;
            if((actor.position-centre).sqrMagnitude<112*112)return 10;
            for(int i=0;i<sites.Length;i++)if((actor.position-sites[i]).sqrMagnitude<92*92)return i;
            return -1;
        }
        void SecondPatrol(int id,float now)
        {
            if(second!=id){
                foreach(var unit in extra)if(unit)Destroy(unit.gameObject);
                extra.Clear();second=id;secondIndex=0;
            }
            if(id<0 || id>=sites.Length || secondIndex>=4)return;
            int k=secondIndex;
            var role=(CoastRole)(k+5);
            bool saved=posts.TryGetValue((id,role),out var record) && record.reset>now;
            if(saved && record.hp<=0){secondIndex++;return;}
            for(int round=0;round<12;round++){
                var a=k*1.57f+.38f+round*2.4f;
                Vector3 p=sites[id]+new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*(16+k*3+round);
                if(!CoastWildlife.Surface(p,out var hit))continue;
                p=hit.point+Vector3.up*.08f;
                if(Physics.CheckCapsule(p+Vector3.up*.38f,p+Vector3.up*1.48f,.31f,~0,QueryTriggerInteraction.Ignore))continue;
                var unit=Deploy(role,p);live.Remove(unit);extra.Add(unit);unit.Post=id;
                if(saved)unit.RestoreHealth(record.hp);
                secondIndex++;break;
            }
        }
        void GuestHangar()
        {
            if(Time.time<scan)return;
            scan=Time.time+.35f;
            bool need=NearSite(Player)==10;
            if(need && !bay)bay=FieldKit.Hangar(transform,centre,orientation,turrets);
            if(bay && bay.gameObject.activeSelf!=need)bay.gameObject.SetActive(need);
        }
        internal void ReadFrame(ActorFrame snapshot,Vector3 position)
        {
            void Take(List<CoastTarget> group){
                foreach(var t in group)if(t && (t.transform.position-position).sqrMagnitude<142*142)
                    snapshot.fighters.Add(t.ReadActor());
            }
            Take(live);Take(extra);Take(infected);
        }
        internal CoastTarget FindActor(int id){
            foreach(var t in live)if(t && t.NetworkId==id)return t;
            foreach(var t in extra)if(t && t.NetworkId==id)return t;
            foreach(var t in infected)if(t && t.NetworkId==id)return t;
            return null;
        }
        internal void SyncFighters(List<ActorPose> snapshot)
        {
            visibleFighters.Clear();
            foreach(var p in snapshot){
                if(p.kind<0||p.kind>9)continue;
                visibleFighters.Add(p.id);
                if(!replicas.TryGetValue(p.id,out var target)||!target){
                    if(p.hp<=0)continue;
                    target=Deploy((CoastRole)p.kind,p.point);
                    target.NetworkId=p.id;
                    target.transform.rotation=Quaternion.Euler(0,p.heading,0);
                    replicas[p.id]=target;
                }
                target.AcceptActor(p);
            }
            staleFighters.Clear();
            foreach(var pair in replicas)if(!visibleFighters.Contains(pair.Key)){
                live.Remove(pair.Value);if(pair.Value)Destroy(pair.Value.gameObject);staleFighters.Add(pair.Key);
            }
            foreach(int id in staleFighters)replicas.Remove(id);
        }
    }
}
