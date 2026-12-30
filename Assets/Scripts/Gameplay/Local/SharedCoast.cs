using System;
using System.Collections.Generic;
using ProjectTest.Menu;
using ProjectTest.Mobile;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectTest.Gameplay
{
    // One instance per Coast scene. The owner alone writes the island save.
    // The guest keeps their own controls, camera and survival loop.
    [DefaultExecutionOrder(-75)]
    public sealed partial class SharedCoast:MonoBehaviour
    {
        internal static SharedCoast Current {get;private set;}
        internal static bool Visiting=>LanRoom.IsGuest;
        internal static bool Busy=>Visiting && (!Current || !Current.ready || Current.pending>0);
        internal static Transform Other=>Current && Current.live && Current.peer && !Current.peer.Dead ? Current.peer.transform:null;
        internal static bool OwnerOnline=>Current && Current.live && Current.room.Host;
        public bool Ready=>ready;
        public bool PeerPresent=>live && peer;
        public int Pending=>pending;
        public static void DirtyBuildings(){if(OwnerOnline)Current.buildDirty=true;}
        public static void DirtyDrops(){if(OwnerOnline)Current.dropDirty=true;}
        public static void DirtyLoot(){if(OwnerOnline)Current.lootDirty=true;}

        LanRoom room;
        PlayerInventory bag,visitor;
        PlayerCombat combat;
        MobilePlayerController motor;
        CoastPlayerState state;
        CoastVitals vitals;
        ConstructionSystem builds;
        CoastResources resources;
        CoastLootSystem loot;
        LinkSurvivor peer;
        VisitProfile profile;
        string profileFile;
        bool ready,live,quitting,applying,bagDirty,profileDirty,buildDirty,dropDirty,lootDirty;
        int seenGeneration,seq,pending,received;
        float nextPose,nextStatus,nextProfile,pendingSince;
        Text status;
        GameObject waiting;
        PeerPose latest;
        PlayerOutfit.Appearance partnerLook;
        public void Bind(PlayerInventory inventory,CoastPlayerState world,ConstructionSystem settlement,
            CoastResources trees,CoastLootSystem boxes,CoastVitals health,PlayerCombat weapons)
        {
            Current=this;room=LanRoom.Current;bag=inventory;state=world;builds=settlement;
            resources=trees;loot=boxes;vitals=health;combat=weapons;
            motor=inventory.GetComponent<MobilePlayerController>();
            ready=room.Host;
            var canvas=MenuUI.Canvas("Local session",transform,null,68);
            var safe=MenuUI.Rect("Wireless status",canvas.transform,Vector2.zero,Vector2.one);
            var cutout=Screen.safeArea;
            if(Screen.width>0 && Screen.height>0){
                safe.anchorMin=new Vector2(cutout.xMin/Screen.width,cutout.yMin/Screen.height);
                safe.anchorMax=new Vector2(cutout.xMax/Screen.width,cutout.yMax/Screen.height);
            }
            var strip=MenuUI.Box("Room",safe,new Vector2(.022f,.807f),new Vector2(.281f,.858f),MenuUI.PanelGlass);
            strip.GetComponent<Image>().raycastTarget=false;
            status=MenuUI.Label("Connected",strip,"",15,new Vector2(.04f,0),new Vector2(.96f,1),TouchHud.Ice);
            status.resizeTextForBestFit=true;status.resizeTextMinSize=9;status.resizeTextMaxSize=15;
            if(Visiting){
                bag.Changed+=LocalChanged;
                waiting=MenuUI.Box("Joining",canvas.transform,Vector2.zero,Vector2.one,new Color(.032f,.048f,.06f,.97f),false).gameObject;
                waiting.GetComponent<Image>().raycastTarget=true;
                MenuUI.Label("Joining",waiting.transform,"Синхронизация мира…",23,Vector2.zero,Vector2.one,MenuUI.Accent,TextAnchor.MiddleCenter);
                MobilePlayerController.UIBlocked=true;
                pendingSince=Time.unscaledTime;
                var key=CoastRules.TestMode?"ProjectTest.Review.Visitor":"ProjectTest.Visitor";
                var id=PlayerPrefs.GetString(key,"");
                if(!Guid.TryParseExact(id,"N",out _)){id=Guid.NewGuid().ToString("N");PlayerPrefs.SetString(key,id);PlayerPrefs.Save();}
                Send("?",new JoinIdentity{id=id,look=PlayerOutfit.Appearance.Local()});
            }
            else{
                var carrier=new GameObject("Visitor inventory");
                carrier.SetActive(false);carrier.transform.SetParent(transform,false);
                visitor=carrier.AddComponent<PlayerInventory>();
            }
            BindActors();
        }
        void LocalChanged(){if(!applying && ready && Visiting)bagDirty=true;}
        void SaveVisitor()
        {
            if(!room.Host || profile==null || string.IsNullOrEmpty(profileFile) || !visitor)return;
            profile.inventory=visitor.PackVisit();
            CoastRules.Write(profileFile,profile);
            profileDirty=false;
        }
        void BeginVisit(JoinIdentity identity)
        {
            if(!room.Host || live || !Guid.TryParseExact(identity?.id,"N",out var guid))return;
            partnerLook=identity.look;
            profileFile="visitor-"+guid.ToString("N")+".json";
            profile=CoastRules.Read<VisitProfile>(profileFile);
            if(!visitor.Visit(profile.inventory))visitor.NewVisitor();
            profile.inventory=visitor.PackVisit();
            var point=bag.transform.position;
            for(int i=0;i<8;i++){
                var test=point+Quaternion.Euler(0,i*45,0)*Vector3.right*1.65f;
                if(!CoastRules.Ground(test,out var hit)||Mathf.Abs(hit.y-point.y)>.75f ||
                   Physics.CheckCapsule(hit+Vector3.up*.39f,hit+Vector3.up*1.49f,.31f,~0,QueryTriggerInteraction.Ignore))continue;
                point=hit;break;
            }
            if(profile.health<=0){profile.health=100;profile.food=100;}
            profile.position=point;
            live=true;received=0;
            room.ListenForDiscovery(false);
            Send("W",new WorldWelcome{now=CoastRules.Now,guest=profile,layout=loot.RoomLayout,look=PlayerOutfit.Appearance.Local(),spawn=point,ownerYaw=motor.FacingYaw});
            buildDirty=dropDirty=lootDirty=true;
            FlushWorld();
            Send("T",resources.NetworkSnapshot());
            SendInitialActors();
            room.Send("!");
            GameplayHud.ShowToast("Напарник подключился");
        }
        void Welcome(WorldWelcome w)
        {
            if(ready || live || !Visiting || w?.guest==null)return;
            partnerLook=w.look;
            CoastRules.GuestOffset=w.now-DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if(!bag.Visit(w.guest.inventory))throw new InvalidOperationException("Visitor save");
            state.health=Mathf.Clamp(w.guest.health,1,100);state.food=Mathf.Clamp(w.guest.food,0,100);
            CoastWorld.Instance.Teleport(w.spawn);
            loot.Bind(bag,w.layout);
            // Roadside placement excludes areas reserved by the owner's layout.
            roads=bag.gameObject.AddComponent<RoadEconomy>();
            roads.Bind(bag);
            motor.FaceDirection(Quaternion.Euler(0,w.ownerYaw,0)*Vector3.forward);
            live=true;
        }
        void Send<T>(string tag,T data)=>room.Send(tag+JsonUtility.ToJson(data));
        void FlushBag()
        {
            if(bagDirty && ready && Visiting && pending==0){Send("I",bag.PackVisit());bagDirty=false;}
        }
        void FlushWorld()
        {
            if(!live||!room.Host)return;
            if(buildDirty){buildDirty=false;Send("B",builds.NetworkSnapshot);}
            if(dropDirty){dropDirty=false;Send("D",new GroundItems{items=state.drops,rewards=state.prizes});}
            if(lootDirty){lootDirty=false;Send("L",loot.NetworkSnapshot());}
            FlushChest();
        }
        internal static bool Request(CoastRequest request)
        {
            var c=Current;
            if(!c || !Visiting || !c.ready || !c.live || c.pending!=0)return false;
            c.FlushBag();
            c.SendPose();
            request.seq=++c.seq;
            if(!c.room.Send("U"+JsonUtility.ToJson(request)))return false;
            c.pending=request.seq;c.pendingSince=Time.unscaledTime;
            return true;
        }
        void Resolve(CoastRequest req)
        {
            if(!live || !room.Host || !peer || req.seq<=received)return;
            received=req.seq;
            var reply=new LinkReceipt{seq=req.seq,message="Действие больше недоступно"};
            if(!peer.Dead && !string.IsNullOrEmpty(req.op)){
                switch(req.op){
                    case "chop":
                        if(Time.time<lastHarvest){reply.message="Дождись завершения удара";break;}
                        if(resources.HarvestRemote(req.index,peer.Pose.point,visitor,reply)){
                            lastHarvest=Time.time+Mathf.Max(.18f,(visitor.Equipped?.Definition.FireInterval??.5f)*.7f);
                            reply.ok=true;
                        }
                        break;
                    case "drop":case "take":reply.ok=GroundAction(req,reply);break;
                    case "open":case "move":reply.ok=ChestAction(req,reply);break;
                    case "door":case "place":case "upgrade":case "raid":case "smelt":case "collect":
                        reply.ok=builds.NetworkAction(req,peer.transform.position,visitor,reply);break;
                    default:reply.ok=OtherCommand(req,reply);break;
                }
            }
            if(reply.ok){
                reply.items=visitor.PackVisit();
                if(reply.message=="Действие больше недоступно")reply.message=null;
                profileDirty=true;
            }
            FlushWorld();
            Send("R",reply);
        }
        void Receipt(LinkReceipt r)
        {
            if(!Visiting || pending!=r.seq)return;
            pending=0;
            if(r.ok){
                applying=true;
                try{
                    if(r.items!=null && !bag.Visit(r.items))throw new InvalidOperationException("Invalid visitor receipt");
                    if(!string.IsNullOrEmpty(r.chest?.id))OpenGuestChest(r.chest);
                    if(r.horse>=0 && wildlife.ById(r.horse) is WildAnimal mount){
                        mount.MirrorRider();combat.rider.Enter(mount);
                    }
                    if(r.truck>=0)roads.EnterVisitor(r.truck);
                }finally{applying=false;}
                if(r.progress>=0)WinterBook.Progress(r.progress);
            }
            if(!string.IsNullOrEmpty(r.message))GameplayHud.ShowToast(r.message);
        }
        void Update()
        {
            if(room==null || quitting || !bag)return;
            float t=Time.unscaledTime;
            if(room.Host && (seenGeneration!=room.Generation || !room.Connected && live)){
                if(live)Disconnected();
                seenGeneration=room.SelectPeer();
            }
            if(Visiting && (!room.Connected || ((!ready || pending!=0) && t-pendingSince>35))){
                LanRoom.Notice="Соединение прервано. Подключись к комнате снова.";
                var session=FindAnyObjectByType<GameSession>();
                if(session)session.ReturnToMenu();
                return;
            }
            try{
                if(!room.Host || (seenGeneration!=0 && room.Connected))
                    for(int n=0;n<96 && room.ReadNext(out var msg);n++)Handle(msg);
            }catch(Exception e){
                Debug.LogWarning("Coast link: "+e.GetType().Name+" "+e.Message+" "+e.StackTrace);
                room.DropPeer();return;
            }
            if(t>=nextStatus){
                nextStatus=t+.6f;
                string detail=live?"2 / 2":string.IsNullOrEmpty(room.Address)?"1 / 2":room.Address;
                status.text=room.Name+"   ·   "+detail;
            }
            if(!live || !ready)return;
            if(t>=nextPose){nextPose=t+.075f;SendPose();}
            if(Visiting)FlushBag();
            else{
                FlushWorld();
                if(t>=nextProfile){nextProfile=t+5;if(profileDirty)SaveVisitor();}
            }
            TickActors(t);
        }
        void Handle(string msg)
        {
            if(string.IsNullOrEmpty(msg))return;
            char tag=msg[0];string payload=msg.Substring(1);
            if(tag=='?' && room.Host){BeginVisit(JsonUtility.FromJson<JoinIdentity>(payload));return;}
            if(tag=='W' && Visiting){Welcome(JsonUtility.FromJson<WorldWelcome>(payload));return;}
            if(!live)return;
            if(tag=='J'){ReadPose(JsonUtility.FromJson<PeerPose>(payload));return;}
            if(tag=='F'){PlayEffect(JsonUtility.FromJson<PeerAction>(payload));return;}
            if(room.Host){
                switch(tag){
                    case 'I':
                        if(!visitor.Visit(JsonUtility.FromJson<InventorySave>(payload)))throw new InvalidOperationException("Visitor bag");
                        profileDirty=true;break;
                    case 'U': Resolve(JsonUtility.FromJson<CoastRequest>(payload));break;
                    case 'X': hostChest=null;break;
                    case 'A': Strike(JsonUtility.FromJson<ActorStrike>(payload));break;
                    default:ReadActorCommand(tag,payload);break;
                }
            }else{
                switch(tag){
                    case '!':ready=true;MobilePlayerController.UIBlocked=false;if(waiting)waiting.SetActive(false);SendPose();break;
                    case 'R':Receipt(JsonUtility.FromJson<LinkReceipt>(payload));break;
                    case 'T':resources.ApplySnapshot(JsonUtility.FromJson<CoastResources.Changes>(payload));break;
                    case 't':resources.ApplyNode(JsonUtility.FromJson<CoastResources.Depletion>(payload));break;
                    case 'B':
                        builds.ApplyBuildings(JsonUtility.FromJson<BuildingSave>(payload));
                        if(!ready)bag.GetComponent<RoadEconomy>()?.PreserveBases();
                        break;
                    case 'D':ApplyGround(JsonUtility.FromJson<GroundItems>(payload));break;
                    case 'L':loot.ApplySnapshot(JsonUtility.FromJson<CoastLootSystem.Save>(payload));break;
                    case 'C':RefreshGuestChest(JsonUtility.FromJson<LinkChest>(payload));break;
                    case 'H':var hit=JsonUtility.FromJson<ToVisitor>(payload);vitals.Damage(hit.damage,hit.slot,hit.source);break;
                    default:ReadActors(tag,payload);break;
                }
            }
        }
        void Disconnected()
        {
            if(!live)return;
            // Only personal updates from the departing guest may still be applied.
            try{
                while(room.ReadNext(out var msg))
                    if(!string.IsNullOrEmpty(msg) && (msg[0]=='I' || msg[0]=='J'))Handle(msg);
            }catch(Exception e){Debug.LogWarning("Coast link / last profile: "+e.Message);}
            SaveVisitor();
            ResetActors();
            hostChest=null;live=false;profile=null;profileFile=null;
            if(peer){peer.gameObject.SetActive(false);Destroy(peer.gameObject);}
            peer=null;latest=null;partnerLook=null;
            if(!quitting && !pausedInBackground)room.ListenForDiscovery(true);
            GameplayHud.ShowToast("Напарник вышел из комнаты");
        }
        bool pausedInBackground;
        void OnApplicationPause(bool paused)
        {
            pausedInBackground=paused;
            if(room==null)return;
            if(room.Host)room.ListenForDiscovery(!paused && !live);
            if(!paused || !live)return;
            if(room.Host)SaveVisitor();
            else { FlushBag();SendPose(); }
        }
        void OnApplicationQuit(){quitting=true;}
        void OnDisable()
        {
            if(Current!=this)return;
            if(bag)bag.Changed-=LocalChanged;
            if(room!=null){
                if(room.Host)SaveVisitor();else if(bag)FlushBag();
            }
            Current=null;CoastRules.GuestOffset=0;
        }
    }
}
