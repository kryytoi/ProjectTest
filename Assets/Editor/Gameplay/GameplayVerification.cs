using System;
using System.IO;
using System.Reflection;
using ProjectTest.Menu;
using ProjectTest.Mobile;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectTest.Gameplay.Editor
{
    /// <summary>Editor-only local checks; preserves the user's inventory while testing.</summary>
    [InitializeOnLoad]
    public static class GameplayVerification
    {
        private const string Request="Tools/Gameplay/editor-request.txt";
        private static double nextCheck;
        private static int stage;
        private static double deadline;
        private static PlayerInventory bag;
        private static PlayerCombat combat;
        private static GameplayHud hud;
        private static string originalSave;
        private static bool hadSave;
        private static HarvestableTree tree;
        private static int woodBefore;
        private static int errors;
        private static string originalScene;
        private static Vector3 spawnPosition;
        private static int chops;

        static GameplayVerification()
        {
            EditorApplication.update+=Update;
            EditorApplication.playModeStateChanged+=PlayChanged;
        }
        private static void PlayChanged(PlayModeStateChange state)
        {
            if(state==PlayModeStateChange.EnteredPlayMode && SessionState.GetBool("Survival.Verifying",false))
            {
                originalSave=SessionState.GetString("Survival.InventoryBackup",""); hadSave=SessionState.GetBool("Survival.HadInventory",false);
                originalScene=SessionState.GetString("Survival.Scene",""); errors=0;
                Application.runInBackground=true;
                try { SetCaptureResolution(); } catch(Exception ex) { Debug.LogWarning("Fixed screenshot resolution unavailable: "+ex.Message); }
                Application.logMessageReceived+=Log; stage=1; deadline=Time.time+2;
            }
            if(state==PlayModeStateChange.EnteredEditMode && SessionState.GetBool("Survival.Verifying",false))
            {
                Application.logMessageReceived-=Log;
                // PlayerInventory.OnDestroy has finished saving before restoring the backup.
                if(SessionState.GetBool("Survival.HadInventory",false)) PlayerPrefs.SetString(PlayerInventory.SaveKey,SessionState.GetString("Survival.InventoryBackup",""));
                else PlayerPrefs.DeleteKey(PlayerInventory.SaveKey);
                PlayerPrefs.Save(); SessionState.SetBool("Survival.Verifying",false);
                string scene=SessionState.GetString("Survival.Scene","");
                if(!string.IsNullOrEmpty(scene) && scene!=SceneManager.GetActiveScene().path) EditorSceneManager.OpenScene(scene);
                var viewType=typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView");
                EditorWindow view=EditorWindow.GetWindow(viewType);
                int previousSize=SessionState.GetInt("Survival.PreviousGameViewSize",-1);
                if(previousSize>=0) viewType.GetProperty("selectedSizeIndex",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).SetValue(view,previousSize);
                if(SessionState.GetBool("Survival.Batch",false))
                {
                    SessionState.SetBool("Survival.Batch",false);
                    EditorApplication.Exit(File.ReadAllText("Tools/Gameplay/editor-result.txt").Trim()=="VERIFY_OK" ? 0 : 1);
                }
            }
        }
        private static void Log(string message,string stack,LogType type) { if(type==LogType.Error || type==LogType.Exception || type==LogType.Assert) errors++; }
        [MenuItem("Tools/Project Test/Gameplay/Verify Survival Gameplay")]
        public static void Verify()
        {
            if(EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before verification.");
            Directory.CreateDirectory("Captures/Gameplay");
            SessionState.SetBool("Survival.Verifying",true);
            SessionState.SetBool("Survival.HadInventory",PlayerPrefs.HasKey(PlayerInventory.SaveKey));
            SessionState.SetString("Survival.InventoryBackup",PlayerPrefs.GetString(PlayerInventory.SaveKey,""));
            SessionState.SetString("Survival.Scene",SceneManager.GetActiveScene().path);
            EditorSceneManager.SaveOpenScenes();
            EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
            PlayerPrefs.DeleteKey(PlayerInventory.SaveKey);
            EditorApplication.isPlaying=true;
        }
        public static void BatchVerify()
        {
            try { SurvivalSetup.Setup(); SessionState.SetBool("Survival.Batch",true); Verify(); }
            catch(Exception ex) { File.WriteAllText("Tools/Gameplay/editor-result.txt",ex.ToString()); EditorApplication.Exit(1); }
        }
        private static void SetCaptureResolution()
        {
            var editorAssembly=typeof(UnityEditor.Editor).Assembly;
            Type viewType=editorAssembly.GetType("UnityEditor.GameView");
            EditorWindow view=EditorWindow.GetWindow(viewType); view.Show();
            var selectedProperty=viewType.GetProperty("selectedSizeIndex",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance);
            SessionState.SetInt("Survival.PreviousGameViewSize",(int)selectedProperty.GetValue(view));
            // Choose a fixed render resolution, independent of the editor panel dimensions.
            Type sizesType=editorAssembly.GetType("UnityEditor.GameViewSizes");
            Type singleton=typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
            object sizes=singleton.GetProperty("instance",BindingFlags.Public|BindingFlags.Static).GetValue(null);
            var groupMethod=sizesType.GetMethod("GetGroup");
            object group=groupMethod.Invoke(sizes,new object[]{Enum.ToObject(groupMethod.GetParameters()[0].ParameterType,0)});
            string[] names=(string[])group.GetType().GetMethod("GetDisplayTexts").Invoke(group,null);
            for(int i=0;i<names.Length;i++) if(names[i].Contains("Survival QA")) { selectedProperty.SetValue(view,i); return; }
            Type sizeType=editorAssembly.GetType("UnityEditor.GameViewSize");
            Type kindType=editorAssembly.GetType("UnityEditor.GameViewSizeType");
            object fixedKind=Enum.Parse(kindType,"FixedResolution");
            object size=Activator.CreateInstance(sizeType,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,new object[]{fixedKind,1280,720,"Survival QA"},null);
            group.GetType().GetMethod("AddCustomSize").Invoke(group,new[]{size});
            int total=(int)group.GetType().GetMethod("GetTotalCount").Invoke(group,null);
            selectedProperty.SetValue(view,total-1);
        }
        private static void Check(bool result,string message)
        {
            if(!result) throw new InvalidOperationException("Gameplay check failed: "+message);
            File.AppendAllText("Captures/Gameplay/verification.txt","PASS: "+message+Environment.NewLine);
        }
        private static void Update()
        {
            if(EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if(EditorApplication.timeSinceStartup>=nextCheck)
            {
                nextCheck=EditorApplication.timeSinceStartup+.4;
                if(File.Exists(Request))
                {
                    string command=File.ReadAllText(Request).Trim(); File.Delete(Request);
                    try
                    {
                        if(command=="setup") { SurvivalSetup.Setup(); File.WriteAllText("Tools/Gameplay/editor-result.txt","SETUP_OK"); }
                        else if(command=="verify") { File.WriteAllText("Captures/Gameplay/verification.txt",""); Verify(); }
                        else if(command=="stop") EditorApplication.isPlaying=false;
                    }
                    catch(Exception ex) { File.WriteAllText("Tools/Gameplay/editor-result.txt",ex.ToString()); Debug.LogException(ex); }
                }
            }
            if(stage==0 || !EditorApplication.isPlaying || Time.time<deadline) return;
            try { RunStage(); }
            catch(Exception ex)
            {
                File.AppendAllText("Captures/Gameplay/verification.txt","FAIL: "+ex+Environment.NewLine);
                File.WriteAllText("Tools/Gameplay/editor-result.txt","VERIFY_FAILED"); stage=0; EditorApplication.isPlaying=false;
            }
        }
        private static void Wait(int next,float seconds) { stage=next; deadline=Time.time+seconds; }
        private static void RunStage()
        {
            if(stage==1)
            {
                bag=UnityEngine.Object.FindAnyObjectByType<PlayerInventory>(); combat=UnityEngine.Object.FindAnyObjectByType<PlayerCombat>(); hud=UnityEngine.Object.FindAnyObjectByType<GameplayHud>();
                Check(bag!=null && combat!=null && hud!=null,"scene starts with inventory, combat and HUD");
                spawnPosition=bag.transform.position;
                var originalTerrain=AssetDatabase.LoadAssetAtPath<TerrainData>("Assets/World/Island/Terrain/IslandTerrain.asset");
                int activeTrees=Terrain.activeTerrain.terrainData.treeInstanceCount;
                Check(originalTerrain!=null && originalTerrain.treeInstanceCount==3760 && activeTrees<=3760 && activeTrees>3000,
                    "original island retains 3760 trees; gameplay terrain supports local monument clearing");
                int weapons=0; foreach(var item in ItemCatalog.All) if(item.Kind==ItemKind.Weapon) weapons++;
                Check(weapons==11,"all 11 weapons exist");
                foreach(var item in ItemCatalog.All)
                {
                    Check(Resources.Load<Texture2D>("Survival/Icons/"+item.Id)!=null,"icon: "+item.Name);
                    Check(Resources.Load<GameObject>("Survival/Models/"+item.Id)!=null,"3D model: "+item.Name);
                }
                foreach(var item in ItemCatalog.All) if(item.Kind==ItemKind.Weapon) Check(bag.TryAdd(item.Id,1),"admin grant: "+item.Name);
                Check(bag.TryAdd("ammo9",120) && bag.TryAdd("ammo556",120) && bag.TryAdd("ammo12",120),"three ammunition stacks");
                Check(bag.TryAdd("wood",25) && bag.TryAdd("wood",25) && bag.Count("wood")==50,"wood stacks correctly");
                foreach(var id in new[]{"leather_helmet", "iron_chest", "steel_legs"})
                    Check(bag.TryAdd(id,1) && bag.Equip(bag.Entries[bag.Entries.Count-1].uid),"equip: "+id);
                Check(Mathf.Approximately(bag.ProtectionFor(ArmorSlot.Helmet),.15f) &&
                      Mathf.Approximately(bag.ProtectionFor(ArmorSlot.Chestplate),.35f) &&
                      Mathf.Approximately(bag.ProtectionFor(ArmorSlot.LegArmor),.4f) &&
                      bag.ProtectionFor(ArmorSlot.None)==0,"independent protection by hit zone");
                foreach(var entry in bag.Entries) if(entry.itemId=="mp7") { bag.Equip(entry.uid); break; }
                combat.StartReload(); Wait(2,2.5f);
            }
            else if(stage==2)
            {
                Check(bag.Equipped.loaded==40 && bag.Count("ammo9")==80,"reload transfers matching ammo into magazine");
                combat.Attack(); Check(bag.Equipped.loaded==39,"firing spends one loaded cartridge");
                foreach(var entry in bag.Entries) if(entry.itemId=="m4a1") { bag.Equip(entry.uid); break; }
                combat.StartReload();
                foreach(var entry in bag.Entries) if(entry.itemId=="axe") { bag.Equip(entry.uid); break; }
                Wait(3,.5f);
            }
            else if(stage==3)
            {
                Check(!combat.Reloading && bag.Count("ammo556")==120,"switching weapons cancels reload without consuming ammo");
                foreach(var entry in bag.Entries) if(entry.itemId=="m4a1") { bag.Equip(entry.uid); break; }
                combat.StartReload(); Wait(30,2.5f);
            }
            else if(stage==30)
            {
                Check(bag.Equipped.loaded==30 && bag.Count("ammo556")==90 && bag.Count("ammo9")==80,"5.56 reload consumes only rifle ammunition");
                foreach(var entry in bag.Entries) if(entry.itemId=="barret") { bag.Equip(entry.uid); break; }
                combat.StartReload(); Wait(31,3.5f);
            }
            else if(stage==31)
            {
                Check(bag.Equipped.loaded==10 && bag.Count("ammo12")==110,"Barret loads the requested 12-gauge ammunition");
                foreach(var entry in bag.Entries) if(entry.itemId=="axe") { bag.Equip(entry.uid); break; }
                var system=UnityEngine.Object.FindAnyObjectByType<TreeHarvestSystem>();
                var terrain=Terrain.activeTerrain; int found=-1; Vector3 approach=Vector3.zero;
                foreach(var instance in terrain.terrainData.treeInstances)
                {
                    Vector3 position=terrain.transform.position+Vector3.Scale(instance.position,terrain.terrainData.size);
                    if(Vector3.Distance(position,spawnPosition)>120) continue;
                    approach=position-new Vector3(0,0,2.1f); approach.y=terrain.SampleHeight(approach)+.12f;
                    if(system.Find(approach,Vector3.forward,3.2f,out found,out _)) break;
                }
                Check(found>=0,"reachable harvest tree near spawn");
                var cc=bag.GetComponent<CharacterController>(); cc.enabled=false; bag.transform.position=approach; cc.enabled=true;
                tree=system.Activate(found); woodBefore=bag.Count("wood"); chops=0;
                combat.Attack(); Wait(32,.4f);
            }
            else if(stage==32)
            {
                Check(tree.Health==75 && !tree.Fallen,"attack button plays axe swing and damages tree");
                ScreenCapture.CaptureScreenshot("Captures/Gameplay/chopping.png"); Wait(4,.45f);
            }
            else if(stage==4)
            {
                combat.Attack(); chops++; Wait(33,.4f);
            }
            else if(stage==33)
            {
                if(chops<3) { Wait(4,.45f); return; }
                Check(tree.Fallen,"four axe hits start tree falling"); Wait(5,1.5f);
            }
            else if(stage==5)
            {
                Check(bag.Count("wood")==woodBefore+25,"fallen tree awards 25 wood");
                Check(ItemCatalog.Get(LootContainer.Roll(LootRoom.Yellow,.5f,0)).Rarity==ItemRarity.Purple && ItemCatalog.Get(LootContainer.Roll(LootRoom.Red,.5f,2)).Rarity==ItemRarity.Purple,"purple weapons drop from both rooms");
                Check(ItemCatalog.Get(LootContainer.Roll(LootRoom.Red,.01f,0)).Rarity==ItemRarity.Red,"red weapons use rare loot roll");
                var pickup=WorldPickup.Spawn("ammo9",12,bag.transform.position); int ammo=bag.Count("ammo9");
                Check(pickup.Take(bag) && bag.Count("ammo9")==ammo+12,"physical ammunition pickup enters inventory");
                hud.OpenInventory(); Check(MobilePlayerController.UIBlocked,"inventory blocks movement and firing");
                var inventoryPanel=hud.GetComponentInChildren<Canvas>().transform.Find("Safe area/Inventory panel");
                inventoryPanel.Find("Backpack grid/Slot 3/Select").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                // Choosing MP7 through its card and dropping it exercises the actual inventory UI.
                foreach(var button in hud.GetComponentsInChildren<UnityEngine.UI.Button>())
                    if(button.name=="Drop") { button.onClick.Invoke(); break; }
                WorldPickup dropped=null;
                foreach(var candidate in UnityEngine.Object.FindObjectsByType<WorldPickup>()) if(candidate.ItemId=="mp7") { dropped=candidate; break; }
                Check(dropped!=null && dropped.Loaded==39 && bag.Count("mp7")==0,"inventory drop preserves the weapon magazine");
                Check(dropped.Take(bag),"dropped weapon can be picked up again");
                var recovered=System.Linq.Enumerable.First(bag.Entries,e=>e.itemId=="mp7");
                Check(recovered.loaded==39,"recovered weapon retains its loaded cartridges");
                int lines=0; foreach(var rect in hud.GetComponentsInChildren<RectTransform>()) if(rect.name=="Rarity line") lines++;
                Check(lines>=11,"rarity lines appear below weapon icons");
                Wait(6,.5f);
            }
            else if(stage==6)
            {
                ScreenCapture.CaptureScreenshot("Captures/Gameplay/inventory.png"); Wait(7,.5f);
            }
            else if(stage==7)
            {
                hud.OpenAdmin(); Wait(8,.5f);
            }
            else if(stage==8)
            {
                var grant=hud.GetComponentInChildren<Canvas>().transform.Find("Safe area/Admin panel/Admin supplies/ammo12/Grant ammo12").GetComponent<UnityEngine.UI.Button>();
                int before=bag.Count("ammo12"); grant.onClick.Invoke();
                Check(bag.Count("ammo12")==before+120,"admin ammo button grants 120 physical inventory rounds");
                ScreenCapture.CaptureScreenshot("Captures/Gameplay/admin-panel.png"); Wait(9,.5f);
            }
            else if(stage==9)
            {
                hud.Close(); Check(!MobilePlayerController.UIBlocked,"closing panels restores gameplay controls");
                var cc=bag.GetComponent<CharacterController>(); cc.enabled=false; bag.transform.position=spawnPosition; cc.enabled=true;
                foreach(var entry in bag.Entries) if(entry.itemId=="arx") { bag.Equip(entry.uid); break; }
                var keep=new System.Collections.Generic.HashSet<string>(); foreach(var entry in bag.Entries) keep.Add(entry.uid);
                while(bag.Entries.Count<PlayerInventory.Capacity) Check(bag.TryAdd("leather_helmet",1),"fill remaining inventory slot");
                Check(!bag.TryAdd("arx",1) && bag.TryAdd("wood",1),"full backpack rejects weapons but accepts an existing resource stack");
                var extras=new System.Collections.Generic.List<string>(); foreach(var entry in bag.Entries) if(!keep.Contains(entry.uid)) extras.Add(entry.uid);
                foreach(string uid in extras) bag.RemoveEntry(uid);
                bag.Save(); var saved=JsonUtility.FromJson<InventorySave>(PlayerPrefs.GetString(PlayerInventory.SaveKey));
                Check(saved.entries.Count==bag.Entries.Count,"inventory serializes items and equipment");
                Check(errors==0,"no Unity errors during runtime verification");
                Wait(34,.4f);
            }
            else if(stage==34)
            {
                ScreenCapture.CaptureScreenshot("Captures/Gameplay/gameplay.png"); Wait(10,.5f);
            }
            else if(stage==10)
            {
                File.WriteAllText("Tools/Gameplay/editor-result.txt","VERIFY_OK"); stage=0; EditorApplication.isPlaying=false;
            }
        }
    }
}
