#if COAST_LAN_QA
using System;
using System.Linq;
using System.IO;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using ProjectTest.Menu;
using ProjectTest.Mobile;
using Object=UnityEngine.Object;

namespace ProjectTest.Gameplay
{
    // Included only by the two-process Windows playtest target. Commands use
    // the real room UI, sockets, Coast scene, inventory, physics and saved world.
    public sealed class PairCheck:MonoBehaviour
    {
        static string Arg(string key){
            var args=Environment.GetCommandLineArgs();
            for(int i=1;i<args.Length-1;i++)if(args[i]==key)return args[i+1];
            return "";
        }
        public static string RunId {get; private set;}
        static bool host,locked;
        static string report;
        int failed;
        float started;
        static T Get<T>()where T:Object=>Object.FindAnyObjectByType<T>();
        static void Log(string text){
            File.AppendAllText(report,DateTime.Now.ToString("HH:mm:ss.fff")+" "+text+Environment.NewLine);
        }
        void Check(bool ok,string text){
            if(!ok)failed++;
            Log((ok?"PASS ":"FAIL ")+text);
        }
        static Button B(string name)=>Object.FindObjectsByType<Button>().FirstOrDefault(b=>b.name==name);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            string role=Arg("-pairRole");
            if(role!="owner" && role!="visitor")return;
            host=role=="owner";locked=Arg("-pairLock")=="yes";
            RunId=Arg("-pairId");
            if(!Guid.TryParseExact(RunId,"N",out _))return;
            RunId+=host?"-owner":"-visitor";
            report=Arg("-pairReport");
            File.WriteAllText(report,"CoastLink  "+role+"  "+RunId+"\n");
            Application.runInBackground=true;
            CoastRules.TestMode=true;WinterBook.Testing=true;GamePreferences.CheckProfile(true);
            try{
                PlayerPrefs.SetInt(GamePreferences.Prefix+"Preset",0);
                if(host){
                    PlayerPrefs.DeleteKey(ConstructionSystem.HotbarKey);
                    PlayerPrefs.DeleteKey(ConstructionSystem.BuildSaveKey);
                    PlayerPrefs.DeleteKey(PlayerInventory.TestKey);
                }
                PlayerPrefs.Save();
                Log("PASS test profile initialized");
            }catch(Exception ex){
                Log("FAIL test profile initialization: "+ex);
                Application.Quit(2);return;
            }
            var go=new GameObject("Coast / pair test");
            DontDestroyOnLoad(go);go.AddComponent<PairCheck>();
        }
        void Update(){
            if(started>0 && Time.realtimeSinceStartup-started>320){
                started=-1;Log("FAIL timeout");Application.Quit(2);
            }
        }
        IEnumerator Start(){
            started=Time.realtimeSinceStartup;
            Application.runInBackground=true;Application.targetFrameRate=27;
            var flow=Play();
            while(true){
                object next=null;
                try{if(!flow.MoveNext())break;next=flow.Current;}
                catch(Exception e){failed++;Log("FAIL "+e);break;}
                yield return next;
            }
            if(LanRoom.Current!=null)Log("bytes sent "+LanRoom.Current.BytesSent+" received "+LanRoom.Current.BytesReceived);
            Log("END failures="+failed);
            yield return new WaitForSecondsRealtime(1.25f);
            Application.Quit(failed==0?0:1);
        }
        static bool IsZombie(CoastTarget target) => (int)target.Role >=(int)CoastRole.Worker && (int)target.Role <=(int)CoastRole.Runner;
        void CheckPartnerLook(LinkSurvivor survivor)
        {
            var items=survivor.GetComponentsInChildren<Transform>(true);
            bool Has(string name)=>items.Any(t=>t.name==name && t.gameObject.activeInHierarchy);
            Check(Has("Glasses")==host && Has("Backpack")!=host,"glasses and backpack match other player");
            Check(Has(WinterBook.products[9])==host && Has(WinterBook.products[0])!=host,"other player's seasonal headwear");
            Check(GamePreferences.Equipped("Glasses")!=host && GamePreferences.Equipped("Backpack")==host,"local preferences intact");
        }
        IEnumerator Play()
        {
            while(!Get<MainMenuController>())yield return null;
            yield return null;
            // The two Windows processes use the test preference prefix and separate in-memory looks.
            GamePreferences.Equip("Glasses",!host);
            GamePreferences.Equip("Backpack",host);
            WinterBook.Current.cap=host?0:9;
            WinterBook.Current.back=-1;
            WinterBook.Current.suit=host?15:16;
            var menu=Get<MainMenuController>();
            menu.ShowServers();
            Check(B("Online mode")&&B("Enter server")&&B("Local mode"),"mode selection");
            B("Local mode").onClick.Invoke();
            yield return null;
            string password=locked?"снег-17":"";
            var secret=GameObject.Find("Room password").GetComponent<InputField>();
            secret.text=password;
            if(host){
                GameObject.Find("Room name").GetComponent<InputField>().text="Река";
                if(locked)File.WriteAllText(Path.Combine(CoastRules.SaveFolder,"CoastLoot.json"),
                    Resources.Load<TextAsset>("CoastLoot/CoastLoot").text+" ");
                B("Create room").onClick.Invoke();
                Check(LanRoom.Active && LanRoom.Current.Host,"hosting "+(locked?"locked":"open"));
            }else{
                float until=Time.realtimeSinceStartup+28;
                Button row=null;
                do{
                    row=Object.FindObjectsByType<Button>().FirstOrDefault(b=>b.name.StartsWith("Room ") &&
                        b.GetComponentInChildren<Text>() && b.GetComponentInChildren<Text>().text.Contains("Река"));
                    if(row || Time.realtimeSinceStartup>until)break;
                    yield return null;
                }while(true);
                Check(row && row.interactable && row.GetComponentInChildren<Text>().text.Contains(locked?"Пароль":"Открыта"),"UDP visible in lobby");
                if(!row)yield break;
                if(locked){
                    secret.text="wrong";row.onClick.Invoke();
                    float timeout=Time.realtimeSinceStartup+9;
                    while(Time.realtimeSinceStartup<timeout && !Object.FindObjectsByType<Text>().Any(t=>t.text=="Неверный пароль"))yield return null;
                    Check(!LanRoom.Active && Object.FindObjectsByType<Text>().Any(t=>t.text=="Неверный пароль"),"incorrect password stays in lobby");
                }
                secret.text=password;row.onClick.Invoke();
            }
            while(!Get<SharedCoast>())yield return null;
            var link=Get<SharedCoast>();
            var bag=Get<PlayerInventory>();
            var build=Get<ConstructionSystem>();
            var res=Get<CoastResources>();
            var world=Get<CoastWorld>();
            var motor=bag.GetComponent<MobilePlayerController>();
            var guard=Get<CoastVitals>();
            Check(GameSession.OwnsCoast==host && LanRoom.IsGuest!=host,"isolated player rights");
            if(host){
                world.Teleport(CoastWorld.Spawn);
                var p=bag.transform.position;
                var frame=build.ReviewPiece("door_wall",p+new Vector3(0,0,2.1f));
                var door=build.ReviewPiece("door",frame.transform.position,0,frame);
                var ownerGate=build.ReviewPiece("gate",p-Vector3.right*2.1f,90);
                bool echoed=false;
                var box=build.ReviewPiece("craft_crate",p+new Vector3(0,0,-1.7f));
                InventorySlots.TryAdd(box.State.contents,12,"bandage",3);
                build.SaveWorld();
                WorldPickup.Spawn("wood",160,p+Vector3.up*.33f);
                Log("ready for visitor");
                while(!link.PeerPresent)yield return null;
                var avatar=Get<LinkSurvivor>();
                CheckPartnerLook(avatar);
                Check(avatar && avatar.GetComponentInChildren<Animator>() && avatar.GetComponent<PlayerEquipmentView>(),"animated guest rig");
                bool zombieHit=false;
                bool crouch=false,open=false,transferred=false,wood=false,ore=false,shot=false,wall=false,drop=false,lever=false;
                float until=Time.realtimeSinceStartup+155;
                while(Time.realtimeSinceStartup<until && link.PeerPresent){
                    crouch|=avatar && avatar.Pose!=null && avatar.Pose.Has(1);
                    open|=door.Door.Open && !door.Door.Moving;
                    if(door.State.open!=echoed){
                        echoed=door.State.open;
                        var cam=Camera.main.transform;
                        cam.position=bag.transform.position+Vector3.up*1.27f;
                        cam.LookAt(ownerGate.transform.position+Vector3.up*1.12f);
                        Physics.SyncTransforms();
                        Check(build.TryInteract() && ownerGate.State.open==echoed,"host changed gate "+echoed);
                        if(build.MenuOpen)build.CloseMenu();
                    }
                    transferred|=box.State.contents.Any(x=>x.itemId=="bandage"&&x.quantity==1);
                    wall|=build.Structures.Any(x=>x.id=="foundation");
                    drop|=Object.FindObjectsByType<WorldPickup>().Any(x=>x.ItemId=="bandage");
                    if(!wood||!ore)foreach(var x in res.NetworkSnapshot().records){
                        if(x.hp<res.Get(x.id).maxHp){if(res.Get(x.id).item=="wood")wood=true;else ore=true;}
                    }
                    if(!zombieHit && avatar && Vector3.Distance(avatar.transform.position,p)<170)
                        zombieHit=Object.FindObjectsByType<CoastTarget>().Any(t=>IsZombie(t) && (t.Damaged || t.Broken));
                    shot|=Get<CoastFront>().Sentry(0).HP<1000;
                    lever|=guard.State.port.unlocked;
                    if(lever)break;
                    yield return null;
                }
                Check(open && !door.Door.Open,"owner saw guest open and close");
                Check(crouch,"guest crouch flag");
                Check(transferred,"guest took two of three bandages");
                Check(wall,"paid visitor foundation");
                Check(drop,"visitor dropped item");
                Check(wood && ore,"owner sees tree and ore damage");
                Check(zombieHit,"guest fire hit an active Mirskoy walker on owner");
                Check(shot,"guest fire reduced turret HP");
                Check(lever,"guest K17 lever");
                Get<CoastSession>().Save();
                Check(File.Exists(Path.Combine(CoastRules.SaveFolder,"resources.json")),"owner wrote resource state");
                float exit=Time.realtimeSinceStartup+25;
                while(link.PeerPresent && Time.realtimeSinceStartup<exit)yield return null;
                Check(!link.PeerPresent,"owner removed old avatar");
                if(locked && lever){
                    Log("waiting for second visit");
                    float retry=Time.realtimeSinceStartup+115;
                    while(!link.PeerPresent && Time.realtimeSinceStartup<retry)yield return null;
                    Check(link.PeerPresent && LanRoom.Current.Generation==2,"owner accepted returning visitor");
                    Check(Object.FindObjectsByType<LinkSurvivor>().Length==1,"single partner after return");
                    while(link.PeerPresent && Time.realtimeSinceStartup<retry)yield return null;
                }
                yield break;
            }
            while(!link || !link.Ready || !link.PeerPresent || build.Structures.Count<3)yield return null;
            Check(Get<LinkSurvivor>() && Get<LinkSurvivor>().GetComponentInChildren<Animator>(),"animated owner rig");
            Check(!GameObject.Find("Admin") && !File.Exists(Path.Combine(CoastRules.SaveFolder,"player.json")),"no guest owner tools or solo world load");
            CheckPartnerLook(Get<LinkSurvivor>());
            var packed=Get<CoastLootSystem>().RoomLayout;
            Check(locked ? !string.IsNullOrEmpty(packed) && CoastLootSystem.ExpandLayout(packed)==Resources.Load<TextAsset>("CoastLoot/CoastLoot").text+" " : string.IsNullOrEmpty(packed),"room loot layout matches owner");
            Check(!File.Exists(Path.Combine(CoastRules.SaveFolder,"CoastLoot.json")),"room layout stays off guest disk");
            var gate=build.Structures.First(x=>x.id=="door");
            var boxState=build.Structures.First(x=>x.id=="craft_crate");
            var spawn=gate.position-Vector3.forward*2.1f;
            world.Teleport(spawn+new Vector3(.84f,0,.7f));
            yield return new WaitForSecondsRealtime(.42f);
            motor.ToggleCrouch();yield return new WaitForSecondsRealtime(.65f);motor.ToggleCrouch();
            var woodItem=Object.FindObjectsByType<WorldPickup>().First(x=>x.ItemId=="wood");
            var held=bag.Equipped;
            Check(woodItem.Take(bag),"request pickup");
            Check(link.Pending!=0 && !bag.Equip(bag.Entries.First(x=>x.itemId=="pickaxe").uid),"no equip while pickup pending");
            while(link.Pending!=0)yield return null;
            Check(held!=null && ReferenceEquals(held,bag.Equipped),"receipt preserves equipped item reference");
            Check(bag.Count("wood")==160 && !Object.FindObjectsByType<WorldPickup>().Any(x=>x.ItemId=="wood"),"owner grants once and removes pickup");
            var sharedGate=Object.FindObjectsByType<PlacedBuildPiece>().First(x=>x.Id=="gate");
            for(int i=0;i<2;i++){
                var camera=Camera.main.transform;
                camera.position=bag.transform.position+Vector3.up*1.28f;
                camera.LookAt(gate.position+Vector3.up*1.2f);
                bool hit=build.TryInteract();
                while(link.Pending!=0)yield return null;
                yield return new WaitForSecondsRealtime(.95f);
                var door=Object.FindObjectsByType<PlacedBuildPiece>().First(s=>s.Id=="door");
                Check(hit && gate.open==(i==0) && !door.Door.Moving && door.Door.Open==gate.open,"visitor door "+i);
                float gateEnd=Time.realtimeSinceStartup+5;
                while((sharedGate.Door.Moving || sharedGate.State.open!=(i==0)) && Time.realtimeSinceStartup<gateEnd)yield return null;
                Check(sharedGate.State.open==(i==0) && sharedGate.Door.Open==sharedGate.State.open && !sharedGate.Door.Moving,"visitor mirrors owner's gate "+i);
                if(build.MenuOpen)build.CloseMenu();
            }
            world.Teleport(spawn+new Vector3(.82f,0,-.8f));
            yield return new WaitForSecondsRealtime(.26f);
            SharedCoast.Request(new CoastRequest{op="open",id="b"+boxState.uid});
            while(link.Pending!=0)yield return null;
            var hud=Get<GameplayHud>();
            Check(hud.IsOpen && GameObject.Find("Container grid"),"shared crate opens");
            if(hud.IsOpen){
                var selected=GameObject.Find("Container grid").transform.GetChild(0).Find("Select").GetComponent<Button>();
                for(int i=0;i<2;i++){
                    selected.onClick.Invoke();B("Take one").onClick.Invoke();
                    while(link.Pending!=0)yield return null;
                    yield return new WaitForSecondsRealtime(.22f);
                }
                hud.Close();
            }
            Check(bag.Count("bandage")==2 && boxState.contents.First().quantity==1,"authoritative split and transfer");
            if(bag.Count("bandage")>0){
                string uid=bag.Entries.First(x=>x.itemId=="bandage").uid;
                guard.State.health=50;
                Check(bag.Use(uid) && guard.State.health==75,"independent treatment");
                SharedCoast.Request(new CoastRequest{op="drop",uid=uid,point=bag.transform.position+Vector3.right*.5f+Vector3.up*.22f});
                while(link.Pending!=0)yield return null;
                Check(bag.Count("bandage")==0 && Object.FindObjectsByType<WorldPickup>().Any(x=>x.ItemId=="bandage"),"shared ground drop");
            }
            int balance=bag.Count("wood");
            for(int x=1272;x<=1287&&!build.Structures.Any(s=>s.id=="foundation");x+=3)
            for(int z=777;z<=795&&!build.Structures.Any(s=>s.id=="foundation");z+=3){
                if(!CoastRules.Ground(new Vector3(x,26,z),out var pos)||Vector3.Distance(pos,bag.transform.position)>7.8f || Vector3.Distance(pos,bag.transform.position)<3.15f)continue;
                Camera.main.transform.position=pos+new Vector3(0,4,-.17f);Camera.main.transform.LookAt(pos);
                build.SelectOption("foundation");bool placed=build.TryPlace();build.CancelPlacement();
                if(placed)while(link.Pending!=0)yield return null;
            }
            Check(build.Structures.Any(s=>s.id=="foundation")&&bag.Count("wood")<balance,"guest placement and cost");
            foreach(string kind in new[]{"wood","iron_ore"}){
                var n=Enumerable.Range(0,res.Count).Select(res.Get).Where(n=>n.item==kind && n.point.y>1)
                    .OrderBy(n=>(n.point-spawn).sqrMagnitude).First();
                world.Teleport(n.point+Vector3.right*2);
                bag.Equip(bag.Entries.First(x=>x.itemId==(kind=="wood"?"axe":"pickaxe")).uid);
                // Let the previous swing complete, as the real combat input does.
                yield return new WaitForSecondsRealtime(bag.Equipped.Definition.FireInterval+.12f);
                int prior=bag.Count(kind);
                bool hit=res.Hit(n,bag);
                while(link.Pending!=0)yield return null;
                Check(hit && bag.Count(kind)>prior && res.Health(n)==n.maxHp-25,"harvest "+kind+" amount="+(bag.Count(kind)-prior)+" HP="+res.Health(n)+"/"+n.maxHp+" reach="+Vector3.Distance(n.point,bag.transform.position).ToString("F2"));
            }
            world.Teleport(new Vector3(1246,26.5f,775.2f));
            yield return new WaitForSecondsRealtime(1.4f);
            bool opened=Get<CoastLootSystem>().TryInteract();
            while(link.Pending!=0)yield return null;
            Check(opened&&hud.IsOpen,"visitor opens a Mirskoy world container");
            if(hud.IsOpen)hud.Close();
            var tower=Get<CoastFront>().Sentry(0);
            bag.TryAdd("mp7",1);
            var gun=bag.Entries.First(x=>x.itemId=="mp7");gun.loaded=8;bag.Equip(gun.uid);
            yield return new WaitForSecondsRealtime(.8f);
            var combat=Get<PlayerCombat>();
            bool synced=false;
            var walkers=Object.FindObjectsByType<CoastTarget>().Where(t=>IsZombie(t)&&!t.Broken).ToArray();
            Check(walkers.Length>0,"Mirskoy patrol streamed to visitor");
            foreach(var walker in walkers){
                if(!walker || walker.Broken || synced || gun.loaded<3)continue;
                var before=walker.HP;
                for(int i=0;i<12;i++){
                    var pos=walker.transform.position+Quaternion.Euler(0,i*30,0)*Vector3.forward*6;
                    if(!CoastRules.Ground(pos,out var floor) || Mathf.Abs(floor.y-walker.transform.position.y)>.6f)continue;
                    if(Physics.CheckCapsule(floor+Vector3.up*.4f,floor+Vector3.up*1.45f,.34f,~0,QueryTriggerInteraction.Ignore))continue;
                    if(Physics.Linecast(floor+Vector3.up*1.37f,walker.Origin,CoastRules.FloorMask,QueryTriggerInteraction.Ignore))continue;
                    world.Teleport(floor);
                    yield return new WaitForSecondsRealtime(.35f);
                    if(!walker || walker.Broken)break;
                    motor.FaceDirection(walker.transform.position-bag.transform.position);
                    Camera.main.transform.position=bag.transform.position+Vector3.up*1.4f;
                    Camera.main.transform.LookAt(walker.Origin);
                    Physics.SyncTransforms();
                    combat.Attack();
                    yield return new WaitForSecondsRealtime(.53f);
                    synced=walker && walker.HP<before;
                    break;
                }
            }
            Check(synced,"visitor sees owner-confirmed walker damage");
            world.Teleport(BreachCircuit.Reactor);
            yield return new WaitForSecondsRealtime(.85f);
            Camera.main.transform.position=bag.transform.position+Vector3.up*1.5f;
            Camera.main.transform.LookAt(tower.Origin);
            combat.Attack();
            yield return new WaitForSecondsRealtime(.65f);
            Check(gun.loaded<8 && tower.HP<1000,"gun input and target sync");
            world.Teleport(KanePort.PointAt(-1.28f,0,0));
            yield return new WaitForSecondsRealtime(.45f);
            bool pull=KanePort.Pull(bag.transform.position);
            while(link.Pending!=0)yield return null;
            Check(pull && guard.State.port.unlocked,"K17 progression");
            Check(LanRoom.Current.Connected && link.PeerPresent,"two live peers after travel");
            if(!locked)yield break;
            var gunId=gun.uid;
            int bullets=gun.loaded,woodLeft=bag.Count("wood"),ironLeft=bag.Count("iron_ore");
            var session=Get<GameSession>();
            session.ReturnToMenu();
            while(!Get<MainMenuController>() || LanRoom.Active)yield return null;
            yield return new WaitForSecondsRealtime(1.5f);
            Log("second visit by direct IP");
            Get<MainMenuController>().ShowServers();
            B("Local mode").onClick.Invoke();
            yield return null;
            GameObject.Find("Room password").GetComponent<InputField>().text=password;
            GameObject.Find("Host IP").GetComponent<InputField>().text="127.0.0.1";
            B("Direct join").onClick.Invoke();
            while(!Get<SharedCoast>() || !Get<SharedCoast>().Ready || !Get<SharedCoast>().PeerPresent)yield return null;
            CheckPartnerLook(Get<LinkSurvivor>());
            var returned=Get<PlayerInventory>();
            Check(returned.Equipped?.uid==gunId && returned.Equipped.loaded==bullets,"gun and remaining ammo persisted across return");
            Check(returned.Count("wood")==woodLeft && returned.Count("iron_ore")==ironLeft && returned.Count("bandage")==0,"materials retained and no item duplication on return");
            var restored=Get<ConstructionSystem>().Structures;
            Check(restored.Any(s=>s.id=="foundation") && restored.Any(s=>s.id=="craft_crate" && s.contents.Count==1 && s.contents[0].quantity==1),"built foundation and split stack on return");
            Check(restored.Any(s=>s.id=="gate" && !s.open) && Get<CoastVitals>().State.port.unlocked,"gate and port on return");
            Check(Object.FindObjectsByType<LinkSurvivor>().Length==1,"one owner avatar on return");
        }
    }
}
#endif
