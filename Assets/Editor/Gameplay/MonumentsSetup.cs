using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace ProjectTest.Gameplay.Editor
{
    public static class MonumentsSetup
    {
        private const string RootName="Island Monuments";
        private const string TerrainPath="Assets/World/Monuments/IslandTerrain_Monuments.asset";
        private static readonly Dictionary<string,GameObject> prefabs=new Dictionary<string,GameObject>();
        private static Dictionary<string,Material> palette;
        private static Terrain terrain;
        private static Transform root;
        private static readonly List<IslandMapMarker> markers=new List<IslandMapMarker>();
        private static readonly List<Rect> pads=new List<Rect>();
        private static Material Surface;
        private static void RequireEdit()
        { if(EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play first."); }

        [MenuItem("Tools/Project Test/Monuments/1 - Import Building Prefabs")]
        public static void Import()
        {
            RequireEdit(); Directory.CreateDirectory("Assets/Prefabs/Buildings");
            palette=ConstructionSetup.Palette();
            string[] names={"Snow","Yellow","Glass","Red"};
            Color[] colors={new Color(.72f,.79f,.78f),new Color(.75f,.43f,.06f),new Color(.075f,.18f,.21f),new Color(.45f,.065f,.035f)};
            for(int i=0;i<names.Length;i++)
            {
                string path="Assets/Materials/Construction/Build_"+names[i]+".mat";
                var material=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(material==null) {material=new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(material,path);}
                material.SetColor("_BaseColor",colors[i].gamma); material.SetFloat("_Metallic",i==0?0:.3f); material.SetFloat("_Smoothness",i==2?.8f:.3f);
                material.enableInstancing=true; EditorUtility.SetDirty(material); palette["Build_"+names[i]]=material;
            }
            var entries=JsonUtility.FromJson<ConstructionSetup.Manifest>(File.ReadAllText("Tools/Monuments/Blender/manifest.json")).models;
            var report=new StringBuilder("Phase 3 Blender-to-Unity verification\n");
            if(entries.Length!=15) throw new InvalidOperationException("Expected 15 building/component FBX files.");
            foreach(var entry in entries)
            {
                var source=ConstructionSetup.Import("Assets/Models/Buildings/"+entry.name+".fbx",palette);
                var model=new GameObject(entry.name);
                try
                {
                    var visual=(GameObject)PrefabUtility.InstantiatePrefab(source); visual.name="Visual"; visual.transform.SetParent(model.transform,false);
                    ConstructionSetup.Collision(model,entry); Bounds bounds=ConstructionSetup.BoundsOf(model);
                    if(Mathf.Abs(bounds.min.y)>.004f || Mathf.Abs(bounds.center.x)>.004f || Mathf.Abs(bounds.center.z)>.004f || Vector3.Distance(bounds.size,ConstructionSetup.V(entry.size))>.02f)
                        throw new InvalidOperationException(entry.id+" pivot/scale mismatch "+bounds);
                    foreach(var renderer in model.GetComponentsInChildren<Renderer>()) foreach(var material in renderer.sharedMaterials)
                        if(material==null || !material.shader.isSupported || !material.shader.name.StartsWith("Universal Render Pipeline")) throw new InvalidOperationException(entry.id+" bad URP material");
                    foreach(var filter in model.GetComponentsInChildren<MeshFilter>())
                        if(filter.sharedMesh.uv.Length!=filter.sharedMesh.vertexCount || filter.sharedMesh.normals.Length!=filter.sharedMesh.vertexCount) throw new InvalidOperationException(entry.id+" missing normals/UVs");
                    var prefab=PrefabUtility.SaveAsPrefabAsset(model,"Assets/Prefabs/Buildings/"+entry.name+".prefab");
                    AssetDatabase.SetLabels(prefab,new[]{"Monument","Metres","BottomPivot","StaticMeshCollision"});
                    report.AppendLine(entry.id+" PASS metres="+bounds.size.ToString("F3")+" bottom="+bounds.min.y.ToString("F4")+" URP/UVs/normals/static concave colliders");
                    ConstructionSetup.Capture(model,"Captures/Monuments/Models/"+entry.id+".png");
                }
                finally {if(model!=null) Object.DestroyImmediate(model);}
            }
            AssetDatabase.SaveAssets(); File.WriteAllText("Tools/Monuments/asset-verification.txt",report.ToString());
            Debug.Log("Monuments PASS: 15 original Blender FBX/prefabs validated.");
        }
        private static GameObject Spawn(string id,Transform parent,Vector3 position,float yaw=0)
        {
            if(!prefabs.ContainsKey(id)) prefabs[id]=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Buildings/Monument_"+id+".prefab");
            if(prefabs[id]==null) throw new InvalidOperationException("Missing building prefab "+id);
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefabs[id]); instance.transform.SetParent(parent,false);
            instance.transform.position=position; instance.transform.rotation=Quaternion.Euler(0,yaw,0); return instance;
        }
        private static GameObject Block(string name,Transform parent,Vector3 position,Vector3 size,Material material)
        {
            var block=GameObject.CreatePrimitive(PrimitiveType.Cube); block.name=name; block.transform.SetParent(parent,false);
            block.transform.position=position; block.transform.localScale=size; block.GetComponent<Renderer>().sharedMaterial=material; return block;
        }
        private static Transform Site(string id,string title,Vector2 centre,Vector2 size,Color color,bool pave=true)
        {
            float h=terrain.SampleHeight(new Vector3(centre.x,0,centre.y))+terrain.transform.position.y;
            if(h<33) throw new InvalidOperationException("Site is underwater: "+id);
            Flatten(centre,size,h);
            var site=new GameObject(id).transform; site.SetParent(root,false); site.position=new Vector3(centre.x,h+.08f,centre.y);
            if(pave) Block("Foundation apron",site,site.position-Vector3.up*.04f,new Vector3(size.x,.08f,size.y),Surface);
            markers.Add(new IslandMapMarker{Id=id,Title=title,Position=site.position,Color=color}); return site;
        }
        private static void Flatten(Vector2 centre,Vector2 size,float worldHeight)
        {
            var data=terrain.terrainData; Vector3 origin=terrain.transform.position; int res=data.heightmapResolution;
            Rect pad=new Rect(centre-size*.5f,size); pads.Add(pad); const float feather=12;
            int x0=Mathf.Clamp(Mathf.FloorToInt((pad.xMin-feather-origin.x)/data.size.x*(res-1)),0,res-1);
            int z0=Mathf.Clamp(Mathf.FloorToInt((pad.yMin-feather-origin.z)/data.size.z*(res-1)),0,res-1);
            int x1=Mathf.Clamp(Mathf.CeilToInt((pad.xMax+feather-origin.x)/data.size.x*(res-1)),0,res-1);
            int z1=Mathf.Clamp(Mathf.CeilToInt((pad.yMax+feather-origin.z)/data.size.z*(res-1)),0,res-1);
            float[,] heights=data.GetHeights(x0,z0,x1-x0+1,z1-z0+1); float target=(worldHeight-origin.y)/data.size.y;
            for(int z=0;z<heights.GetLength(0);z++) for(int x=0;x<heights.GetLength(1);x++)
            {
                float wx=origin.x+(x+x0)/(float)(res-1)*data.size.x,wz=origin.z+(z+z0)/(float)(res-1)*data.size.z;
                float dx=Mathf.Max(pad.xMin-wx,0,wx-pad.xMax), dz=Mathf.Max(pad.yMin-wz,0,wz-pad.yMax);
                float blend=1-Mathf.SmoothStep(0,1,Mathf.Clamp01(Mathf.Sqrt(dx*dx+dz*dz)/feather)); heights[z,x]=Mathf.Lerp(heights[z,x],target,blend);
            }
            data.SetHeights(x0,z0,heights);
            int detail=data.detailResolution;
            int dx0=Mathf.Clamp(Mathf.FloorToInt((pad.xMin-origin.x)/data.size.x*detail),0,detail-1), dz0=Mathf.Clamp(Mathf.FloorToInt((pad.yMin-origin.z)/data.size.z*detail),0,detail-1);
            int dx1=Mathf.Clamp(Mathf.CeilToInt((pad.xMax-origin.x)/data.size.x*detail),0,detail), dz1=Mathf.Clamp(Mathf.CeilToInt((pad.yMax-origin.z)/data.size.z*detail),0,detail);
            for(int layer=0;layer<data.detailPrototypes.Length;layer++) if(dx1>dx0 && dz1>dz0) data.SetDetailLayer(dx0,dz0,layer,new int[dz1-dz0,dx1-dx0]);
        }
        private static void Place(Transform site,string id,float x,float z,float yaw=0) => Spawn(id,site,site.position+new Vector3(x,0,z),yaw);
        private static void Town(Transform site,bool large)
        {
            for(int row=0;row<2;row++) for(int column=0;column<3;column++) Place(site,large?"Apartment":"Cottage",(column-1)*22,(row==0?-1:1)*22,row==0?0:180);
            Block("Street",site,site.position+Vector3.up*.03f,new Vector3(76,.06f,8),palette["Build_Dark"]);
        }
        [MenuItem("Tools/Project Test/Monuments/2 - Place Sites and Bake Map")]
        public static void PlaceSites()
        {
            RequireEdit(); EditorSceneManager.SaveOpenScenes();
            var scene=SceneManager.GetActiveScene(); if(scene.path!="Assets/Scenes/SampleScene.unity") scene=EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
            Directory.CreateDirectory("Tools/Monuments/OriginalAssets"); Directory.CreateDirectory("Assets/World/Monuments");
            string backup="Tools/Monuments/OriginalAssets/SampleScene.before-monuments.unity.txt"; if(!File.Exists(backup)) File.Copy(scene.path,backup);
            terrain=Terrain.activeTerrain; if(terrain==null) throw new InvalidOperationException("Gameplay terrain is missing");
            if(AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainPath)==null)
            {
                string sourcePath=AssetDatabase.GetAssetPath(terrain.terrainData);
                if(!AssetDatabase.CopyAsset(sourcePath,TerrainPath)) throw new InvalidOperationException("Could not copy terrain including its native texture assets.");
            }
            terrain.terrainData=AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainPath); terrain.GetComponent<TerrainCollider>().terrainData=terrain.terrainData;
            var old=scene.GetRootGameObjects().FirstOrDefault(go=>go.name==RootName); if(old!=null) Object.DestroyImmediate(old);
            root=new GameObject(RootName).transform; palette=ConstructionSetup.Palette();
            foreach(string name in new[]{"Snow","Yellow","Glass","Red"}) palette["Build_"+name]=AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Construction/Build_"+name+".mat");
            Surface=palette["Build_Concrete"]; markers.Clear(); pads.Clear();
            var north=Site("north_station","Северная станция",new Vector2(100,365),new Vector2(64,48),new Color(.89f,.82f,.39f),false);
            Place(north,"SnowLab",-15,0); Place(north,"SnowLab",15,0,180);
            var airport=Site("airfield","Аэродром",new Vector2(0,60),new Vector2(450,130),new Color(.91f,.26f,.19f));
            Place(airport,"Runway",0,-10); for(int i=-1;i<=1;i++) Place(airport,"Hangar",i*48,45); Place(airport,"ControlTower",110,45);
            var settlement=Site("settlement","Прибрежный город",new Vector2(565,235),new Vector2(84,80),new Color(.91f,.84f,.43f)); Town(settlement,true);
            var harbor=Site("harbor","Порт",new Vector2(651,148),new Vector2(30,48),new Color(.92f,.55f,.30f)); Place(harbor,"Warehouse",0,0,90);
            Vector3 pier=new Vector3(690,32-18.7f+1.4f,148); Spawn("Dock",harbor,pier); Spawn("HarborCrane",harbor,pier+new Vector3(4,19.1f,0),90);
            Vector3 a=harbor.position+new Vector3(12,0,0), b=pier+new Vector3(-20,19.1f,0); Vector3 direction=b-a;
            var gangway=Block("Pier gangway",harbor,(a+b)*.5f,new Vector3(3,.24f,direction.magnitude),palette["Build_Steel"]); gangway.transform.rotation=Quaternion.LookRotation(direction.normalized,Vector3.up);
            var power=Site("power_station","Электростанция",new Vector2(700,-385),new Vector2(100,76),new Color(.92f,.55f,.30f));
            Place(power,"Generator",-25,-18); for(int i=0;i<3;i++) Place(power,"CoolingTower",-24+i*24,17); Place(power,"WaterTank",25,-20);
            var village=Site("village","Южный посёлок",new Vector2(150,-300),new Vector2(84,76),new Color(.39f,.80f,.42f)); Town(village,false);
            var sawmill=Site("sawmill","Лесопилка",new Vector2(-475,200),new Vector2(64,56),new Color(.83f,.78f,.33f)); Place(sawmill,"Sawmill",-14,0); Place(sawmill,"Warehouse",16,0,90);
            var quarry=Site("quarry","Карьер",new Vector2(-640,-325),new Vector2(76,70),new Color(.39f,.80f,.42f),false); Place(quarry,"QuarryRig",-8,4); Place(quarry,"Warehouse",23,14,90);
            for(int i=0;i<6;i++) {float angle=i*60*Mathf.Deg2Rad; Block("Aggregate stockpile",quarry,quarry.position+new Vector3(Mathf.Cos(angle)*27,1.2f,Mathf.Sin(angle)*25),new Vector3(8,2.4f,7),Surface);}
            var industry=Site("industrial","Промзона",new Vector2(-450,-170),new Vector2(78,68),new Color(.39f,.80f,.42f)); Place(industry,"Warehouse",-19,0,90); Place(industry,"Generator",15,-14);
            for(int i=0;i<3;i++) Place(industry,"WaterTank",i*12-10,20);
            var forest=Site("forest_post","Лесной пост",new Vector2(-775,0),new Vector2(44,34),new Color(.39f,.80f,.42f),false); Place(forest,"RadioOutpost",0,0);
            var data=terrain.terrainData; int treeCount=data.treeInstanceCount;
            data.SetTreeInstances(data.treeInstances.Where(tree=>!pads.Any(p=>p.Contains(new Vector2(terrain.transform.position.x+tree.position.x*data.size.x,terrain.transform.position.z+tree.position.z*data.size.z)))).ToArray(),false);
            var rocks=GameObject.Find("Natural rock outcrops"); if(rocks!=null) foreach(Transform rock in rocks.transform)
                if(pads.Any(p=>p.Contains(new Vector2(rock.position.x,rock.position.z)))) rock.gameObject.SetActive(false);
            terrain.Flush(); EditorUtility.SetDirty(data); Physics.SyncTransforms();
            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            BakeMap(); VerifyScene();
            Debug.Log("Phase 3: 10 sites placed, "+(treeCount-data.treeInstanceCount)+" trees cleared locally; map baked. Original terrain retained.");
        }
        [MenuItem("Tools/Project Test/Monuments/3 - Rebake Overview Map")]
        public static void BakeMap()
        {
            RequireEdit(); terrain=Terrain.activeTerrain; root=GameObject.Find(RootName).transform;
            string folder="Assets/Resources/IslandMap"; Directory.CreateDirectory(folder);
            var camera=new GameObject("Temporary map bake camera").AddComponent<Camera>(); RenderTexture target=null; Texture2D image=null; var previous=RenderTexture.active; bool fog=RenderSettings.fog;
            try
            {
                camera.enabled=false; camera.cameraType=CameraType.Game;
                var size=terrain.terrainData.size; camera.orthographic=true; camera.orthographicSize=size.z*.5f; camera.aspect=size.x/size.z;
                camera.transform.position=terrain.transform.position+new Vector3(size.x*.5f,1000,size.z*.5f); camera.transform.rotation=Quaternion.Euler(90,0,0);
                camera.nearClipPlane=1; camera.farClipPlane=1500; camera.clearFlags=CameraClearFlags.SolidColor; camera.backgroundColor=new Color(.035f,.09f,.115f); RenderSettings.fog=false;
                target=new RenderTexture(2048,1152,24); camera.targetTexture=target; camera.Render(); RenderTexture.active=target;
                image=new Texture2D(2048,1152,TextureFormat.RGB24,false); image.ReadPixels(new Rect(0,0,2048,1152),0,0); image.Apply();
                File.WriteAllBytes(folder+"/island-overview.png",image.EncodeToPNG()); Directory.CreateDirectory("Captures/Monuments"); File.WriteAllBytes("Captures/Monuments/island-overview.png",image.EncodeToPNG());
            }
            finally {RenderSettings.fog=fog; RenderTexture.active=previous; if(image!=null) Object.DestroyImmediate(image); if(target!=null){target.Release();Object.DestroyImmediate(target);} Object.DestroyImmediate(camera.gameObject);}
            AssetDatabase.ImportAsset(folder+"/island-overview.png",ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(folder+"/island-overview.png"); importer.maxTextureSize=2048; importer.mipmapEnabled=false; importer.wrapMode=TextureWrapMode.Clamp; importer.textureCompression=TextureImporterCompression.CompressedHQ; importer.SaveAndReimport();
            string path=folder+"/IslandMapData.asset"; var map=AssetDatabase.LoadAssetAtPath<IslandMapData>(path);
            if(map==null){map=ScriptableObject.CreateInstance<IslandMapData>();AssetDatabase.CreateAsset(map,path);}
            map.MapTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(folder+"/island-overview.png"); map.PlayerArrow=ConstructionSetup.SpriteAt(folder+"/player.png"); map.MarkerDot=ConstructionSetup.SpriteAt(folder+"/marker.png");
            map.Origin=new Vector2(terrain.transform.position.x,terrain.transform.position.z); map.Size=new Vector2(terrain.terrainData.size.x,terrain.terrainData.size.z);
            if(markers.Count==10) map.Markers=markers.ToArray(); else foreach(var marker in map.Markers) {var site=root.Find(marker.Id);if(site!=null) marker.Position=site.position;}
            EditorUtility.SetDirty(map);AssetDatabase.SaveAssets();
        }
        [MenuItem("Tools/Project Test/Monuments/4 - Verify Scene")]
        public static void VerifyScene()
        {
            RequireEdit(); var siteRoot=GameObject.Find(RootName); var map=AssetDatabase.LoadAssetAtPath<IslandMapData>("Assets/Resources/IslandMap/IslandMapData.asset");
            if(siteRoot==null || map==null || map.Markers.Length!=10 || siteRoot.transform.childCount!=10) throw new InvalidOperationException("Expected 10 sites and map markers");
            var report=new StringBuilder("Phase 3 scene validation\n"); int buildings=0;
            foreach(var marker in map.Markers)
            {
                var site=siteRoot.transform.Find(marker.Id); if(site==null || Vector3.Distance(site.position,marker.Position)>.01f) throw new InvalidOperationException("Marker mismatch "+marker.Id);
                if(site.GetComponentsInChildren<Collider>().Length==0) throw new InvalidOperationException("Missing colliders "+marker.Id);
                foreach(var renderer in site.GetComponentsInChildren<Renderer>()) foreach(var material in renderer.sharedMaterials)
                    if(material==null || !material.shader.isSupported) throw new InvalidOperationException("Missing material in "+marker.Id);
                int count=site.Cast<Transform>().Count(t=>t.name.StartsWith("Monument_")); buildings+=count;
                report.AppendLine(marker.Id+" PASS "+site.position.ToString("F2")+" buildings="+count+" marker/material/collider=OK");
            }
            report.AppendLine("PASS 10 sites; "+buildings+" building instances; map "+map.Size+" origin "+map.Origin); File.WriteAllText("Tools/Monuments/scene-verification.txt",report.ToString());
        }
    }
}
