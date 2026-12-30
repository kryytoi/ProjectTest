using System;
using UnityEngine;
using ProjectTest.Mobile;
namespace ProjectTest.Gameplay
{
    [Serializable]internal sealed class MissionFrame
    {
        public int crystals,installed;
        // Unity may restore missing reference fields as default objects at the origin.
        public int present;
        public void MarkActors() => present=(scorpion==null?0:1)|(kane==null?0:2)|(drone==null?0:4);
        public void UnpackActors()
        {
            if((present&1)==0)scorpion=null;
            if((present&2)==0)kane=null;
            if((present&4)==0)drone=null;
        }
        public float[] towers;
        public float hp,shield,bridge,door;
        public long respawn;
        public KaneState lab;
        public ActorPose scorpion,kane,drone;
        public int attack,motion,gun,salvo,portSalvo;
        public Vector3 aim;
    }
    public sealed partial class CoastGuardian
    {
        int attackCode,lastMove;
        internal void Capture(MissionFrame f)
        {
            f.shield=shield;
            if(!actor || !body || !body.activeSelf || !motion)return;
            f.scorpion=new ActorPose{point=transform.position,heading=transform.eulerAngles.y,
                speed=actor.enabled?actor.velocity.magnitude:0,flags=(motion.Healing?1:0)|(motion.Aiming?2:0)};
            f.aim=motion.Target;f.motion=lastMove;f.attack=attackCode;
        }
        ActorPose pose;
        internal void Mirror(MissionFrame f)
        {
            var s=vitals.State;
            float prior=s.guardianHealth;
            s.guardianHealth=f.hp;s.guardianReturn=f.respawn;
            var before=pose;pose=f.scorpion;
            if(pose==null){
                if(body && body.activeSelf){body.SetActive(false);actor.enabled=false;}
                if(previous!=-1){vitals.BossLabel("");previous=-1;}
                return;
            }
            if(f.hp<=0){
                if(motion && prior>0){motion.Fall();actor.enabled=false;death=Time.time;}
                if(previous!=-1){vitals.BossLabel("");previous=-1;}
                return;
            }
            if(!body || !body.activeSelf)Spawn();
            shield=f.shield;
            if(prior>f.hp)motion.Hurt();
            motion.Protected=shield>0;
            motion.Target=f.aim;motion.Healing=(pose.flags&1)!=0;motion.Aiming=(pose.flags&2)!=0;
            motion.Stride(pose.speed);
            if(before!=null && attackCode!=f.attack){
                if(f.motion==1)motion.Drill();
                if(f.motion==2)motion.Charge();
                if(f.motion==3){motion.Shoot();CoastAudio.Fire(motion.Muzzle);GameplayEffects.Tracer(motion.Muzzle,f.aim);}
            }
            attackCode=f.attack;
            int hp=Mathf.CeilToInt(f.hp);
            if((bag.transform.position-pose.point).sqrMagnitude<32*32){
                if(previous!=hp||f.shield>0)vitals.BossHealth("СКОРПИОН",hp,15,Mathf.CeilToInt(shield));
                previous=hp;
            }else if(previous!=-1){vitals.BossLabel("");previous=-1;}
        }
        void LateUpdate()
        {
            if(!SharedCoast.Visiting||pose==null || !body || !body.activeSelf)return;
            float t=1-Mathf.Exp(-Time.deltaTime*23);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position,pose.point,t),Quaternion.Slerp(transform.rotation,Quaternion.Euler(0,pose.heading,0),t));
        }
    }

    public sealed partial class KanePort
    {
        int shotNumber,portSalvo;
        MissionFrame remote;
        internal void Capture(MissionFrame f)
        {
            f.lab=state;f.door=openDoor;f.gun=shotNumber;f.portSalvo=portSalvo;
            f.bridge=Open?1:state.unlocked?Mathf.SmoothStep(0,1,(Time.time-moveAt)/4):0;
            if(Boss && Boss.gameObject.activeSelf)f.kane=new ActorPose{point=Boss.transform.position,heading=Boss.transform.eulerAngles.y,speed=body.enabled?body.velocity.magnitude:0};
            if(Drone && Drone.gameObject.activeSelf)f.drone=new ActorPose{point=Drone.transform.position,heading=Drone.transform.eulerAngles.y};
        }
        internal void Mirror(MissionFrame f){
            remote=f;
            if(portSalvo!=f.portSalvo){
                portSalvo=f.portSalvo;
                var emitter=Guns[portSalvo&3];
                if(emitter && emitter.gameObject.activeInHierarchy){
                    var origin=emitter.transform.position-emitter.transform.forward*1.2f;
                    GameplayEffects.Flash(origin);CoastAudio.Fire(origin);
                }
            }
            var hp=state.hp;
            state.hp=f.lab.hp;state.drone=f.lab.drone;state.sentries=f.lab.sentries;
            state.unlocked=f.lab.unlocked;state.engaged=f.lab.engaged;
            Open=f.bridge>=.9999f;
            SetBridge(f.bridge);openDoor=f.door;Doors();
            for(int i=0;i<4;i++)if(Guns[i])Guns[i].gameObject.SetActive(state.sentries[i]>0);
            if(f.kane!=null && !Boss && state.hp>0)Spawn();
            if(Boss && state.hp>0)Boss.gameObject.SetActive(f.kane!=null);
            if(Drone)Drone.gameObject.SetActive(f.drone!=null && state.drone>0 && state.hp>0);
            if(Boss && hp>0 && state.hp<=0){death=Time.time;body.enabled=false;gear.enabled=false;gait.Stop();}
            if(Boss && state.hp>0 && f.kane!=null){
                PlayerIdleAnimation.ApplyStride(gait,f.kane.speed,3,false);
                if(f.gun!=shotNumber){gear.Recoil();CoastAudio.Fire(gear.MuzzlePosition);GameplayEffects.Flash(gear.MuzzlePosition);}
                shotNumber=f.gun;
                if((player.position-Boss.transform.position).sqrMagnitude<35*35){
                    if(lastHP!=Mathf.CeilToInt(state.hp)){lastHP=Mathf.CeilToInt(state.hp);vitals.BossHealth("КЕЙН",lastHP,5);}
                    return;
                }
            }
            if(lastHP!=-1){lastHP=-1;vitals.BossLabel("");}
        }
        void MirrorKane(float dt)
        {
            if(remote==null || !dock || !dock.gameObject.activeSelf)return;
            float t=1-Mathf.Exp(-dt*23);
            if(Open)foreach(var gun in Guns)if(gun && gun.gameObject.activeSelf){
                var aim=SharedCoast.Nearer(gun.transform.position,player).position+Vector3.up*1.18f-gun.transform.position;
                if(aim.sqrMagnitude>.01f && aim.sqrMagnitude<58*58)
                    gun.transform.rotation=Quaternion.RotateTowards(gun.transform.rotation,Quaternion.LookRotation(-aim),dt*130);
            }
            void Move(Transform target,ActorPose p){
                target.SetPositionAndRotation(Vector3.Lerp(target.position,p.point,t),Quaternion.Slerp(target.rotation,Quaternion.Euler(0,p.heading,0),t));
            }
            if(Boss && death>=0){
                float q=Mathf.SmoothStep(0,1,(Time.time-death)/.84f);
                Boss.transform.GetChild(0).localRotation=Quaternion.Euler(87*q,0,0);
                if(q>=1)Boss.gameObject.SetActive(false);
            }else if(Boss && remote.kane!=null)Move(Boss.transform,remote.kane);
            if(Drone && remote.drone!=null && Drone.gameObject.activeSelf){
                Move(Drone.transform,remote.drone);
                foreach(var blade in props)blade.Rotate(0,dt*1960,0);
            }
        }
    }
}
