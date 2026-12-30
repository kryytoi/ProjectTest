using ProjectTest.Menu;
using ProjectTest.Mobile;
using UnityEngine;
namespace ProjectTest.Gameplay
{
    // Player graph, outfit, hands and held models without a second input reader,
    // microphone, camera, admintools, save writer or CharacterController.
    [DefaultExecutionOrder(-50)]
    public sealed class LinkSurvivor:MonoBehaviour
    {
        public bool Dead {get;private set;}
        public string Motion=>stride?.State;
        internal PeerPose Pose {get;private set;}
        PlayerEquipmentView equipment;
        StrideController stride;
        CapsuleCollider shape;
        Transform model;
        Animator animator;
        Vector3 last,goal;
        Quaternion start,heading;
        float arrived,interval=.08f;
        bool backwards;
        internal void Create(PeerPose pose,PlayerOutfit.Appearance look)
        {
            model=new GameObject("Partner rig").transform;
            model.SetParent(transform,false);
            var clothes=model.gameObject.AddComponent<PlayerOutfit>();
            clothes.UsePartnerLook(look);
            clothes.Build(PlayerIdleAnimation.StandardHeight);
            var body=PlayerIdleAnimation.TryBuild(model,PlayerIdleAnimation.StandardHeight,true);
            animator=body.GetComponent<Animator>();
            clothes.FollowSkeleton(body.transform);clothes.Refresh();
            stride=new StrideController(animator);
            equipment=gameObject.AddComponent<PlayerEquipmentView>();
            equipment.Partner(model);
            shape=gameObject.AddComponent<CapsuleCollider>();
            shape.radius=.265f;
            Receive(pose);
        }
        internal void Receive(PeerPose p)
        {
            var dir=Quaternion.Euler(0,p.yaw,0);
            backwards=Pose!=null && Vector3.Dot(dir*Vector3.forward,p.point-Pose.point)<-.007f;
            if(Pose==null || (p.point-transform.position).sqrMagnitude>16)
                transform.SetPositionAndRotation(p.point,dir);
            float now=Time.unscaledTime;
            start=transform.rotation;last=transform.position;
            goal=p.point;heading=dir;
            interval=Mathf.Clamp(now-arrived,.052f,.14f);arrived=now;
            Pose=p;
            shape.height=p.Has(1)?1.21f:1.8f;shape.center=Vector3.up*(shape.height*.5f);
            shape.enabled=!p.Has(4)&&!p.Has(64)&&!p.Has(128);
            if(p.Has(4) && !Dead)stride.Die();
            if(!p.Has(4) && Dead)stride.Reset();
            Dead=p.Has(4);
            equipment.PartnerGear(p);
        }
        internal void Act(PeerAction action)
        {
            if(Dead || !equipment)return;
            switch(action.action){
                case 1:case 2:equipment.Swing(action.action==2);break;
                case 3:
                    equipment.Recoil();
                    var barrel=equipment.MuzzlePosition;
                    GameplayEffects.Flash(barrel);
                    GameplayEffects.Tracer(barrel,action.point);
                    CoastAudio.Fire(barrel);
                    if(!LanRoom.IsGuest)CoastWildlife.Instance?.Noise(barrel,46);
                    break;
                case 4:equipment.BeginReload(Mathf.Clamp(action.duration,.15f,7));break;
            }
        }
        void Update()
        {
            if(Pose==null)return;
            float t=(Time.unscaledTime-arrived)/interval;
            transform.SetPositionAndRotation(Vector3.Lerp(last,goal,t),Quaternion.Slerp(start,heading,t));
            if(Dead)return;
            var p=Pose;
            stride.Tick(Time.unscaledTime-arrived>.4f?0:p.speed,backwards,p.Has(1),p.Has(2),p.rise,p.Has(8),p.Has(64)||p.Has(128),p.Has(128),4.5f);
        }
    }

    public sealed partial class SharedCoast
    {
        readonly PeerPose localPose=new PeerPose();
        void SendPose()
        {
            if(!ready||!live || !motor)return;
            var p=localPose;
            p.point=bag.transform.position;p.yaw=motor.FacingYaw;
            p.speed=motor.PlanarSpeed;p.rise=motor.VerticalSpeed;p.steering=mountSteer;
            p.pitch=Camera.main?Mathf.Clamp(Mathf.DeltaAngle(0,Camera.main.transform.eulerAngles.x),-38,38):0;
            p.flags=(motor.IsCrouching?1:0)|(motor.IsAirborne?2:0)|(motor.IsDying?4:0)|(motor.Swimming?8:0)|
                (combat.Reloading?16:0)|(motor.TrackingView || combat.Aiming?32:0)|
                (combat.rider && combat.rider.Riding?64:0)|(RoadEconomy.Driving?128:0);
            p.health=state.health;p.food=state.food;
            p.weapon=bag.Equipped?.itemId;p.chest=bag.Chestplate?.itemId;p.legs=bag.LegArmor?.itemId;p.helmet=bag.Helmet?.itemId;
            Send("J",p);
        }
        void ReadPose(PeerPose p)
        {
            if(!ready||p==null || !float.IsFinite(p.point.sqrMagnitude+p.yaw+p.speed+p.rise+p.pitch+p.health+p.food)
                || p.point.sqrMagnitude>12000000 || Mathf.Abs(p.point.y)>620)return;
            p.speed=Mathf.Clamp(p.speed,0,24);
            p.pitch=Mathf.Clamp(p.pitch,-50,50);
            p.weapon=ItemCatalog.Get(p.weapon)?.CanHold==true?p.weapon:null;
            if(ItemCatalog.Get(p.chest)?.Armor!=ArmorSlot.Chestplate)p.chest=null;
            if(ItemCatalog.Get(p.helmet)?.Armor!=ArmorSlot.Helmet)p.helmet=null;
            if(ItemCatalog.Get(p.legs)?.Armor!=ArmorSlot.LegArmor)p.legs=null;
            if(room.Host && profile!=null){
                profile.health=Mathf.Clamp(p.health,0,100);profile.food=Mathf.Clamp(p.food,0,100);
                profile.position=p.point;profileDirty=true;
            }
            if(!peer){
                peer=new GameObject("Coast partner").AddComponent<LinkSurvivor>();
                peer.transform.SetParent(transform,false);peer.Create(p,partnerLook);
            }else peer.Receive(p);
            latest=p;
            if(room.Host && float.IsFinite(p.steering.sqrMagnitude)){
                if(visitorHorse && visitorHorse.Alive)visitorHorse.Ride(p.steering);
                if(roads.HasGuestDriver)roads.DriveInput(p.steering);
            }
        }
        public static void Action(int kind,string item,Vector3 start=default,Vector3 point=default,float duration=0)
        {
            if(Current && Current.live && Current.ready){
                if(Current.localPose.weapon!=item)Current.SendPose();
                Current.Send("F",new PeerAction{action=kind,weapon=item,start=start,point=point,duration=duration});
            }
        }
        void PlayEffect(PeerAction action)
        {
            if(!peer || !float.IsFinite(action.point.sqrMagnitude+action.duration) ||
                action.action==3 && (action.point-peer.transform.position).sqrMagnitude>550*550)return;
            OpenStrike(action);
            peer.Act(action);
        }
    }
}
