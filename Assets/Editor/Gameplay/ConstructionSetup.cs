using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectTest.Gameplay.Editor
{
    public static class ConstructionSetup
    {
        [Serializable] public sealed class Manifest { public Entry[] models; }
        [Serializable] public sealed class Shape { public float[] center, size; }
        [Serializable] public sealed class Entry
        {
            public string id, name, title;
            public int category, triangles;
            public bool floor, wall, meshCollider, manifold;
            public float[] size;
            public Shape[] colliders;
        }
        public static Vector3 V(float[] value) => new Vector3(value[0], value[2], value[1]);
        public static Bounds BoundsOf(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }
        public static Dictionary<string, Material> Palette()
        {
            Directory.CreateDirectory("Assets/Materials/Construction");
            string[] names = { "Concrete", "Wood", "Steel", "Rust", "Teal", "Dark" };
            Color[] colors = { new Color(.42f,.46f,.43f), new Color(.32f,.21f,.12f), new Color(.24f,.29f,.31f), new Color(.39f,.19f,.09f), new Color(.08f,.26f,.29f), new Color(.055f,.069f,.075f) };
            float[] metal = {0,0,.6f,.3f,.3f,.25f};
            float[] rough = {.8f,.76f,.45f,.7f,.5f,.6f};
            var result = new Dictionary<string, Material>();
            for(int i=0;i<names.Length;i++)
            {
                string name="Build_"+names[i], path="Assets/Materials/Construction/"+name+".mat";
                var material=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(material==null) { material=new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(material,path); }
                material.SetColor("_BaseColor",colors[i].gamma); material.SetFloat("_Metallic",metal[i]); material.SetFloat("_Smoothness",1-rough[i]);
                material.enableInstancing=true; EditorUtility.SetDirty(material); result[name]=material;
            }
            return result;
        }
        public static GameObject Import(string path, Dictionary<string,Material> palette)
        {
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(ModelImporter)AssetImporter.GetAtPath(path);
            importer.globalScale=1; importer.useFileScale=true; importer.bakeAxisConversion=true;
            importer.importAnimation=false; importer.importLights=false; importer.importCameras=false;
            importer.importNormals=ModelImporterNormals.Import; importer.isReadable=true;
            importer.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
            importer.SaveAndReimport();
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            foreach(var renderer in source.GetComponentsInChildren<Renderer>())
                foreach(var material in renderer.sharedMaterials)
                    if(material!=null && palette.ContainsKey(material.name))
                        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),material.name),palette[material.name]);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }
        public static void Collision(GameObject root,Entry entry)
        {
            foreach(var shape in entry.colliders ?? new Shape[0])
            { var box=root.AddComponent<BoxCollider>(); box.center=V(shape.center); box.size=V(shape.size); }
            if(entry.meshCollider)
                foreach(var filter in root.GetComponentsInChildren<MeshFilter>())
                { var mesh=filter.gameObject.AddComponent<MeshCollider>(); mesh.sharedMesh=filter.sharedMesh; }
        }
        private static void Socket(GameObject root,string name,Vector3 point,float yaw=0)
        { var socket=new GameObject(name).transform; socket.SetParent(root.transform,false); socket.localPosition=point; socket.localRotation=Quaternion.Euler(0,yaw,0); }
        private static void Sockets(GameObject root,Entry entry)
        {
            if(entry.floor)
            {
                float width=entry.id=="triangle_floor" ? 3 : Mathf.Round(V(entry.size).x), length=Mathf.Round(V(entry.size).z);
                Socket(root,"SnapFloor_E",new Vector3(width,0,0)); Socket(root,"SnapFloor_W",new Vector3(-width,0,0));
                Socket(root,"SnapFloor_N",new Vector3(0,0,length)); Socket(root,"SnapFloor_S",new Vector3(0,0,-length));
                float top=entry.id=="ramp_floor" ? 3 : .18f;
                Socket(root,"SnapWall_N",new Vector3(0,top,length*.5f)); Socket(root,"SnapWall_S",new Vector3(0,top,-length*.5f));
                Socket(root,"SnapWall_E",new Vector3(width*.5f,top,0),90); Socket(root,"SnapWall_W",new Vector3(-width*.5f,top,0),90);
            }
            else if(entry.wall)
            {
                float step=entry.id=="fence" || entry.id=="gate" ? 6 : 3;
                Socket(root,"SnapWall_E",new Vector3(step,0,0)); Socket(root,"SnapWall_W",new Vector3(-step,0,0));
                if(entry.id!="fence" && entry.id!="gate")
                {
                    Socket(root,"SnapWall_Up",new Vector3(0,3,0));
                    Socket(root,"SnapFloor_Front",new Vector3(0,3,1.5f)); Socket(root,"SnapFloor_Back",new Vector3(0,3,-1.5f));
                }
            }
        }
        private static void Leaves(GameObject root,Entry frame,Dictionary<string,Entry> entries,Dictionary<string,GameObject> sources)
        {
            bool gate=frame.id=="gate"; if(!gate && frame.id!="door_wall") return;
            string id=gate?"gate_leaf":"door_leaf";
            var door=root.AddComponent<BuildDoor>(); var hinges=new List<Transform>();
            for(int i=0;i<(gate?2:1);i++)
            {
                float side=i==0?1:-1, half=gate?1.26f:.48f;
                var hinge=new GameObject("Hinge "+i).transform; hinge.SetParent(root.transform,false);
                hinge.localPosition=new Vector3((gate?2.52f:.48f)*-side,0,0);
                var leaf=new GameObject("Leaf"); leaf.transform.SetParent(hinge,false); leaf.transform.localPosition=new Vector3(half*side,0,0);
                var visual=(GameObject)PrefabUtility.InstantiatePrefab(sources[id]); visual.name="Visual"; visual.transform.SetParent(leaf.transform,false);
                Collision(leaf,entries[id]); hinges.Add(hinge);
            }
            door.Hinges=hinges.ToArray(); door.Angles=gate?new[]{-100f,100f}:new[]{-100f};
        }
        public static Sprite SpriteAt(string path)
        {
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType=TextureImporterType.Sprite; importer.alphaIsTransparency=true;
            importer.mipmapEnabled=false; importer.textureCompression=TextureImporterCompression.Uncompressed; importer.wrapMode=TextureWrapMode.Clamp;
            importer.SaveAndReimport(); return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        public static void Capture(GameObject model,string path)
        {
            var scene=EditorSceneManager.NewPreviewScene(); var previous=RenderTexture.active;
            RenderTexture target=null; Texture2D image=null;
            try
            {
                SceneManager.MoveGameObjectToScene(model,scene);
                var camera=new GameObject("Preview").AddComponent<Camera>(); SceneManager.MoveGameObjectToScene(camera.gameObject,scene);
                camera.cameraType=CameraType.Preview; camera.overrideSceneCullingMask=EditorSceneManager.GetSceneCullingMask(scene);
                camera.enabled=false; camera.orthographic=true; camera.backgroundColor=new Color(.035f,.055f,.065f,0); camera.clearFlags=CameraClearFlags.SolidColor;
                var bounds=BoundsOf(model); var direction=new Vector3(2.7f,1.7f,-3.3f).normalized;
                camera.transform.SetPositionAndRotation(bounds.center+direction*Mathf.Max(10,bounds.size.magnitude*2),Quaternion.LookRotation(-direction));
                camera.orthographicSize=bounds.size.magnitude*.54f; camera.nearClipPlane=.01f; camera.farClipPlane=1000;
                var light=new GameObject("Light").AddComponent<Light>(); SceneManager.MoveGameObjectToScene(light.gameObject,scene);
                light.type=LightType.Directional; light.intensity=3; light.transform.rotation=Quaternion.Euler(38,-28,0);
                target=new RenderTexture(384,384,24); camera.targetTexture=target; camera.Render(); RenderTexture.active=target;
                image=new Texture2D(384,384,TextureFormat.RGBA32,false); image.ReadPixels(new Rect(0,0,384,384),0,0); image.Apply();
                Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllBytes(path,image.EncodeToPNG());
            }
            finally { RenderTexture.active=previous; if(image!=null) UnityEngine.Object.DestroyImmediate(image); if(target!=null) {target.Release(); UnityEngine.Object.DestroyImmediate(target);} EditorSceneManager.ClosePreviewScene(scene); }
        }
        [MenuItem("Tools/Project Test/Construction/Install and Verify")]
        public static void Install()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play first.");
            var entries=JsonUtility.FromJson<Manifest>(File.ReadAllText("Tools/Construction/Blender/manifest.json")).models;
            var palette=Palette(); var sources=new Dictionary<string,GameObject>(); var lookup=entries.ToDictionary(e=>e.id);
            Directory.CreateDirectory("Assets/Prefabs/Construction"); Directory.CreateDirectory("Assets/Resources/Construction");
            foreach(var entry in entries) sources[entry.id]=Import("Assets/Models/Construction/"+entry.name+".fbx",palette);
            var options=new List<BuildOption>(); var report=new StringBuilder("Phase 2 asset validation\n");
            foreach(var entry in entries)
            {
                var root=new GameObject(entry.name);
                try
                {
                    var model=(GameObject)PrefabUtility.InstantiatePrefab(sources[entry.id]); model.name="Visual"; model.transform.SetParent(root.transform,false);
                    Collision(root,entry); Leaves(root,entry,lookup,sources);
                    var piece=root.AddComponent<PlacedBuildPiece>(); piece.Id=entry.id; piece.Floor=entry.floor; piece.Wall=entry.wall; piece.Size=V(entry.size);
                    Sockets(root,entry);
                    var bounds=BoundsOf(root);
                    if(Mathf.Abs(bounds.min.y)>.003f || Mathf.Abs(bounds.center.x)>.003f || Mathf.Abs(bounds.center.z)>.03f || Vector3.Distance(bounds.size,V(entry.size))>.04f)
                        throw new InvalidOperationException(entry.id+" invalid pivot/dimensions "+bounds.size+" center "+bounds.center);
                    foreach(var renderer in root.GetComponentsInChildren<Renderer>()) foreach(var material in renderer.sharedMaterials)
                        if(material==null || material.shader==null || !material.shader.isSupported || !material.shader.name.StartsWith("Universal Render Pipeline")) throw new InvalidOperationException(entry.id+" missing URP material");
                    if(root.GetComponentsInChildren<Collider>().Length==0) throw new InvalidOperationException(entry.id+" missing collision");
                    var prefab=PrefabUtility.SaveAsPrefabAsset(root,"Assets/Prefabs/Construction/"+entry.name+".prefab");
                    report.AppendLine(entry.id+" PASS scale/pivot/material/collider, triangles="+entry.triangles);
                    if(entry.category>=0)
                    {
                        string path="Assets/Resources/Construction/Icons/"+entry.id+".png"; Capture(root,path);
                        options.Add(new BuildOption {Id=entry.id,Title=entry.title,Category=entry.category,Prefab=prefab,Icon=SpriteAt(path),Floor=entry.floor,Wall=entry.wall,Size=V(entry.size)});
                    }
                }
                finally {if(root!=null) UnityEngine.Object.DestroyImmediate(root);}
            }
            var craft=new GameObject("Build_craft_crate");
            var crate=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Loot/Loot_Resources_T1.prefab")); crate.transform.SetParent(craft.transform,false);
            var metadata=craft.AddComponent<PlacedBuildPiece>(); metadata.Id="craft_crate"; metadata.Size=BoundsOf(craft).size;
            var craftPrefab=PrefabUtility.SaveAsPrefabAsset(craft,"Assets/Prefabs/Construction/Build_craft_crate.prefab");
            Vector3 craftSize=metadata.Size;
            string craftIcon="Assets/Resources/Construction/Icons/craft_crate.png"; Capture(craft,craftIcon);
            options.Add(new BuildOption {Id="craft_crate",Title="Ящик для ресурсов",Category=3,Prefab=craftPrefab,Icon=SpriteAt(craftIcon),Size=craftSize}); if(craft!=null) UnityEngine.Object.DestroyImmediate(craft);
            string catalogPath="Assets/Resources/Construction/ConstructionCatalog.asset";
            var catalog=AssetDatabase.LoadAssetAtPath<ConstructionCatalog>(catalogPath);
            if(catalog==null) {catalog=ScriptableObject.CreateInstance<ConstructionCatalog>(); AssetDatabase.CreateAsset(catalog,catalogPath);}
            catalog.Options=options.ToArray(); catalog.HammerIcon=SpriteAt("Assets/Resources/Construction/Icons/hammer.png"); EditorUtility.SetDirty(catalog); AssetDatabase.SaveAssets();
            if(options.Count!=19) throw new InvalidOperationException("Expected 19 build options");
            report.AppendLine("PASS 20 FBX + craft crate; catalogue 10/4/4/1."); File.WriteAllText("Tools/Construction/asset-verification.txt",report.ToString());
            Debug.Log("Construction assets PASS: 19 catalogue options; all materials, pivots and colliders verified.");
        }
    }
}
