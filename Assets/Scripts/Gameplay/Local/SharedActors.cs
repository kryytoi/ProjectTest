using System;
using UnityEngine;
using ProjectTest.Menu;

namespace ProjectTest.Gameplay
{
    public sealed partial class SharedCoast
    {
        CoastFront front;
        CoastWildlife wildlife;
        RoadEconomy roads;
        CoastGuardian guardian;
        KanePort port;
        BreachCircuit circuit;
        float nextActor,nextWorld,attackAt,hitWindow;
        int pellets;
        string lastMission,lastRoad,authorizedWeapon;
        bool guestAttack;
        internal static Transform Nearer(Vector3 origin,Transform local)
        {
            var remote=Other;
            return remote && (!local || (origin-remote.position).sqrMagnitude<(origin-local.position).sqrMagnitude)?remote:local;
        }
        internal static bool HitPlayer(Transform hit,Transform local) =>
            hit && (hit.IsChildOf(local) || Other && hit.IsChildOf(Other));
        internal static void Hurt(Transform hit,CoastVitals local,float amount,ArmorSlot slot,Vector3 start)
        {
            if(OwnerOnline && Other && hit && hit.IsChildOf(Other))
                Current.Send("H",new ToVisitor{damage=amount,slot=slot,source=start});
            else if(!Visiting)local.Damage(amount,slot,start);
        }
        internal static void CreditKill()
        {
            if(OwnerOnline && Current.guestAttack)Current.room.Send("K");
            else WinterBook.Progress(1);
        }
        void BindActors(){
            front=GetComponent<CoastFront>();wildlife=GetComponent<CoastWildlife>();
            roads=bag.GetComponent<RoadEconomy>();guardian=GetComponentInChildren<CoastGuardian>(true);
            port=GetComponent<KanePort>();circuit=GetComponent<BreachCircuit>();
        }
        void ResetActors(){
            Dismount();roads.ReleaseDriver();nextActor=nextWorld=0;
            lastMission=lastRoad=null;pellets=0;attackAt=lastHarvest=hitWindow=0;
        }
        void BroadcastWorld(){
            var f=new MissionFrame{installed=state.installedCrystals,crystals=state.crystalMask,
                hp=state.guardianHealth,respawn=state.guardianReturn,salvo=front.salvo,towers=state.sentryHp};
            guardian.Capture(f);port.Capture(f);f.MarkActors();
            string json=JsonUtility.ToJson(f);
            if(lastMission!=json){room.Send("P"+json);lastMission=json;}
            json=JsonUtility.ToJson(roads.Snapshot());
            if(lastRoad!=json){room.Send("V"+json);lastRoad=json;}
        }
        void BroadcastActors(){
            var f=new ActorFrame();
            Vector3 position=latest!=null?latest.point:profile.position;
            front.ReadFrame(f,position);wildlife.ReadFrame(f,position);
            Send("M",f);
        }
        void SendInitialActors(){lastMission=lastRoad=null;BroadcastWorld();BroadcastActors();}
        void TickActors(float t)
        {
            if(!room.Host)return;
            if(t>=nextActor){nextActor=t+.105f;BroadcastActors();}
            if(t>=nextWorld){nextWorld=t+(roads.HasGuestDriver||RoadEconomy.Driving||port.Boss||guardian.Healing?.10f:.23f);BroadcastWorld();}
            if(visitorHorse && !visitorHorse.Alive)Dismount();
        }
        void ReadActors(char tag,string data){
            switch(tag){
                case 'M':
                    var f=JsonUtility.FromJson<ActorFrame>(data);
                    front.SyncFighters(f.fighters);wildlife.SyncWildlife(f.wild);break;
                case 'P':
                    var world=JsonUtility.FromJson<MissionFrame>(data);
                    world.UnpackActors();
                    if(state.crystalMask!=world.crystals || state.installedCrystals!=world.installed){
                        state.crystalMask=world.crystals;state.installedCrystals=world.installed;circuit.Refresh();
                    }
                    bool changed=false;
                    for(int i=0;i<state.sentryHp.Length;i++){
                        if(state.sentryHp[i]==world.towers[i])continue;
                        state.sentryHp[i]=world.towers[i];front.Sentry(i)?.RestoreHealth(world.towers[i]);changed=true;
                    }
                    if(changed)front.RefreshGuns();
                    front.MirrorShot(world.salvo);
                    guardian.Mirror(world);port.Mirror(world);break;
                case 'V':roads.ApplyTraffic(JsonUtility.FromJson<Traffic>(data));break;
                case 'K':WinterBook.Progress(1);break;
                case 'Z':GameplayHud.ShowToast(data);break;
            }
        }
        void ReadActorCommand(char tag,string data){
            if(tag=='j' && visitorHorse && peer && !peer.Dead)visitorHorse.TryJump();
            if(tag=='Y'){Dismount();roads.ReleaseDriver();BroadcastWorld();}
        }
        bool OtherCommand(CoastRequest req,LinkReceipt r){
            bool ok;
            switch(req.op){
                case "crystal":ok=circuit.VisitCrystal(req.index,peer.Pose.point);break;
                case "lever":ok=KanePort.Pull(peer.Pose.point);break;
                case "drive":case "refill":
                    ok=!visitorHorse && roads.GuestDrive(req,peer.Pose.point,visitor,r);break;
                case "saddle":case "ride":
                    ok=!roads.HasGuestDriver && HorseAction(req,r);break;
                default:return false;
            }
            if(ok)BroadcastWorld();
            return ok;
        }
        void OpenStrike(PeerAction action)
        {
            if(!room.Host || !peer || peer.Dead || action.action<1||action.action>3 || !float.IsFinite(action.point.sqrMagnitude))return;
            var weapon=ItemCatalog.Get(action.weapon);
            if(weapon==null || weapon.Id!=peer.Pose.weapon || (action.action==3?weapon.Kind!=ItemKind.Weapon:weapon.Kind!=ItemKind.Tool))return;
            float now=Time.unscaledTime;
            if(now+.028f<attackAt)return;
            attackAt=now+Mathf.Clamp(weapon.FireInterval*.64f,.018f,2);
            hitWindow=now+(action.action==3?.6f:1.55f);
            authorizedWeapon=action.weapon;
            pellets=Mathf.Clamp(weapon.Pellets,1,32);
        }
        internal static void EnemyHit(string kind,int id,Vector3 point)
        {
            var c=Current;
            if(!c||!Visiting || !c.ready || !c.bag || c.motor.IsDying)return;
            c.Send("A",new ActorStrike{kind=kind,id=id,point=point,weapon=c.bag.Equipped?.itemId});
        }
        void Strike(ActorStrike hit)
        {
            if(!peer || peer.Dead || latest==null || !float.IsFinite(hit.point.sqrMagnitude) ||
                pellets<=0 || Time.unscaledTime>hitWindow || hit.weapon!=authorizedWeapon)return;
            var weapon=ItemCatalog.Get(authorizedWeapon);
            if(weapon==null)return;
            pellets--;
            Vector3 origin=latest.point+Vector3.up*(latest.Has(1)?.94f:1.35f);
            float reach=weapon.Kind==ItemKind.Tool?3.6f:weapon.Range+2;
            if((origin-hit.point).sqrMagnitude>reach*reach)return;
            if(Physics.Linecast(origin,hit.point,out var wall,CoastRules.FloorMask,QueryTriggerInteraction.Ignore) &&
                (wall.point-hit.point).sqrMagnitude>1.55f){
                // The client sends the pivot, so the first impact can be on the
                // gun itself. An unrelated wall must still intercept the round.
                bool sameGun=hit.kind=="gun" && hit.id>=0 && hit.id<10 && front.Sentry(hit.id) &&
                    wall.collider.GetComponentInParent<CoastTarget>()==front.Sentry(hit.id);
                bool samePort=hit.kind=="port" && hit.id>=0 && hit.id<4 && port.Guns[hit.id] &&
                    wall.collider.GetComponentInParent<PortTarget>()==port.Guns[hit.id];
                if(!sameGun && !samePort)return;
            }
            float amount=weapon.Damage;
            guestAttack=true;
            bool Near(Transform t)=>t && (t.position-hit.point).sqrMagnitude<10;
            try{
                switch(hit.kind){
                    case "npc":var actor=front.FindActor(hit.id);if(actor && Near(actor.transform))actor.Hit(amount);break;
                    case "gun":
                        if(hit.id>=0 && hit.id<10 && front.Sentry(hit.id) is CoastTarget turret && (turret.Origin-hit.point).sqrMagnitude<2)
                            turret.Hit(amount);
                        break;
                    case "wild":var animal=wildlife.ById(hit.id);if(animal && Near(animal.transform))animal.Hit(amount);break;
                    case "boss":if(Near(guardian.transform))guardian.Hit(amount);break;
                    case "port":
                        var target=hit.id==5?port.Boss:hit.id==4?port.Drone:hit.id>=0 && hit.id<4?port.Guns[hit.id]:null;
                        if(target && Near(target.transform))target.Hit(amount);
                        break;
                    case "drum":
                        roads.SharedDrum(hit.id,origin,reach,amount);break;
                }
            }finally{guestAttack=false;}
            nextActor=nextWorld=0;
        }
    }
}
