using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ProjectTest.Menu;
using ProjectTest.Mobile;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Object=UnityEngine.Object;

namespace ProjectTest.Gameplay.Editor
{
    // One opt-in test run, including a scene reload. Uses an isolated profile, clock and start scene.
    [InitializeOnLoad]
    public static partial class CoastPlayChecks
    {
        const string Flag="CoastChecks.InProgress", Previous="CoastChecks.StartScene", Report="Tools/Coast/Unity-checks.txt";
        static IEnumerator routine;
        static double started;
        static int failed,errors;
        static long now;
        static float originalStep;
        static CoastPlayChecks()
        {
            EditorApplication.playModeStateChanged+=Mode;
            // Handle an explicit file request even if the Editor window isn't repainting.
            if(File.Exists(RequestPath))EditorApplication.update+=Requested;
        }
        const string RequestPath="Tools/Coast/run.request";
        static void Requested()
        {
            if(EditorApplication.isCompiling || EditorApplication.isUpdating)return;
            EditorApplication.update-=Requested;
            if(EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(RequestPath))return;
            string request=File.ReadAllText(RequestPath).Trim();
            if(request!="Test Coast" && request!="Test Motion" && request!="View Before" && request!="View After")return;
            SessionState.SetString("Coast.VisualRun",request.StartsWith("View ")?request.Substring(5):"");
            SessionState.SetBool("Coast.MotionOnly",request=="Test Motion");
            File.Delete(RequestPath);
            Run();
        }
        [MenuItem("Tools/Project Test/Coast/Run isolated Play checks")]
        public static void Run()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)return;
            File.WriteAllText(Report,"Coast | Unity "+Application.unityVersion+" | "+DateTime.Now.ToString("s")+Environment.NewLine);
            try
            {
                for(int i=0;i<SceneManager.sceneCount;i++)if(SceneManager.GetSceneAt(i).isDirty)throw new InvalidOperationException("Unsaved scene. Save before QA.");
                SetView(false);
                CoastSetup.Prepare();
                Note("PASS  Asset sync, zone tables, prefabs, structure graph, UTC 40m / 30m / 24h rules");
                var original=EditorSceneManager.playModeStartScene;
                SessionState.SetString(Previous,original ? AssetDatabase.GetAssetPath(original) : "");
                EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/MainMenu.unity");
                SessionState.SetBool(Flag,true);
                EditorApplication.EnterPlaymode();
            }
            catch(Exception e){Note("SETUP FAILED  "+e); SetView(true);Debug.LogException(e);}
        }
        static void Mode(PlayModeStateChange mode)
        {
            if(!SessionState.GetBool(Flag,false))return;
            if(mode==PlayModeStateChange.EnteredPlayMode)
            {
                Application.runInBackground=true;
                CoastRules.TestMode=true;ProjectTest.Menu.WinterBook.Testing=true;
                PlayerPrefs.DeleteKey("ProjectTest.Review.Season1");
                for(int i=0;i<7;i++)PlayerPrefs.DeleteKey("ProjectTest.Review.Waypoint.others"+i);
                PlayerPrefs.DeleteKey("ProjectTest.Review.Waypoint");
                PlayerPrefs.DeleteKey(PlayerInventory.TestKey);
                PlayerPrefs.DeleteKey(ConstructionSystem.HotbarKey);
                PlayerPrefs.DeleteKey(ConstructionSystem.BuildSaveKey);
                foreach(var name in new[]{"resources.json","player.json","loot-state.json","wildlife.json"})
                    foreach(var ext in new[]{"",".bak",".new",".tmp"})
                    {
                        string path=Path.Combine(CoastRules.SaveFolder,name+ext);
                        if(File.Exists(path))File.Delete(path);
                    }
                now=1750000000;
                originalStep=Time.captureDeltaTime;
                CoastRules.Clock=()=>now;
                started=EditorApplication.timeSinceStartup;
                failed=errors=0;
                Application.logMessageReceived+=Log;
                routine=Test();
                EditorApplication.update+=Tick;
                Note("Play entered");
            }
            if(mode==PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.update-=Tick;
                Application.logMessageReceived-=Log;
                CoastRules.Clock=null;CoastRules.TestMode=false;ProjectTest.Menu.WinterBook.Testing=false;
                string path=SessionState.GetString(Previous,"");
                EditorSceneManager.playModeStartScene=path.Length>0?AssetDatabase.LoadAssetAtPath<SceneAsset>(path):null;
                SessionState.SetBool(Flag,false);
                SessionState.SetBool("Coast.MotionOnly",false);
                SetView(true);
                Note("Play exited");
            }
        }
        static void Log(string text,string trace,LogType type)
        {
            if(type!=LogType.Error && type!=LogType.Assert && type!=LogType.Exception)return;
            if(++errors<33)Note("ERROR "+text+" "+trace.Substring(0,Math.Min(620,trace.Length)));
        }
        static void Tick()
        {
            if(!EditorApplication.isPlaying || routine==null)return;
            try
            {
                if(EditorApplication.timeSinceStartup-started>1200)throw new TimeoutException();
                if(routine.MoveNext())return;
            }
            catch(Exception ex){failed++;Note("EXCEPTION "+ex);}
            EditorApplication.update-=Tick;routine=null;
            Time.captureDeltaTime=originalStep;
            Note("END failures="+failed+" errors="+errors);
            EditorApplication.ExitPlaymode();
        }
        static void Note(string line)=>File.AppendAllText(Report,line+Environment.NewLine);
        static void Check(bool success,string label)
        {
            if(!success)failed++;
            Note((success?"PASS  ":"FAIL  ")+label);
        }
        static T Get<T>() where T:Object=>Object.FindAnyObjectByType<T>();
        static void Aim(Vector3 at)
        {
            var c=Camera.main.transform;
            c.position=at+new Vector3(0,4,-.17f);
            c.LookAt(at);
            Physics.SyncTransforms();
        }
        static void Button(string name)
        {
            var button=Object.FindObjectsByType<Button>().FirstOrDefault(b=>b.name==name && b.interactable);
            if(!button)throw new InvalidOperationException("No enabled button "+name);
            button.onClick.Invoke();
        }
        static bool TouchIcon(string name,string glyph)
        {
            var button=Object.FindObjectsByType<Button>().FirstOrDefault(b=>b.name==name && b.interactable);
            if(!button || button.GetComponentsInChildren<Text>().Any(t=>!string.IsNullOrEmpty(t.text)))
            { Note("Icon missing or captioned: "+name);return false; }
            var face=button.transform.Find("Glyph")?.GetComponent<Image>();
            if(!face || face.raycastTarget || !face.sprite || face.sprite.name!=glyph)
            { Note("Icon "+name+" expected "+glyph+" got "+face?.sprite?.name);return false; }
            var rect=(RectTransform)button.transform;
            var point=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center));
            var hits=new List<RaycastResult>();
            var es=EventSystem.current;
            es.RaycastAll(new PointerEventData(es){position=point},hits);
            bool hit=Screen.safeArea.Contains(point) && hits.Count>0 && hits[0].gameObject==button.gameObject;
            if(!hit) Note("Missed "+name+" at "+point+" hit "+string.Join(", ",hits.Select(h=>h.gameObject.name)));
            return hit;
        }
        static void CheckFit(MobilePlayerController motor,string path)
        {
            var parts=motor.VisualRoot.GetComponentsInChildren<Transform>(true);
            var pack=parts.FirstOrDefault(p=>p.name=="Backpack body");
            var pocket=parts.FirstOrDefault(p=>p.name=="Front pocket");
            if(!pack || !pocket){Check(false,path+" pack missing");return;}
            var local=motor.VisualRoot.InverseTransformPoint(pack.position);
            var back=motor.VisualRoot.InverseTransformDirection(pocket.position-pack.position);
            Check(Mathf.Abs(local.x)<.125f && local.z<-.06f && back.z<-.045f,path+" backpack behind spine "+local);
        }
        static void Photo(string name,Vector3 position,Vector3 target,float field=46f)
        {
            var cam=new GameObject("Coast review").AddComponent<Camera>();
            cam.CopyFrom(Camera.main);cam.enabled=false;
            cam.fieldOfView=field;cam.transform.position=position;cam.transform.LookAt(target);
            var old=RenderTexture.active;
            var buffer=RenderTexture.GetTemporary(1024,640,24);
            var image=new Texture2D(1024,640,TextureFormat.RGB24,false);
            try
            {
                cam.targetTexture=buffer;cam.Render();RenderTexture.active=buffer;
                image.ReadPixels(new Rect(0,0,1024,640),0,0);image.Apply();
                if(name=="aim-m700" || name=="aim-m4a1"){
                    Color dot=image.GetPixel(image.width/2,image.height/2);
                    Check(dot.r>.78f && dot.r>dot.g*2.4f && dot.r>dot.b*2.4f,name+" red reticle at render centre");
                }
                File.WriteAllBytes("Tools/Coast/Quarry/"+name+".jpg",image.EncodeToJPG(94));
            }
            finally
            {
                cam.targetTexture=null;RenderTexture.active=old;RenderTexture.ReleaseTemporary(buffer);
                Object.Destroy(cam.gameObject);Object.Destroy(image);
            }
        }
        static IEnumerator Test()
        {
            for(int j=0;j<4;j++)yield return null;
            Check(SceneManager.GetActiveScene().name=="MainMenu" && Get<MainMenuController>(),"main menu loaded");
            if(CaptureRun!=""){
                var menu=DisplayFrame("menu");while(menu.MoveNext())yield return null;
            }else{
                var winter=ReviewWinter();while(winter.MoveNext())yield return null;
            }
            GameSession.EnterGame("Coast");
            while(!Get<CoastSession>() || !Get<CoastVitals>()){
                if(errors>0)throw new InvalidOperationException("Failed while initializing Coast. See the preceding Unity error.");
                yield return null;
            }
            for(int j=0;j<10;j++)yield return null;
            var bag=Get<PlayerInventory>();var build=Get<ConstructionSystem>();var world=Get<CoastWorld>();var res=Get<CoastResources>();
            if(CaptureRun!=""){
                var walk=VisualWalk(bag,world);while(walk.MoveNext())yield return null;
                yield break;
            }
            if(SessionState.GetBool("Coast.MotionOnly",false)){
                var motionOrigin=bag.transform.position;
                var boss=ReviewBoss(bag);while(boss.MoveNext())yield return null;
                world.Teleport(motionOrigin);
                int ready=Time.frameCount+6;while(Time.frameCount<ready)yield return null;
                var tools=ReviewTools(bag);while(tools.MoveNext())yield return null;
                yield break;
            }
            var core=ReviewCore(bag,build);while(core.MoveNext())yield return null;
            var skin=bag.GetComponentInChildren<PlayerOutfit>();
            var season=WinterBook.Current;
            season.snow=220;
            foreach(int id in new[]{0,2,15}){season.Buy(id);season.Wear(id);}
            skin.Refresh();
            int dressed=Time.frameCount+5;while(Time.frameCount<dressed)yield return null;
            var gaze=Quaternion.Euler(0,bag.GetComponent<MobilePlayerController>().FacingYaw,0);
            var torso=bag.transform.position+Vector3.up*1.06f;
            Photo("winter-front",torso+gaze*new Vector3(.97f,.22f,2.72f),torso,44);
            Photo("winter-back",torso+gaze*new Vector3(-.77f,.26f,-2.62f),torso,42);
            var stilts=GameObject.Find(WinterBook.products[2]);
            Check(stilts && stilts.transform.parent.name.EndsWith("Spine2") && !stilts.GetComponentInChildren<Collider>(),"folded striders only cosmetic on spine");
            foreach(int id in new[]{0,2,15})season.Wear(id);
            skin.Refresh();
            var frontier=ReviewFrontier(bag);while(frontier.MoveNext())yield return null;
            var furnishings=Get<CoastInteriors>();
            Check(furnishings && furnishings.FurnishedCount>=66 && furnishings.VisibleCount>0,"streamed interiors "+furnishings.FurnishedCount);
            Check(furnishings.OutsideCount>70,"site-specific exterior equipment "+furnishings.OutsideCount);
            Check(!Resources.Load<TextAsset>("CoastLoot/CoastLoot").text.Contains("\"ember\""),"no ember entries in generated loot tables");
            Photo("interior",new Vector3(1247.14f,28.06f,781.1f),new Vector3(1247.74f,27.35f,777.5f),75f);
            ReviewYards(furnishings);
            var library=Resources.LoadAll<AudioClip>("Foley");
            Check(library.Length>=58,"complete Foley bank "+library.Length);
            var effects=new[]{"SMG","SMGAlt","Rifle","RifleAlt","Buck","BuckAlt","Timber","Ore"}
                .Concat(new[]{"Soil","Road","Boards","Slab","Plate","Door"}.SelectMany(k=>Enumerable.Range(0,4).Select(n=>k+n))).ToArray();
            foreach(var name in effects){
                var clip=Resources.Load<AudioClip>("Foley/"+name);
                var pcm=new float[clip?clip.samples*clip.channels:0];
                Check(clip && clip.LoadAudioData() && clip.GetData(pcm,0) && pcm.Any(v=>Mathf.Abs(v)>.04f),"decoded PCM "+name);
            }
            Check(Get<PlayerFoley>() && library.Length>=41 && library.All(s=>s.samples>0 && s.loadState!=AudioDataLoadState.Failed),"all "+library.Length+" Foley assets imported");
            Check(bag.ProfileKey==PlayerInventory.TestKey && build.Slots.Count==6,"isolated 24 + 6");
            Check(world.ActiveCells>0 && res.Visible>0 && res.Count>26089 && !Terrain.activeTerrain,"FBX stream: "+world.ActiveCells+" cells, "+res.Visible+" of "+res.Count+" instances; player "+bag.transform.position);
            Check(bag.GetComponent<MobilePlayerController>().enabled && CoastRules.Ground(bag.transform.position,out var ground) && ground.y>.2f && Mathf.Abs(bag.transform.position.y-ground.y)<.5f,"Coast spawn grounded before movement");
            world.Teleport(new Vector3(1280,-100,786));
            Check(bag.transform.position.y>1 && build.enabled && build.Catalog,"recovery from invalid save and construction active");
            Check(Get<IslandMapOverlay>().Data.Markers.Length==12,"Coast map and markers");
            Check(Resources.Load<Texture2D>("Coast/GearAtlas") && Get<LODGroup>()!=null,"shared gear atlas and conifer LOD active");
            CoastInventoryQA.Verify(bag);Check(true,"stack, overflow, split, merge, swaps, container filters, ammunition, serialization");
            Check(GameObject.Find("Mobile Controls") && Get<MobileJoystick>() && Get<MobileLookArea>(),"existing joystick and look area");
            Canvas.ForceUpdateCanvases();
            Check(TouchIcon("Inventory","Backpack") && TouchIcon("Menu","Menu") && TouchIcon("Admin","Admin") &&
                TouchIcon("Build toggle","Hammer") && TouchIcon("Jump","Jump") && TouchIcon("Reload","Reload") &&
                TouchIcon("Fire","Axe") && TouchIcon("Crouch","Crouch"),"touch icons, safe area and unobstructed raycasts");
            Button("Slot 2");
            bool pick=TouchIcon("Fire","Pickaxe");
            Button("Slot 1");
            Check(pick && TouchIcon("Fire","Axe"),"hotbar changes attack icon");
            Button("Inventory");
            bool openedBag=Get<GameplayHud>().IsOpen;
            Button("Craft");Button("Recipe page 3");
            Check(GameObject.Find("Recipe saddle") && GameObject.Find("Recipe bandage") && GameObject.Find("Recipe medkit") && GameObject.Find("Craft panel"),"craft tab and saddle recipe");
            Button("Backpack");
            Get<GameplayHud>().Close();
            Button("Admin");
            bool openedAdmin=Get<GameplayHud>().IsOpen;
            Get<GameplayHud>().Close();
            Check(openedBag && openedAdmin && !MobilePlayerController.UIBlocked,"inventory and admin icon actions");
            var map=Get<IslandMapOverlay>();
            var expand=GameObject.Find("Expand map").GetComponentInParent<Button>();
            expand.onClick.Invoke();
            bool expanded=map.Expanded;
            Canvas.ForceUpdateCanvases();
            var press=map.GetComponentInChildren<MapPress>();
            var viewport=(RectTransform)press.transform;
            Vector2 pinPoint = new Vector2(.36f,.63f);
            var input=new PointerEventData(EventSystem.current){
                position=RectTransformUtility.WorldToScreenPoint(null,viewport.TransformPoint(Rect.NormalizedToPoint(viewport.rect,pinPoint)))
            };
            Check(map.Data.MapTexture.name=="CoastChart","Coast survey chart loaded");
            Vector2 Site(string name)=>map.Data.WorldToUV(map.Data.Markers.First(m=>m.Title==name).Position);
            Check(Site("Frozen Mines").y>.78f && Site("Mirskoy Settlement").y<.3f && Site("Airfield").x>.65f &&
                Site("Nelson's Factory").x<.25f,"source geography: mines north, settlement SW, airfield east, factory west");
            Check(map.Data.Bearing(180)==0 && map.Data.Bearing(270)==90 && map.Data.Bearing(0)==180 &&
                map.Data.Bearing(90)==270,"compass and player arrow follow source north");
            press.OnPointerDown(input);
            press.OnPointerUp(input);
            Check(map.Expanded && !map.HasWaypoint,"short map tap keeps the map open");
            press.OnPointerDown(input);
            float holdEnd=Time.unscaledTime+.55f;
            while(Time.unscaledTime<holdEnd)yield return null;
            yield return null;
            press.OnPointerUp(input);
            Check(map.HasWaypoint && Vector2.Distance(map.WaypointDelta,Vector2.Scale(pinPoint-map.PlayerUV,map.Data.Size))<1f,"hold creates waypoint in world coordinates");
            ScreenCapture.CaptureScreenshot(Path.GetFullPath("Tools/Coast/Quarry/chart.png"));
            int keepMap=Time.frameCount+3;while(Time.frameCount<keepMap)yield return null;
            map.Close();
            Check(expanded && !map.Expanded && !MobilePlayerController.UIBlocked,"expand minimap and return to controls");
            // ConstructionSystem re-enables its touch controls on the following Update.
            int resumeFrame=Time.frameCount+2;
            while(Time.frameCount<resumeFrame)yield return null;
            ScreenCapture.CaptureScreenshot(Path.GetFullPath("Tools/Coast/Quarry/navigation.png"));
            resumeFrame=Time.frameCount+3;while(Time.frameCount<resumeFrame)yield return null;
            Button("Build toggle");
            bool menu=build.MenuOpen;
            build.SelectOption("foundation");
            // EditorApplication.update can tick several times before a single game frame renders.
            int painted=Time.frameCount+2;
            while(Time.frameCount<painted)yield return null;
            Canvas.ForceUpdateCanvases();
            bool placementIcons=TouchIcon("Place","Place") & TouchIcon("Cancel","Cancel") & TouchIcon("Rotate","Rotate");
            Button("Rotate");
            Button("Cancel");
            Check(menu && placementIcons && !build.IsPlacing,"build, placement, rotation and cancel icons");
            bag.TryAdd("mp7",1);
            var gun=bag.Entries.First(x=>x.itemId=="mp7");
            gun.loaded=2;
            bag.Equip(gun.uid);
            var gameplayCam=Camera.main;
            float baseFov=gameplayCam.fieldOfView,baseNear=gameplayCam.nearClipPlane;
            foreach(string model in new[]{"mp7","m700","m4a1"}){
                if(model!="mp7")bag.TryAdd(model,1);
                var weapon=bag.Entries.First(x=>x.itemId==model);
                bag.Equip(weapon.uid);
                Button("Aim");
                float sightUntil=Time.unscaledTime+.28f;
                while(Time.unscaledTime<sightUntil)yield return null;
                var sightEye=gameplayCam.transform;
                Photo("aim-"+model,sightEye.position,sightEye.position+sightEye.forward,gameplayCam.fieldOfView);
                Check(Get<PlayerCombat>().Aiming && gameplayCam.fieldOfView<baseFov,model+" sight alignment and zoom");
                VerifySight(bag,model+" ADS");
                Button("Aim");
                Check(!Get<PlayerCombat>().Aiming && Mathf.Approximately(baseFov,gameplayCam.fieldOfView) &&
                    Mathf.Approximately(baseNear,gameplayCam.nearClipPlane),model+" return to orbit lens");
                if(model!="mp7")bag.RemoveEntry(weapon.uid);
                yield return null;
            }
            bag.Equip(gun.uid);
            yield return null;
            VerifySight(bag,"hip fire standing");
            Button("Crouch");
            int crouchAim=Time.frameCount+5;while(Time.frameCount<crouchAim)yield return null;
            VerifySight(bag,"hip fire crouched");
            Button("Crouch");
            yield return null;
            // Keep the timing assertion separate from potentially slow GPU readback.
            GameplayHud.ShowToast("");
            GameplayHud.ShowToast("Руда");
            GameplayHud.ShowToast("Руда");
            GameplayHud.ShowToast("Уголь");
            var toastPanel=GameObject.Find("Toast pill").GetComponent<CanvasGroup>();
            var message=toastPanel.GetComponentInChildren<Text>();
            Check(message.text=="Руда" && !toastPanel.blocksRaycasts,"notification burst preserves first message and passes touches");
            float messageLimit=Time.unscaledTime+1.8f;
            while(Time.unscaledTime<messageLimit && message.text!="Уголь")yield return null;
            Check(message.text=="Уголь","notification queue advances to distinct message");
            var fire=GameObject.Find("Gameplay controls/Fire");
            // Resolve the actual touch target before the shot changes the HUD
            // and inventory. Dispatch the same position for press and release.
            int readyFrame=Time.frameCount+2;
            while(Time.frameCount<readyFrame)yield return null;
            Canvas.ForceUpdateCanvases();
            Check(TouchIcon("Fire","Fire"),"firearm touch target and reticle");
            var fireRect=(RectTransform)fire.transform;
            var firePoint=RectTransformUtility.WorldToScreenPoint(null,fireRect.TransformPoint(fireRect.rect.center));
            var pointer=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left,position=firePoint,pressPosition=firePoint};
            ExecuteEvents.Execute(fire,pointer,ExecuteEvents.pointerDownHandler);
            bool firing=Get<PlayerCombat>().TriggerHeld && gun.loaded==1;
            ExecuteEvents.Execute(fire,pointer,ExecuteEvents.pointerUpHandler);
            Check(firing && !Get<PlayerCombat>().TriggerHeld,"firearm pointer hold / release and ammunition");
            Button("Slot 1");
            bag.RemoveEntry(gun.uid);
            var layout=JsonUtility.FromJson<CoastLootLayout>(File.ReadAllText("Tools/LootEditor/Tests/CoastLoot.json"));
            layout.Validate();
            var extra=layout.containers.Last();
            var change=layout.tables.First(t=>t.id==extra.table).entries.Last();
            Check(layout.containers.Length==112 && layout.tables.Length==13 && extra.model=="Boss_Crimson" && extra.x==1.2f &&
                extra.z==-1.6f && extra.yaw==30 && change.item=="c4" && change.min==2 && change.max==5 &&
                change.chance==12.5f && change.rarity==ItemRarity.Red,"Chrome export to Unity: position, prefab, table, range, chance, rarity");
            float waitUntil=Time.realtimeSinceStartup+2;
            while(!bag.GetComponent<CharacterController>().isGrounded && Time.realtimeSinceStartup<waitUntil)yield return null;
            var motor=bag.GetComponent<MobilePlayerController>();
            CheckFit(motor,"menu");
            Button("Crouch");bool lowered=motor.IsCrouching;
            var hip=motor.VisualRoot.GetComponentsInChildren<Transform>().First(b=>b.name.EndsWith(":Hips"));
            float crouched=Time.time+.52f;
            while(Time.time<crouched)yield return null;
            float relativeY=hip.position.y-bag.transform.position.y;
            Check(relativeY>.28f && relativeY<1.02f,"crouched hips above ground "+relativeY);
            Photo("crouch",bag.transform.position+Quaternion.Euler(0,motor.FacingYaw,0)*new Vector3(2,.97f,1.9f),bag.transform.position+Vector3.up*.83f);
            painted=Time.frameCount+2;
            while(Time.frameCount<painted)yield return null;
            bool standIcon=TouchIcon("Crouch","Stand");
            Button("Crouch");
            painted=Time.frameCount+2;
            while(Time.frameCount<painted)yield return null;
            Check(standIcon && TouchIcon("Crouch","Crouch"),"stance icon changes in both directions");
            Check(lowered && !motor.IsCrouching,"touch buttons: crouch and stand");
            var baseline=bag.transform.position.y;Button("Jump");
            float max=baseline;int frame=Time.frameCount;
            while(Time.frameCount<frame+12){max=Mathf.Max(max,bag.transform.position.y);yield return null;}
            Check(max>baseline+.1f,"jump displacement "+(max-baseline));
            Note("Editor memory (whole process, not Android) "+UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/1048576+" MiB allocated by Unity");
            while(!bag.GetComponent<CharacterController>().isGrounded && Time.time<10)yield return null;
            ScreenCapture.CaptureScreenshot(Path.GetFullPath("Tools/Coast/Play.png"));
            painted=Time.frameCount+2;while(Time.frameCount<painted)yield return null;
            Check(!GameObject.Find("Gameplay controls/Supplies") && GameObject.Find("Vitals") &&
                Resources.Load<Texture2D>("Coast/QuarryIcons"),"clean HUD, meters and new icon atlas");
            Check(Resources.Load<Shader>("Coast/Sod").isSupported && Resources.Load<Shader>("Coast/Understory").isSupported &&
                Object.FindObjectsByType<MeshFilter>().Any(m=>m.sharedMesh && m.sharedMesh.name.EndsWith(" canopy")),"ground shader, grass and broadleaf meshes");
            var startPos=bag.transform.position;
            var pose=bag.GetComponent<PlayerEquipmentView>();
            Photo("Field",startPos+new Vector3(2.4f,.82f,-1.7f),startPos+new Vector3(2.4f,.28f,.42f));

            // Verify 3D base outfit + all 4 armor tiers (12 pieces), X-symmetry, zone damage mitigation, and render stats.
            Directory.CreateDirectory("Tools/Coast/Quarry");
            Quaternion yawRot=Quaternion.Euler(0,motor.FacingYaw,0);
            Vector3 frontEye=startPos+yawRot*new Vector3(0.85f,1.22f,2.35f);
            Vector3 backEye=startPos+yawRot*new Vector3(-0.75f,1.28f,-2.25f);
            Vector3 bodyFocus=startPos+Vector3.up*0.98f;
            Photo("outfit-3d-front",frontEye,bodyFocus,42f);
            Photo("outfit-3d-back",backEye,bodyFocus,42f);

            var vitals=Get<CoastVitals>();
            string[] tiers={"leather","iron","steel","assault"};
            int[,] expectedPct={{15,20,10},{30,35,25},{45,50,40},{60,65,55}};
            for(int t=0;t<tiers.Length;t++)
            {
                string prefix=tiers[t];
                string hId=prefix+"_helmet", cId=prefix+"_chest", lId=prefix+"_legs";
                Check(bag.TryAdd(hId,1) && bag.TryAdd(cId,1) && bag.TryAdd(lId,1),"grant "+prefix+" set");
                var hEntry=bag.Entries.Last(e=>e.itemId==hId);
                var cEntry=bag.Entries.Last(e=>e.itemId==cId);
                var lEntry=bag.Entries.Last(e=>e.itemId==lId);
                Check(bag.Equip(hEntry.uid) && bag.Equip(cEntry.uid) && bag.Equip(lEntry.uid),"equip "+prefix+" set");
                painted=Time.frameCount+2;while(Time.frameCount<painted)yield return null;

                var leftArmPart=motor.VisualRoot.GetComponentsInChildren<Transform>().FirstOrDefault(x=>x.name==cId+"_LeftArm");
                var rightArmPart=motor.VisualRoot.GetComponentsInChildren<Transform>().FirstOrDefault(x=>x.name==cId+"_RightArm");
                var headPart=motor.VisualRoot.GetComponentsInChildren<Transform>().FirstOrDefault(x=>x.name==hId+"_Head");
                var legPart=motor.VisualRoot.GetComponentsInChildren<Transform>().FirstOrDefault(x=>x.name==lId+"_LeftLeg");
                Check(headPart && leftArmPart && rightArmPart && legPart,prefix+" 3D meshes attached to skeleton");
                if(leftArmPart && rightArmPart)
                {
                    float lx=motor.VisualRoot.InverseTransformPoint(leftArmPart.position).x;
                    float rx=motor.VisualRoot.InverseTransformPoint(rightArmPart.position).x;
                    Check(lx<-0.08f && rx>0.08f,prefix+" arm X-symmetry ("+lx.ToString("0.00")+" / "+rx.ToString("0.00")+")");
                }

                vitals.State.health=100f;
                vitals.Damage(20f,ArmorSlot.Helmet);
                float afterHead=100f-20f*(1f-expectedPct[t,0]/100f);
                Check(Mathf.Abs(vitals.State.health-afterHead)<0.02f,prefix+" helmet zone damage "+vitals.State.health);

                vitals.State.health=100f;
                vitals.Damage(20f,ArmorSlot.Chestplate);
                float afterChest=100f-20f*(1f-expectedPct[t,1]/100f);
                Check(Mathf.Abs(vitals.State.health-afterChest)<0.02f,prefix+" chest zone damage "+vitals.State.health);

                vitals.State.health=100f;
                vitals.Damage(20f,ArmorSlot.LegArmor);
                float afterLegs=100f-20f*(1f-expectedPct[t,2]/100f);
                Check(Mathf.Abs(vitals.State.health-afterLegs)<0.02f,prefix+" leg zone damage "+vitals.State.health);

                vitals.State.health=100f;
                vitals.Damage(10f);
                Check(Mathf.Abs(vitals.State.health-90f)<0.02f,prefix+" hunger/untyped damage unmitigated");

                ReviewSuit(motor,"armor-t"+(t+1)+"-"+prefix,0);
                var fitSequence=ReviewFit(motor,prefix);
                while(fitSequence.MoveNext())yield return null;

                bag.Unequip(ArmorSlot.Helmet);
                bag.Unequip(ArmorSlot.Chestplate);
                bag.Unequip(ArmorSlot.LegArmor);
                bag.RemoveEntry(hEntry.uid);
                bag.RemoveEntry(cEntry.uid);
                bag.RemoveEntry(lEntry.uid);
            }
            vitals.State.health=100f;
            Note($"Render stats (Coast + character): drawCalls={UnityStats.drawCalls}, setPassCalls={UnityStats.setPassCalls}, tris={UnityStats.triangles}, verts={UnityStats.vertices}, shadowCasters={UnityStats.shadowCasters}");
            // Rendering a review photo may take longer than a full swing on a slow GPU.
            var toolReview=ReviewTools(bag);while(toolReview.MoveNext())yield return null;
            var config=Resources.Load<CoastConfig>("Coast/Balance");
            Check(config.stoneSeconds==120 && config.ironSeconds==120 && config.steelSeconds==120 && config.coalSeconds==120 && config.emberSeconds==86400 && config.raidSeconds==1800 && config.graceSeconds==2400,"production timers");
            foreach(string item in new[]{"wood","stone","iron_ore","steel_ore","coal"})
            {
                var node=Enumerable.Range(0,res.Count).Select(res.Get).Where(n=>n.item==item && n.point.y>1)
                    .OrderBy(n=>(n.point-CoastWorld.Spawn).sqrMagnitude).First();
                world.Teleport(node.point+Vector3.right*2);
                var tool=bag.Entries.First(x=>x.itemId==(item=="wood"?"axe":"pickaxe"));
                bag.Equip(tool.uid);int count=bag.Count(item);
                var aim=(node.point-bag.transform.position).normalized;
                bool targeted=res.Aim(aim,tool.itemId)==node;
                if(item=="iron_ore" || item=="wood")
                {
                    var target=node.point+Vector3.up*(item=="wood"?2.2f:.84f);
                    Photo(item,target+(item=="wood"?new Vector3(4,0,-6):new Vector3(-2.8f,2.1f,-4.55f)),target);
                }
                for(int i=0;i<9 && node.view;i++)if(!res.Hit(node,bag))break;
                Check(targeted && !node.view && bag.Count(item)>count,"target and harvest "+item+" #"+node.id+"  aim="+targeted+"  gain="+(bag.Count(item)-count));
                now+=CoastRules.Config.Respawn(item)-1;res.Refresh(false);
                bool hidden=!node.view;
                now++;res.Refresh(false);
                Check(hidden && node.view && res.Health(node)==node.maxHp,"respawn "+item);
            }
            world.Teleport(new Vector3(1246,26.5f,775.2f));
            var end=Time.realtimeSinceStartup+1.1f;
            while(Time.realtimeSinceStartup<end)yield return null;
            var loot=Get<CoastLootSystem>();
            Check(TouchIcon("Interact","Crate"),"contextual crate icon within reach");
            Button("Interact");
            bool opened=Get<GameplayHud>().IsOpen;
            Check(opened && Get<GameplayHud>().IsOpen,"Mirskoy loot interaction "+loot.WorldPrompt);
            if(opened && Get<GameplayHud>().IsOpen)
            {
                var previous=bag.Count("wood");
                var grid=GameObject.Find("Container grid");
                int transfers=0;
                for(int s=0;s<24;s++)
                {
                    var slot=grid.transform.GetChild(s);
                    if(!slot.gameObject.activeInHierarchy)continue;
                    var select=slot.Find("Select").GetComponent<Button>();
                    if(slot.GetComponentsInChildren<Text>().All(text=>text.text!="Древесина"))continue;
                    select.onClick.Invoke();
                    Button("Transfer");transfers++;
                }
                Check(transfers==1 && bag.Count("wood")>previous,"loot UI transfer from Mirskoy house");
                for(int s=0;s<24;s++)
                {
                    var slot=grid.transform.GetChild(s);
                    var title=slot.GetComponentsInChildren<Text>().FirstOrDefault(t=>t.name=="Name");
                    if(title==null || string.IsNullOrEmpty(title.text))continue;
                    slot.Find("Select").GetComponent<Button>().onClick.Invoke();
                    Button("Transfer");
                }
                GameplayHud.CloseContainer();
                loot.TryInteract();
                bool waiting=!Get<GameplayHud>().IsOpen;
                GameplayHud.CloseContainer();
                now+=CoastRules.Config.lootSeconds;
                bool refilled=loot.TryInteract() && Get<GameplayHud>().IsOpen && GameObject.Find("Container grid").GetComponentsInChildren<Text>().Any(t=>t.text=="Древесина");
                Check(waiting && refilled,"depleted world box stays empty, then refills and reopens");
            }
            GameplayHud.CloseContainer();
            var state=new CoastBoxState();state.Changed(now,8);
            Check(state.Waiting(now+7) && !state.Waiting(now+8),"loot refill deadline");
            bag.TryAdd("wood",200);bag.TryAdd("parts",12);bag.TryAdd("ember",5);bag.TryAdd("cobalt",3);bag.TryAdd("stone",100);
            world.Teleport(CoastWorld.Spawn);
            var camera=Camera.main;var savedPos=camera.transform.position;var savedRot=camera.transform.rotation;
            bool placed=false;
            for(int x=1275;x<=1287&&!placed;x+=3)for(int z=780;z<=795&&!placed;z+=3)
            {
                if(!CoastRules.Ground(new Vector3(x,26,z),out var pos)||Vector3.Distance(pos,bag.transform.position)>5.4f || Vector3.Distance(pos,bag.transform.position)<2.35f)continue;
                Aim(pos);build.SelectOption("foundation");placed=build.TryPlace();build.CancelPlacement();
            }
            Check(placed,"foundation preview, collision and payment");
            if(placed)
            {
                var anchor=build.Structures[0].position;
                Check(build.Bases.Count==1 && build.Bases[0].deadline==now+CoastRules.Config.graceSeconds,"foundation starts grace");
                Aim(anchor+new Vector3(0,.15f,1.3f));build.SelectOption("wall");
                bool wall=build.TryPlace();build.CancelPlacement();
                Check(wall && build.Structures.Count==2 && build.Structures[1].supports.Count>0,"snapped wall");
                Aim(anchor+Vector3.up*.15f);build.SelectOption("cupboard");bool cupboard=build.TryPlace();build.CancelPlacement();
                Check(cupboard,"cupboard placement");
                if(cupboard)
                {
                    var cab=build.Structures.First(x=>x.id=="cupboard");
                    var embers=bag.Entries.First(e=>e.itemId=="ember");
                    bool moved=bag.Transfer(cab.contents,6,false,embers.slot,-1,2,id=>id=="ember");
                    now++;var baseId=build.Bases[0];
                    int targetFrame=Time.frameCount+2;while(Time.frameCount<targetFrame)yield return null;
                    Check(moved && cab.Embers==1 && baseId.paidUntil>now && baseId.deadline==0,"actual cupboard and automatic debit");
                }
            }
            camera.transform.SetPositionAndRotation(savedPos,savedRot);
            var tree=Enumerable.Range(0,res.Count).Select(res.Get).Where(n=>n.item=="wood").OrderBy(n=>(n.point-CoastWorld.Spawn).sqrMagnitude).First();
            world.Teleport(tree.point+Vector3.right*2);bag.Equip(bag.Entries.First(x=>x.itemId=="axe").uid);
            Check(res.Hit(tree,bag) && res.Health(tree)==75,"partial harvest");
            world.Teleport(CoastWorld.Spawn);
            WorldPickup.Spawn("ammo9",12,bag.transform.position+Vector3.right);
            var checkpoint=build.Structures.Count;int balance=bag.Count("wood");
            Get<CoastSession>().Save();
            Check(File.Exists(Path.Combine(CoastRules.SaveFolder,"resources.json")) && File.Exists(Path.Combine(CoastRules.SaveFolder,"loot-state.json")),"save files");
            Note("Restarting Coast");
            var request=SceneManager.LoadSceneAsync("Coast",LoadSceneMode.Single);
            while(!request.isDone || !Get<CoastVitals>())yield return null;
            Check(!Object.FindObjectsByType<MeshFilter>().Any(m=>m.name=="Winter drifts / menu only"),"Coast has no menu snow");
            for(int j=0;j<6;j++)yield return null;
            bag=Get<PlayerInventory>();build=Get<ConstructionSystem>();
            map=Get<IslandMapOverlay>();
            Check(map.HasWaypoint && Vector2.Distance(map.WaypointDelta,Vector2.Scale(pinPoint-map.PlayerUV,map.Data.Size))<1f,"waypoint restored on scene reload");
            map.Open();
            Canvas.ForceUpdateCanvases();
            press=map.GetComponentInChildren<MapPress>();
            press.OnPointerDown(input);
            holdEnd=Time.unscaledTime+.55f;
            while(Time.unscaledTime<holdEnd)yield return null;
            yield return null;
            press.OnPointerUp(input);
            Check(!map.HasWaypoint,"hold again removes waypoint");
            map.Close();
            CheckFit(bag.GetComponent<MobilePlayerController>(),"direct load");
            Check(bag.Count("wood")==balance && build.Structures.Count==checkpoint && checkpoint>0,"scene reload preserves inventory and structures");
            var restored=Get<CoastResources>();
            Check(restored.Health(restored.Get(tree.id))==75,"scene reload preserves resource damage");
            var pickup=Object.FindObjectsByType<WorldPickup>().FirstOrDefault(p=>p.ItemId=="ammo9");
            int rounds=bag.Count("ammo9");
            Check(pickup && pickup.Take(bag) && bag.Count("ammo9")==rounds+12 && !pickup.Take(bag),"saved world pickup cannot be collected twice");
            if(build.Bases.Count>0)
            {
                Check(build.Bases[0].paidUntil>now && build.Structures.Any(x=>x.id=="cupboard" && x.Embers==1),"saved base payment and spare ember");
                var placedCab=build.Structures.FirstOrDefault(x=>x.id=="cupboard");
                if(placedCab!=null)
                {
                    var controller=bag.GetComponent<CharacterController>();controller.enabled=false;
                    bag.transform.position=placedCab.position+Vector3.back*1.25f+Vector3.up*.08f;controller.enabled=true;
                    bag.Equip(bag.Entries.First(x=>x.itemId=="cobalt").uid);
                    Aim(placedCab.position+Vector3.up*.8f);
                    if(build.TryInteract())
                    {
                        Button("Use charge");
                        Check(!build.Structures.Any(x=>x.id=="cupboard") && build.Bases[0].raided && build.Bases[0].deadline==now+CoastRules.Config.raidSeconds,"actual cupboard raid and 30 min configuration path");
                        Aim(placedCab.position);
                        build.SelectOption("furnace");
                        bool furnace=build.TryPlace();build.CancelPlacement();
                        Check(furnace,"place furnace on freed slab");
                        if(furnace)
                        {
                            int coal=bag.Count("coal"),iron=bag.Count("iron"),ore=bag.Count("iron_ore");
                            Aim(placedCab.position+Vector3.up*.68f);
                            if(build.TryInteract())
                            {
                                Button("Smelt iron");
                                now+=11;
                                int target=Time.frameCount+2;while(Time.frameCount<target)yield return null;
                                Button("Collect");
                                Check(bag.Count("iron")==iron+5 && bag.Count("coal")==coal-1 && bag.Count("iron_ore")==ore-5,"smelt, wait and collect");
                                build.CloseMenu();
                            }
                            else Check(false,"open furnace");
                        }
                    }
                    else Check(false,"cabinet inspection for raid");
                }
                now+=500;
                int until=Time.frameCount+3;while(Time.frameCount<until)yield return null;
                Check(build.Structures.Count==0,"unattended base expiry after offline time");
            }
            var bossReview=ReviewBoss(bag);while(bossReview.MoveNext())yield return null;
            try{Check(true,EconomyChecks.Run(bag));}catch(Exception e){Check(false,e.ToString());}
            var port=ReviewPort(bag);while(port.MoveNext())yield return null;
            var roadside=ReviewRoads();while(roadside.MoveNext())yield return null;
        }

        static IEnumerator ReviewWinter(){
            var book=WinterBook.Current;
            var menu=Get<MainMenuController>();
            const string dir="Tools/Coast/Quarry/";
            Directory.CreateDirectory(dir);
            int untilFrame=0;
            void Shot(string label){
                ScreenCapture.CaptureScreenshot(Path.GetFullPath(dir+label+".png"),2);
                untilFrame=Time.frameCount+3;
            }
            float until=Time.unscaledTime+1.1f;while(Time.unscaledTime<until)yield return null;
            foreach(var path in new[]{"Frost/Drifts","Coast/Sod","Coast/Understory","CoastLink/Weather"}){
                var shader=Resources.Load<Shader>(path);
                Check(shader && shader.isSupported && !ShaderUtil.ShaderHasError(shader),path+" / current platform shader");
            }
            var drift=Object.FindObjectsByType<MeshFilter>().FirstOrDefault(m=>m.name=="Winter drifts / menu only");
            Check(drift && drift.sharedMesh && drift.sharedMesh.vertexCount>5000,"menu snow on lane, banks and boughs");
            Shot("winter-menu");while(Time.frameCount<untilFrame)yield return null;
            menu.ShowServers();yield return null;yield return null;
            Shot("modes");while(Time.frameCount<untilFrame)yield return null;
            Button("Local mode");yield return null;yield return null;
            Check(menu.CurrentPage=="Local" && GameObject.Find("Room name") && GameObject.Find("Room password") &&
                GameObject.Find("Create room"),"local lobby, fields and hosting controls");
            Shot("lobby");while(Time.frameCount<untilFrame)yield return null;
            menu.ShowHome();yield return null;
            int[] counts=new int[10];for(int i=0;i<100;i++)counts[WinterBook.Prize(i)]++;
            Check(counts.SequenceEqual(WinterBook.chance) && counts.All(x=>x>0),"all ten prize probabilities");
            for(int i=0;i<3;i++)WinterBook.Progress(0);
            menu.ShowWinter();yield return null;
            Button("Claim0");Check(book.snow==10 && !book.Claim(0),"season quest pays once");
            book.snow+=200;
            Button("Tab1");yield return null;
            Button("Winter buy");yield return null;Button("Winter buy");yield return null;
            Check(book.cap==0 && !book.Buy(0) && book.snow==210-WinterBook.Cost(0),"store transaction and hat");
            foreach(int i in new[]{2,15}){book.Buy(i);book.Wear(i);}
            Check(book.Worn(2) && book.Worn(15) && book.Worn(0),"separate outfit, head and back slots");
            Shot("winter-shop");while(Time.frameCount<untilFrame)yield return null;
            Button("Later");Button("Later");Button("Item18");
            Check(Enumerable.Range(0,19).All(i=>Resources.Load<Texture2D>("Frost/"+i)),"all 19 store previews, last page reachable");
            Button("Tab2");yield return null;
            var icons=Get<WinterPanel>().GetComponentsInChildren<RawImage>();
            Check(icons.Length>=11 && icons.All(p=>p.texture),"ten wheel cards and event badge");
            Button("Spin");Button("Spin");
            Check(book.rolls==1,"wheel ignores repeat tap");
            until=Time.unscaledTime+3.6f;while(Time.unscaledTime<until)yield return null;
            Check(!Get<WinterPanel>().Spinning && book.rolls==1,"wheel result");
            Shot("winter-wheel");while(Time.frameCount<untilFrame)yield return null;
            Button("Winter close");
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new WinterBook()),book);book.Save();
            yield return null;
        }
        static IEnumerator ReviewPort(PlayerInventory bag){
            var k=Get<KanePort>();var vit=Get<CoastVitals>();var world=Get<CoastWorld>();
            var map=Get<IslandMapOverlay>();
            var nodes=Get<CoastResources>();var hud=Get<GameplayHud>();
            var start=bag.transform.position;
            var ore=Enumerable.Range(0,nodes.Count).Select(i=>nodes.Get(i)).First(n=>n!=null && n.item=="iron_ore" && nodes.Health(n)>0);
            world.Teleport(ore.point+Vector3.right*8);
            float wait=Time.time+.81f;while(Time.time<wait)yield return null;
            Check(map.GetComponentsInChildren<Image>().Any(x=>x.name=="Ore" && x.sprite),"ore preview visible on minimap");
            map.Open();Canvas.ForceUpdateCanvases();
            var press=map.GetComponentInChildren<MapPress>();var view=(RectTransform)press.transform;
            var target=map.Data.WorldToUV(start);
            var input=new PointerEventData(EventSystem.current){position=RectTransformUtility.WorldToScreenPoint(null,view.TransformPoint(Rect.NormalizedToPoint(view.rect,target)))};
            press.OnPointerDown(input);wait=Time.unscaledTime+.61f;while(Time.unscaledTime<wait)yield return null;
            press.OnPointerUp(input);
            Check(map.HasWaypoint && !map.Travel() && !map.GetComponentsInChildren<Image>().Any(x=>x.name=="Ore"),"no ore on full map or warp outside admin");
            map.Close();hud.OpenAdmin();
            Check(GameplayHud.LocalAdmin && map.Travel() && (bag.transform.position-start).sqrMagnitude<2,"admin travel to active pin "+bag.transform.position+" aim "+start);
            hud.Close();
            int ammo=bag.Count("ammo9");var season=WinterBook.Current;season.mail[3]=1;season.Save();
            var delivery=Get<WinterDelivery>();delivery.enabled=true;delivery.Bind(bag);
            wait=Time.time+1;while(Time.time<wait)yield return null;
            Check(season.mail[3]==0 && bag.Count("ammo9")==ammo+30,"9mm parcel delivered, 30 rounds");
            var floor=Get<CoastInteriors>().transform.Find("Interior P2_SouthPolice_01");
            if(floor){
                world.Teleport(floor.position);Get<CoastInteriors>().Refresh();
                for(int i=0;i<5;i++)yield return null;
                Photo("dispatch",floor.TransformPoint(-2.87f,1.58f,1.69f),floor.TransformPoint(-4.42f,.79f,3.8f),48);
            }
            float life=vit.State.health;vit.State.health=10000;
            var origin=bag.transform.position;
            Vector3 P(float x,float y,float z)=>KanePort.PointAt(x,y,z);
            Check(k && !k.Open && !KanePort.Pull(origin),"K17 starts locked, no remote activation");
            world.Teleport(KanePort.Entrance);
            float t=Time.time+.5f;while(Time.time<t)yield return null;
            Check(KanePort.Pull(bag.transform.position) && !KanePort.Pull(bag.transform.position) && !k.Open,"single lever activation "+bag.transform.position);
            t=Time.time+5.35f;while(Time.time<t)yield return null;
            Photo("K17",P(30,18,-6),P(0,3,33),58);
            bool walk=k.Open;
            for(int z=-10;z<52;z++)if(!Physics.Raycast(P(0,1.3f,z),Vector3.down,1.56f,CoastRules.FloorMask)){
                walk=false;Note("deck gap z="+z);break;
            }
            Check(walk,"K17 continuous collision from wharf to lab");
            Check(k.Guns.All(x=>x && x.HP==500),"four sentries at 500 HP");
            for(int i=3;i>=0;i--){
                var gun=k.Guns[i];
                Check(gun.GetComponents<PortTarget>().Length==1 && gun.GetComponent<Collider>().GetComponentInParent<PortTarget>()==gun,"K17 independent hitbox "+i);
                var gunOrigin=gun.transform.position-gun.transform.forward*2.7f;
                bool traced=Physics.Raycast(gunOrigin,gun.transform.forward,out var bullet,3.8f,~0,QueryTriggerInteraction.Ignore)
                    && bullet.collider.GetComponentInParent<PortTarget>()==gun;
                Check(traced,"K17 line of fire reaches gun "+i);
                if(traced)bullet.collider.GetComponentInParent<PortTarget>().Hit(125);
                else gun.Hit(125);
                if(i==3)Photo("Outlands-Kane-turret",gun.transform.TransformPoint(2.1f,1.3f,-2.45f),gun.transform.position,44);
                Check(gun.HP==375 && (i==0 || k.Guns[i-1].HP==500),"K17 independent damage "+i);
                gun.Hit(375);
            }
            Check(CoastRules.Read<CoastPlayerState>("player.json").port.sentries.All(x=>x==0),"destroyed sentries persisted");
            world.Teleport(P(0,0,50));
            t=Time.time+4;while(!k.Boss && Time.time<t)yield return null;
            Check(k.Boss && k.Boss.HP==5000 && k.Drone && k.Drone.gameObject.activeInHierarchy,"Kane and armed drone");
            if(k.Boss){
                float hp=vit.State.health;
                k.Boss.Hit(440);
                t=Time.time+.22f;while(Time.time<t)yield return null;
                var bars=GameObject.Find("Boss health");
                Check(bars && bars.transform.Cast<Transform>().Count(tr=>tr.gameObject.activeSelf)==5 && Mathf.Abs(((RectTransform)bars.transform.GetChild(4).GetChild(0)).anchorMax.x-.56f)<.01f,"five 1000 HP cells, partial fill");
                t=Time.time+3.73f;while(Time.time<t)yield return null;
                var pawn=k.Boss.transform;
                Photo("Kane",pawn.TransformPoint(.94f,1.31f,2.52f),pawn.position+Vector3.up*1.03f,47);
                Check(!k.Drone.gameObject.activeSelf && vit.State.health<=hp-35,"drone detonation and damage "+(hp-vit.State.health));
                k.Boss.Hit(5000);k.Boss.Hit(100);
                var drops=vit.State.prizes.Where(c=>c.kane).ToArray();
                Check(drops.Length==1 && drops[0].contents.Any(entry=>entry.itemId=="ember" && entry.quantity==20),"unique green cache with 20 embers");
                Check(drops.Length==1 && new[]{"saiga12","aug","ammo12","ammo556","steel_helmet","steel_chest","steel_legs"}.All(id=>drops[0].contents.Any(e=>e.itemId==id)),"K17 steel set, tier three weapons and matched ammunition");
                if(drops.Length>0){
                    world.Teleport(drops[0].point+KanePort.Bearing*Vector3.back*1.4f);
                    yield return null;var chest=Object.FindObjectsByType<LootContainer>().FirstOrDefault(x=>x.name==drops[0].Title);
                    if(chest)chest.Open();yield return null;
                    Check(chest && Get<GameplayHud>().IsOpen,"green cache inventory opens");
                }
            }
            vit.State.health=life;
        }

        static IEnumerator ReviewFrontier(PlayerInventory bag)
        {
            var world=Get<CoastWorld>();var wildlife=Get<CoastWildlife>();
            var player=bag.transform;var motor=bag.GetComponent<MobilePlayerController>();
            var rider=bag.GetComponent<HorseRider>();var combat=bag.GetComponent<PlayerCombat>();
            var capsule=bag.GetComponent<CharacterController>();
            var origin=player.position;
            Time.captureDeltaTime=1f/24;
            var joy=Get<MobileJoystick>();var r=(RectTransform)joy.transform;
            void Move(Vector3 dir){
                joy.ResetInput();
                var v=Quaternion.Euler(0,-Camera.main.transform.eulerAngles.y,0)*dir;
                var point=RectTransformUtility.WorldToScreenPoint(null,r.TransformPoint(r.rect.center+new Vector2(v.x,v.z)*r.rect.height));
                joy.OnPointerDown(new PointerEventData(EventSystem.current){position=point,pointerId=96,button=PointerEventData.InputButton.Left});
            }
            Check(CoastAudio.MixerReady && Resources.LoadAll<AudioClip>("Foley").Length>=40,"mixer and 40 action, animal and ambience clips");
            world.Teleport(new Vector3(1409.262f,44.016f,103.158f));
            float t=Time.time+.62f;while(Time.time<t)yield return null;
            Check(motor.InWater&&!motor.Swimming,"ford is walkable "+player.position);
            world.Teleport(new Vector3(1532.823f,28.314f,117.862f));
            t=Time.time+1.5f;while(Time.time<t)yield return null;
            Check(motor.Swimming&&!capsule.isGrounded,"deep water swimming "+player.position);
            Photo("swim",player.position+new Vector3(2.41f,2.01f,1.81f),player.position+Vector3.up*1.12f);
            Move(Vector3.forward);t=Time.time+5.2f;
            var anim=motor.VisualRoot.GetComponentInChildren<Animator>();
            bool run=false;
            while(Time.time<t){run|=!motor.InWater && motor.MotionState=="Run" && motor.PlanarSpeed>2.2f;yield return null;}
            joy.ResetInput();
            Check(!motor.Swimming && !motor.InWater && player.position.z>124,"swim to bank "+player.position);
            Check(run && anim && anim.runtimeAnimatorController && anim.HasState(0,Animator.StringToHash("Base Layer.Run")),"run clip from mobile stick");
            var weapon=bag.Equipped;
            bag.TryAdd("ak47",1);var rifle=bag.Entries.First(x=>x.itemId=="ak47");
            bag.Equip(rifle.uid);Move(Vector3.forward);
            t=Time.time+.62f;while(Time.time<t)yield return null;
            Check(motor.MotionState=="Run" && anim.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.Run") && bag.Equipped==rifle,"armed run, Animator state");
            Photo("rifle-run",player.position+Quaternion.Euler(0,motor.FacingYaw,0)*new Vector3(2.4f,1.36f,1.63f),player.position+Vector3.up*.99f);
            bag.RemoveEntry(rifle.uid);
            bag.Unequip(ArmorSlot.None);Move(Vector3.forward);
            t=Time.time+.53f;while(Time.time<t)yield return null;
            Check(bag.Equipped==null,"empty hands");
            Check(motor.MotionState=="Run","unarmed run "+motor.MotionState);
            if(weapon!=null)bag.Equip(weapon.uid);
            joy.ResetInput();motor.ToggleCrouch();
            t=Time.time+.52f;while(Time.time<t)yield return null;
            var rig=motor.VisualRoot.GetComponentsInChildren<Transform>();
            float Height(string name)=>rig.First(x=>x.name=="mixamorig:"+name).position.y-player.position.y;
            Check(motor.MotionState=="Crouch" && Height("Hips")>.38f && Height("Hips")<.89f,"crouch pelvis "+Height("Hips"));
            Photo("axe-crouch",player.position+Quaternion.Euler(0,motor.FacingYaw,0)*new Vector3(2.21f,.9f,.77f),player.position+Vector3.up*.6f);
            bag.Equip(bag.Entries.First(x=>x.itemId=="pickaxe").uid);
            Move(Vector3.forward);
            t=Time.time+.62f;while(Time.time<t)yield return null;
            Check(motor.MotionState=="Sneak" && Mathf.Abs(Mathf.Min(Height("LeftFoot"),Height("RightFoot"))-.10f)<.18f,"sneak planted ankle "+Height("LeftFoot")+" "+Height("RightFoot"));
            Photo("sneak",player.position+player.right*2.45f+Vector3.up*.83f,player.position+Vector3.up*.6f);
            if(weapon!=null)bag.Equip(weapon.uid);
            joy.ResetInput();motor.ToggleCrouch();
            t=Time.time+.35f;while(Time.time<t)yield return null;
            motor.RequestJump();bool leap=false,fall=false,land=false;
            t=Time.time+1.55f;while(Time.time<t){
                leap|=motor.MotionState=="Leap";land|=motor.MotionState=="Land";
                if(!fall && motor.MotionState=="Fall"){fall=true;Photo("jump",player.position+player.right*2.8f+Vector3.up,player.position+Vector3.up*.87f);}
                yield return null;
            }
            Check(leap && fall && land && !motor.IsAirborne,"jump fall land "+leap+" "+fall+" "+land);
            world.Teleport(new Vector3(1368.5f,27.8f,-150.5f));
            t=Time.time+.47f;while(Time.time<t)yield return null;
            Photo("rail",player.position+new Vector3(-5,2.31f,-3.25f),player.position+new Vector3(4,0,2));
            Check(world.GetComponentsInChildren<Transform>().Count(x=>x.name=="Rail buffer")==10,"five track sections with end stops");
            world.Teleport(new Vector3(1115,40,845));
            t=Time.time+.59f;while(Time.time<t)yield return null;
            var horse=wildlife.Spawn(WildKind.Horse,player.position+Vector3.forward*1.94f);
            Check(horse && horse.Seat && horse.GetComponent<SkinnedMeshRenderer>(),"horse rig");
            if(horse){
                world.Teleport(horse.transform.position+horse.transform.right*1.79f);
                t=Time.time+.42f;while(Time.time<t)yield return null;
                bag.TryAdd("saddle",1);
                int before=bag.Count("saddle");combat.Interact();
                Check(horse.Saddled && horse.Seat.Find("Saddle") && bag.Count("saddle")==before-1,"attach saddle once "+combat.InteractionPrompt);
                combat.Interact();
                Check(rider.Riding && horse.Mounted && !capsule.enabled,"mount via interaction");
                if(rider.Riding){
                    t=Time.time+.33f;while(Time.time<t)yield return null;
                    Photo("bridle",horse.transform.TransformPoint(1.37f,2,.86f),horse.transform.TransformPoint(0,1.73f,.54f),40);
                    Photo("rider",horse.transform.TransformPoint(3.64f,1.55f,2.27f),horse.transform.TransformPoint(0,1.27f,.05f),43);
                    float takeoff=horse.transform.position.y;
                    motor.RequestJump();
                    Check(horse.Airborne && !horse.TryJump() && !rider.Leave(false),"mounted jump uses rider button, no double jump or dismount");
                    float peak=0; bool jumpPhoto=false;t=Time.time+2.5f;
                    while(horse.Airborne && Time.time<t){
                        peak=Mathf.Max(peak,horse.transform.position.y-takeoff);
                        if(peak>1 && !jumpPhoto){jumpPhoto=true;Photo("horse-jump",horse.transform.TransformPoint(4.5f,1.3f,1.7f),horse.transform.position+Vector3.up,54);}
                        yield return null;
                    }
                    Check(peak>.85f && peak<1.4f && !horse.Airborne && rider.Riding && Mathf.Abs(horse.transform.position.y-takeoff)<.2f,"horse arc, rider and landing "+peak);
                    Vector3 start=horse.transform.position;
                    Move(horse.transform.forward);
                    t=Time.time+1.03f;while(Time.time<t)yield return null;
                    joy.ResetInput();
                    Check((horse.transform.position-start).sqrMagnitude>1 && Vector3.Distance(player.position,horse.Seat.position)<1,"stick drives horse with rider "+horse.Speed);
                    t=Time.time+.49f;while(Time.time<t)yield return null;
                    combat.Interact();
                    Check(!horse.Mounted && !rider.Riding && capsule.enabled && horse.Speed<.1f,"stop and dismount");
                    Get<CoastSession>().Save();
                    Check(CoastRules.Read<CoastWildlife.Herd>("wildlife.json").list.Any(e=>e.saddled && (e.point-horse.transform.position).sqrMagnitude<.1f),"tamed horse saved");
                }
            }
            foreach(var kind in new[]{WildKind.Cow,WildKind.Hen,WildKind.Lion,WildKind.Lioness}){
                var animal=wildlife.Spawn(kind,player.position+Vector3.right*(6+3*(int)kind));
                if(animal){
                    var pos=animal.transform.position;
                    var offset=kind==WildKind.Hen?.24f:kind==WildKind.Cow?1:.61f;
                    Photo(kind.ToString(),animal.transform.TransformPoint(2.86f*offset,offset*1.52f,offset*1.89f),pos+Vector3.up*offset,55);
                    wildlife.Noise(pos,2);
                }
                Check(animal && animal.Alarmed && animal.GetComponent<SkinnedMeshRenderer>().bones.Length>7,"spawn and react "+kind);
            }
            world.Teleport(new Vector3(1183,26,791));
            t=Time.time+2.25f;while(Time.time<t)yield return null;
            var zombies=Object.FindObjectsByType<CoastTarget>(FindObjectsSortMode.None).Where(x=>(int)x.Role>=5 && (int)x.Role<=8).ToArray();
            float maxTurn=0;
            int samples=Time.frameCount+36;
            while(Time.frameCount<samples){
                foreach(var z in zombies)if(z)maxTurn=Mathf.Max(maxTurn,z.ReviewHeadAngle);
                yield return null;
            }
            Check(maxTurn>0 && maxTurn<61,"zombie neck pose bounded on moving ragged tracks "+maxTurn);
            var bodies=zombies.Where(z=>z).Select(z=>z.GetComponentInChildren<MaleTextureClothing>()).Where(c=>c)
                .Select(c=>c.BodyRenderers.OfType<SkinnedMeshRenderer>().OrderByDescending(r=>r.sharedMesh.vertexCount).First()).ToList();
            Check(bodies.Count>3 && bodies.Select(b=>b.sharedMesh).Distinct().Count()==1 &&
                bodies.Select(b=>b.rootBone).Distinct().Count()==bodies.Count,"patrol shares mesh with independent rigs "+bodies.Count);
            Check(Get<CoastFront>().RoamingCount>=3,"additional roaming infected "+Get<CoastFront>().RoamingCount);
            Check(zombies.Select(x=>x.Role).Distinct().Count()==4,"Mirskoy patrol "+string.Join(",",zombies.Select(x=>x.Role)));
            foreach(var npc in zombies.Where(x=>x).GroupBy(x=>x.Role).Select(g=>g.First())){
                var focus=npc.transform.position+Vector3.up*1.3f;
                Photo("kit-"+npc.Role,focus+npc.transform.TransformDirection(new Vector3(.77f,.31f,1.58f)),focus,44);
            }
            var vit=Get<CoastVitals>();var originalHp=vit.State.health;
            if(zombies.Length>0){
                // Patrol order and facing vary. Require a clear, level approach, then
                // film from the player's side. Never place either actor inside scenery.
                CoastTarget npc=null; Vector3 approach=default;
                foreach(var candidate in zombies.OrderBy(e=>e.Role)){
                    var from=candidate.transform.position;
                    for(int i=0;i<16;i++){
                        var dir=Quaternion.Euler(0,22.5f*i,0)*Vector3.forward;
                        var goal=from+dir*3.15f;
                        if(!CoastRules.Ground(goal,out var floor) || Mathf.Abs(floor.y-from.y)>.2f ||
                            Physics.CheckCapsule(floor+Vector3.up*.39f,floor+Vector3.up*1.52f,.33f,~0,QueryTriggerInteraction.Ignore) ||
                            Physics.CapsuleCast(from+Vector3.up*.55f,from+Vector3.up*1.6f,.31f,dir,3.55f,CoastRules.FloorMask,QueryTriggerInteraction.Ignore) ||
                            Physics.Linecast(floor+Vector3.up*1.6f,from+Vector3.up*2.15f,CoastRules.FloorMask))continue;
                        npc=candidate;approach=floor;break;
                    }
                    if(npc)break;
                }
                Check(npc,"clear approach to a patrol");
                if(!npc)throw new InvalidOperationException("No open patrol lane");
                var before=npc.transform.position;
                var close=Vector3.Lerp(before,approach,.46f);
                world.Teleport(close);
                var cam=Camera.main;var orbit=cam.GetComponent<MobileThirdPersonCamera>();
                orbit.enabled=false;
                var forward=(before-approach).normalized;
                cam.transform.position=close+Vector3.up*1.52f+forward*.085f;
                cam.transform.LookAt(before+Vector3.up*1.51f);
                var barrier=new GameObject("QA opaque partition");
                barrier.layer=CoastRules.ShellLayer;
                barrier.transform.SetPositionAndRotation((close+before)*.5f+Vector3.up*1.5f,Quaternion.LookRotation(forward));
                barrier.AddComponent<BoxCollider>().size=new Vector3(5,3,.18f);
                Physics.SyncTransforms();
                npc.Hit(11);
                float behind=Time.time+.46f;while(Time.time<behind)yield return null;
                var covered=npc.transform.Find("Health/HP");
                Check((!covered || !covered.gameObject.activeInHierarchy) && !npc.Firing && vit.State.health==originalHp,"solid cover blocks sight and damage");
                world.Teleport(approach);
                cam.transform.position=approach+Vector3.up*1.52f+forward*.22f;
                cam.transform.LookAt(npc.transform.position+Vector3.up*1.54f);
                barrier.SetActive(false);Object.Destroy(barrier);Physics.SyncTransforms();
                float watch=Time.time+5;bool hp=false;
                while(Time.time<watch){
                    var bar=npc.transform.Find("Health/HP");
                    hp|=bar && bar.gameObject.activeInHierarchy && bar.GetComponent<Text>().text==Mathf.CeilToInt(npc.HP)+" / "+npc.MaxHealth;
                    if(hp && npc.Firing && vit.State.health<originalHp)break;
                    yield return null;
                }
                orbit.enabled=true;
                Check(hp,"walker current/max HP "+npc.Role);
                Check(vit.State.health<originalHp && npc.Firing && Vector3.Distance(before,npc.transform.position)>.35f,"walker pursues, then strikes "+npc.Role+" "+before+" to "+npc.transform.position+" player "+player.position);
                npc.Hit(1000);
            }
            // The close-up QA camera was pointing at a moving NPC. Restore the orbit
            // and wait for its LateUpdate before calculating the world-space source.
            world.Teleport(origin);
            int cameraReady=Time.frameCount+5;while(Time.frameCount<cameraReady)yield return null;
            var hitFrom=Camera.main.transform.right;
            vit.Damage(1,ArmorSlot.None,player.position+hitFrom*2);
            t=Time.time+.17f;while(Time.time<t)yield return null;
            var arrow=GameObject.Find("Damage bearing");
            Check(arrow && arrow.GetComponent<CanvasGroup>().alpha>.5f && Mathf.Abs(Mathf.DeltaAngle(arrow.transform.eulerAngles.z,-90))<5,"damage arrow to camera right");
            vit.State.health=originalHp;
            t=Time.time+.42f;while(Time.time<t)yield return null;
            Time.captureDeltaTime=originalStep;
        }

        static IEnumerator ReviewTools(PlayerInventory bag)
        {
            int painted;
            var pose=bag.GetComponent<PlayerEquipmentView>();
            var motor=bag.GetComponent<MobilePlayerController>();
            var wasBlocked=MobilePlayerController.UIBlocked;
            MobilePlayerController.UIBlocked=true;
            Time.captureDeltaTime=1f/24f;
            int settled=Time.frameCount+16;while(Time.frameCount<settled)yield return null;
            foreach(var kind in new[]{"axe","pickaxe"})
            {
                bag.Equip(bag.Entries.First(x=>x.itemId==kind).uid);
                painted=Time.frameCount+2;while(Time.frameCount<painted)yield return null;
                var grip=bag.GetComponentsInChildren<MeshFilter>().FirstOrDefault(m=>m.sharedMesh && m.sharedMesh.name.Contains(kind));
                Check(grip!=null,kind+" FBX attached");
                if(!grip)continue;
                Quaternion LocalPose()=>Quaternion.Inverse(Quaternion.Euler(0,motor.FacingYaw,0))*grip.transform.rotation;
                void Shot(string stage){
                    var root=bag.transform.position;
                    Photo(kind+stage,root+Quaternion.Euler(0,motor.FacingYaw,0)*new Vector3(2.98f,1.43f,1.26f),root+Vector3.up*1.25f);
                }
                Shot("-rest");
                var hands=new HandleReview(grip,bag.transform);
                hands.Sample(0,true);
                var origin=LocalPose();var timer=Time.time;pose.Swing(kind=="pickaxe");
                float impact=PlayerEquipmentView.ImpactTime(kind=="pickaxe");
                int lastHandFrame=Time.frameCount;
                void ReviewHands(){
                    if(lastHandFrame==Time.frameCount)return;
                    lastHandFrame=Time.frameCount;
                    float dt=Time.time-timer;
                    hands.Sample(dt,true);
                }
                while(Time.time-timer<impact*.49f){yield return null;ReviewHands();}
                Shot("-raise");
                float arc=Quaternion.Angle(origin,LocalPose());
                while(Time.time-timer<impact){yield return null;ReviewHands();}
                Shot("-contact");
                var joints=pose.GetComponentsInChildren<Transform>();
                foreach(string side in new[]{"Right","Left"}){
                    Transform Bone(string suffix)=>joints.First(j=>j.name.EndsWith(":"+side+"Hand"+suffix));
                    var shaft=grip.transform.up;
                    float near=1,far=0;
                    foreach(var finger in new[]{"Index","Middle","Ring","Pinky"}){
                        var joint=Bone(finger+"2");
                        float radius=Vector3.ProjectOnPlane(joint.position-grip.transform.position,shaft).magnitude;
                        near=Mathf.Min(near,radius);
                        far=Mathf.Max(far,radius);
                    }
                    Check(near>.012f && far<.058f,kind+" "+side+" finger joints around handle (mm) "+Mathf.RoundToInt(near*1000)+"-"+Mathf.RoundToInt(far*1000));
                }
                if(kind=="axe"){
                    var midpoint=grip.transform.position+grip.transform.up*.16f;
                    Photo("grip",midpoint+Quaternion.Euler(0,motor.FacingYaw,0)*new Vector3(.65f,.07f,.46f),midpoint,26);
                    Photo("grip-reverse",midpoint+Quaternion.Euler(0,motor.FacingYaw,0)*new Vector3(-.69f,.04f,.41f),midpoint,26);
                }
                float contact=Quaternion.Angle(origin,LocalPose());
                Check(arc>20 && contact>10,kind+" swing moves through wind-up and contact, degrees "+arc+" / "+contact);
                while(Time.time-timer<.72f){yield return null;ReviewHands();}
                hands.Finish(kind);
                Check(hands.Frames>=16 && hands.Worst<.0005f && hands.MaxBend<50f,kind+" sampled grip clearance and wrist bend");
                Note($"{kind} held finger vertices, {hands.Frames} frames: deepest {hands.Worst*1000:F1} mm, max wrist bend {hands.MaxBend:F1} deg");
                Check(Quaternion.Angle(origin,LocalPose())<4,kind+" returns to carry pose");
            }
            MobilePlayerController.UIBlocked=wasBlocked;
            Time.captureDeltaTime=originalStep;
        }

        static IEnumerator ReviewBoss(PlayerInventory bag)
        {
            var guardian=Get<CoastGuardian>();
            var circuit=Get<BreachCircuit>();
            var scene=Get<CoastWorld>();
            var actor=Get<PlayerCombat>();
            var front=Get<CoastFront>();
            // Keep the stationary test character in the hangar for this scripted
            // multi-wave encounter. Incoming damage and respawn are checked below.
            var scripted=Get<CoastVitals>();
            float entryHealth=scripted.State.health;
            scripted.State.health=10000;
            var turret=front.Sentry(1);
            Check(front.GunCount==10 && turret,"ten turret anchors");
            var weapons=ReviewSentries(front,scene);
            while(weapons.MoveNext())yield return null;
            turret.Hit(50);Check(turret.Damaged,"turret takes damage");
            Check(turret.MaxHealth==1000 && turret.HP==950,"Breach 1000 HP");turret.Hit(1000);Check(turret.Broken && !turret.GetComponent<Collider>().enabled,"turret destroyed");
            Check(!circuit.Open && !Get<ScorpionMotion>(),"closed boss compartment before activation");
            for(int k=0;k<4;k++){
                scene.Teleport(BreachCircuit.Stations[k]+Vector3.forward*1.4f);
                int ready=Time.frameCount+3;while(Time.frameCount<ready)yield return null;
                var beforePick=circuit.Collected;actor.Interact();actor.Interact();
                Check(circuit.Collected==beforePick+1,"crystal once only "+k);
            }
            scene.Teleport(BreachCircuit.Reactor+Vector3.back*3.4f);
            int readyAt=Time.frameCount+3;while(Time.frameCount<readyAt)yield return null;
            for(int k=1;k<=4;k++){actor.Interact();Check(circuit.Inserted==k,"reactor receives crystal "+k);}
            float stationTime=Time.time+4.4f;
            while(Time.time<stationTime && front.Living<5)yield return null;
            var roles=Object.FindObjectsByType<CoastTarget>(FindObjectsSortMode.None);
            Check(roles.Where(e=>(int)e.Role<5).All(e=>e.MaxHealth==new[]{90f,300f,450f,525f,255f}[(int)e.Role]),"actual airfield patrol -25 percent HP");
            Check(roles.Where(e=>(int)e.Role<5).Select(e=>e.Role).Distinct().Count()==5,"five soldier roles in B04 "+string.Join(",",roles.Where(e=>(int)e.Role<5).Select(e=>e.Role)));
            float facingError=0;
            for(int sample=0;sample<32;sample++){
                foreach(var unit in roles)if(unit && (int)unit.Role<9)facingError=Mathf.Max(facingError,unit.ReviewFacingError);
                yield return null;
            }
            Check(facingError<28f,"airfield head angle relative to body "+facingError);
            foreach(var enemy in roles.Where(e=>e && (int)e.Role<5)){
                var focus=enemy.transform.position+Vector3.up*1.26f;
                Photo("kit-"+enemy.Role,focus+enemy.transform.TransformDirection(new Vector3(.63f,.27f,1.81f)),focus,41);
            }
            Check(front.CallTransport(),"truck enters on clear lane");
            if(front.Transport){
                var truck=front.Transport;
                Photo("convoy",truck.TransformPoint(5,3.12f,6),truck.TransformPoint(0,1,0),39);
            }
            var saved=CoastRules.Read<CoastPlayerState>("player.json");
            Check(circuit.Open && saved.crystalMask==15 && saved.installedCrystals==4 && saved.sentryHp[1]==0,"saved circuit and destroyed turret");
            Photo("bay",BreachCircuit.Reactor+new Vector3(9,5,-10),BreachCircuit.Reactor+new Vector3(-3,2,6),68);
            Get<CoastWorld>().Teleport(guardian.transform.position+Vector3.forward*3);
            int before=bag.Count("ember");
            int spawnFrame=Time.frameCount+4;while(Time.frameCount<spawnFrame)yield return null;
            var hangar=Get<CoastWorld>().GetComponentsInChildren<Transform>(true);
            Check(hangar.Any(t=>t.name=="P2_Breach_02 Vault Shell") &&
                hangar.Any(t=>t.name=="P2_Breach_02 Vault COL") &&
                !hangar.Any(t=>t.name.StartsWith("P2_Breach_04 Warden")),"hangar loaded without Warden meshes or collider");
            Check(!Physics.Raycast(new Vector3(-864,31,92),Vector3.back,4.6f,1<<CoastRules.ShellLayer),
                "former Warden volume clear at chest height");
            var scorpion=Get<ScorpionMotion>();
            var gait=scorpion.GetComponentInChildren<Animation>();
            var suit=scorpion.GetComponent<ScorpionSkin>();
            var centre=guardian.transform.position+Vector3.up;
            var bossForm=suit.Suit.sharedMesh;
            Check(bossForm.vertexCount>15000 && bossForm.bindposeCount==suit.Suit.bones.Length,"bespoke Scorpion mesh mapped to Idle bind skeleton");
            var wrist=scorpion.GetComponentsInChildren<Transform>().First(j=>j.name.EndsWith(":RightHand"));
            var lWrist=scorpion.GetComponentsInChildren<Transform>().First(j=>j.name.EndsWith(":LeftHand"));
            var elbow=scorpion.GetComponentsInChildren<Transform>().First(j=>j.name.EndsWith(":LeftForeArm"));
            var rotor=suit.Rotor;
            bool attachments=true;
            void CheckMounts(){
                attachments &= Vector3.Distance(wrist.position,scorpion.Muzzle)<.145f &&
                    Vector3.Distance(lWrist.position,rotor.position)<.002f &&
                    Vector3.Dot((lWrist.position-elbow.position).normalized,rotor.forward)>.998f;
            }
            Check(gait["Idle"]!=null && gait["Walk"]!=null && gait["Run"]!=null,"Scorpion locomotion clips");
            guardian.enabled=false;
            foreach(var speed in new[]{4.1f,1.75f,0f}){
                scorpion.Stride(speed);
                var untilPose=Time.time+.35f;
                while(Time.time<untilPose)yield return null;
                var expected=speed>3?"Run":speed>0?"Walk":"Idle";
                Check(gait.IsPlaying(expected),"Scorpion active motion "+expected);
                CheckMounts();
                Photo("boss-"+expected,centre+guardian.transform.TransformDirection(new Vector3(.96f,.18f,2.6f)),centre,46);
            }
            Check(rotor && rotor.GetComponent<MeshFilter>().sharedMesh.vertexCount>1500,"Scorpion helical cutter");
            var heading=guardian.transform.rotation;
            scorpion.Aiming=false;
            var settleUntil=Time.time+.3f;while(Time.time<settleUntil)yield return null;
            void BossPhoto(string label,Vector3 eye,float height,float fov=46){
                var target=guardian.transform.position+Vector3.up*height;
                Photo(label,target+heading*eye,target,fov);
            }
            BossPhoto("scorpion",new Vector3(-.38f,.09f,1.89f),.93f,55);
            BossPhoto("hangar-clear",new Vector3(-.42f,.71f,2.95f),1.24f,53);
            BossPhoto("boss-back",new Vector3(.38f,.20f,-1.30f),1.35f,46);
            BossPhoto("boss-mask",new Vector3(.26f,.061f,1.13f),1.57f,34);
            scorpion.Drill();
            var endStrike=Time.time+.32f;
            while(Time.time<endStrike){CheckMounts();yield return null;}
            BossPhoto("boss-drill",new Vector3(-2.16f,.3f,1.2f),1.19f,38);
            scorpion.Aiming=true;
            scorpion.Target=centre+heading*new Vector3(0,.45f,4);
            var endAim=Time.time+.48f;
            while(Time.time<endAim){CheckMounts();yield return null;}
            scorpion.Shoot();yield return null;
            BossPhoto("scorpion-cuff",new Vector3(1.21f,.28f,1.53f),1.35f,36);
            Check(attachments,"auger centre and axis, wrist emitter across gait, thrust and aim");
            guardian.enabled=true;
            guardian.Hit(8000);
            Check(guardian.Healing && guardian.Shield==1000,"Scorpion heal threshold");
            int requests=front.Pending;
            guardian.Hit(210);
            Check(front.Pending==requests+1 && front.Sentry(0).ActiveGun && !turret.ActiveGun,"healing reinforcements, surviving guns only");
            Check(guardian.Shield==790 && Get<CoastVitals>().State.guardianHealth==7000,"shield absorbs hit");
            float begin=Time.time;
            while(Time.time-begin<.53f)yield return null;
            Photo("recovery",centre+new Vector3(-1.35f,.2f,2.4f),centre);
            while(guardian.Healing && Time.time-begin<6)yield return null;
            Check(!guardian.Healing && Get<CoastVitals>().State.guardianHealth==9000,"Scorpion completes recovery");
            Check(front.Launched==2,"two drones launched");
            float unloadAt=Time.time+5;
            while(front.Unloaded<5 && Time.time<unloadAt)yield return null;
            Check(front.Unloaded==5,"unloaded soldiers "+front.Unloaded);
            guardian.Hit(9000);
            float fallen=Time.time+.96f;
            while(Time.time<fallen)yield return null;
            Check(Vector3.Dot(scorpion.transform.up,Vector3.up)<.2f,"Scorpion death animation");
            Check(bag.Count("ember")==before && Get<CoastVitals>().State.prizes.Any(x=>!x.kane && x.contents.Any(y=>y.itemId=="ember" && y.quantity==50)) && Get<CoastVitals>().State.guardianReturn>now,"Breach boss defeat, ember reward and cooldown");
            float incoming=10000-scripted.State.health;
            Check(incoming>0,"live fire in hangar, damage taken "+incoming);
            scripted.State.health=entryHealth;
            scripted.Damage(entryHealth+1);
            float revive=Time.time+1.5f;while(Time.time<revive)yield return null;
            Check((bag.transform.position-CoastWorld.Spawn).sqrMagnitude<9 && scripted.State.health==100,"player death returns to Mirskoy");
        }
    }
}
