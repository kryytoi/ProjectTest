using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectTest.Gameplay.Editor
{
    public static class SurvivalSetup
    {
        private const string Folder="Assets/Resources/Survival";
        [Serializable] private class TreeRecipe { public float u,v,y,width,height,rotation; public int prototype; }
        [Serializable] private class MapRecipe { public TreeRecipe[] trees; }

        [MenuItem("Tools/Project Test/Gameplay/Setup Survival Items and Trees")]
        public static void Setup()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play before setup.");
            Directory.CreateDirectory(Folder+"/Icons"); Directory.CreateDirectory(Folder+"/Models"); Directory.CreateDirectory(Folder+"/Materials");
            Directory.CreateDirectory("Captures/Gameplay");
            AssetDatabase.Refresh();
            foreach(var item in ItemCatalog.All) BakeItem(item);
            var terrain=AssetDatabase.LoadAssetAtPath<TerrainData>("Assets/World/Island/Terrain/IslandTerrain.asset");
            if(terrain!=null)
            {
                Directory.CreateDirectory("Tools/Gameplay/OriginalAssets");
                string backup="Tools/Gameplay/OriginalAssets/IslandTerrain.before-survival.asset.txt";
                if(!File.Exists(backup)) File.Copy("Assets/World/Island/Terrain/IslandTerrain.asset",backup);
                var recipe=JsonUtility.FromJson<MapRecipe>(File.ReadAllText("Tools/World/Baked/island.json"));
                var instances=new TreeInstance[recipe.trees.Length];
                for(int i=0;i<instances.Length;i++)
                {
                    var tree=recipe.trees[i];
                    instances[i]=new TreeInstance { position=new Vector3(tree.u,tree.y,tree.v),widthScale=tree.width,heightScale=tree.height,
                        rotation=tree.rotation,prototypeIndex=tree.prototype,color=Color.white,lightmapColor=Color.white };
                }
                terrain.SetTreeInstances(instances,true); EditorUtility.SetDirty(terrain);
            }
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            Debug.Log("Survival setup complete: 11 weapon models, 3 ammunition types, axe, wood, armour, and "+(terrain!=null ? terrain.treeInstanceCount : 0)+" trees.");
        }
        private static void BakeItem(ItemDefinition item)
        {
            GameObject model=ItemModelFactory.Build(item.Id);
            model.transform.position=new Vector3(0,3000,0);
            foreach(var renderer in model.GetComponentsInChildren<Renderer>())
            {
                Material material=renderer.sharedMaterial;
                string name=material.name.Replace("Survival / ","").Replace('/','_');
                string path=Folder+"/Materials/"+name+".mat";
                var existing=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(existing==null) { existing=new Material(material); AssetDatabase.CreateAsset(existing,path); }
                else { EditorUtility.CopySerialized(material,existing); EditorUtility.SetDirty(existing); }
                renderer.sharedMaterial=existing;
            }
            CaptureIcon(model,item);
            model.transform.position=Vector3.zero;
            PrefabUtility.SaveAsPrefabAsset(model,Folder+"/Models/"+item.Id+".prefab");
            UnityEngine.Object.DestroyImmediate(model);
            string iconPath=Folder+"/Icons/"+item.Id+".png";
            AssetDatabase.ImportAsset(iconPath);
            var importer=(TextureImporter)AssetImporter.GetAtPath(iconPath);
            importer.textureType=TextureImporterType.Default; importer.alphaIsTransparency=true;
            importer.mipmapEnabled=false; importer.maxTextureSize=512; importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        private static void CaptureIcon(GameObject model,ItemDefinition item)
        {
            Camera camera=new GameObject("Item icon camera").AddComponent<Camera>();
            camera.enabled=false; camera.orthographic=true; camera.clearFlags=CameraClearFlags.SolidColor; camera.backgroundColor=Color.clear;
            camera.nearClipPlane=.01f; camera.farClipPlane=30;
            int width=512,height=item.Kind==ItemKind.Weapon || item.Kind==ItemKind.Tool ? 256 : 512;
            camera.aspect=width/(float)height;
            Quaternion rotation=Quaternion.LookRotation(new Vector3(5,-2.4f,.9f),Vector3.up);
            Bounds bounds=new Bounds(); bool first=true;
            foreach(var renderer in model.GetComponentsInChildren<Renderer>()) { if(first) { bounds=renderer.bounds; first=false; } else bounds.Encapsulate(renderer.bounds); }
            Vector3 min=Vector3.one*float.MaxValue,max=Vector3.one*float.MinValue;
            for(int x=-1;x<=1;x+=2) for(int y=-1;y<=1;y+=2) for(int z=-1;z<=1;z+=2)
            {
                Vector3 corner=bounds.center+Vector3.Scale(bounds.extents,new Vector3(x,y,z));
                Vector3 local=Quaternion.Inverse(rotation)*(corner-bounds.center); min=Vector3.Min(min,local); max=Vector3.Max(max,local);
            }
            camera.orthographicSize=Mathf.Max((max.y-min.y)/2,(max.x-min.x)/(2*camera.aspect))*1.15f;
            camera.transform.SetPositionAndRotation(bounds.center-rotation*Vector3.forward*5,rotation);
            var key=new GameObject("Item key light").AddComponent<Light>(); key.type=LightType.Point; key.intensity=18; key.range=12;
            key.transform.position=bounds.center+new Vector3(-2,3,-2);
            var fill=new GameObject("Item fill light").AddComponent<Light>(); fill.type=LightType.Point; fill.intensity=10; fill.range=10;
            fill.transform.position=bounds.center+new Vector3(2,1,2);
            bool fog=RenderSettings.fog; RenderSettings.fog=false;
            RenderTexture target=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32);
            RenderTexture previous=RenderTexture.active;
            Texture2D texture=new Texture2D(width,height,TextureFormat.RGBA32,false);
            try
            {
                camera.targetTexture=target; camera.Render(); RenderTexture.active=target;
                texture.ReadPixels(new Rect(0,0,width,height),0,0); texture.Apply();
                File.WriteAllBytes(Folder+"/Icons/"+item.Id+".png",texture.EncodeToPNG());
            }
            finally
            {
                RenderSettings.fog=fog; camera.targetTexture=null; RenderTexture.active=previous; RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(texture); UnityEngine.Object.DestroyImmediate(camera.gameObject);
                UnityEngine.Object.DestroyImmediate(key.gameObject); UnityEngine.Object.DestroyImmediate(fill.gameObject);
            }
        }
    }
}
