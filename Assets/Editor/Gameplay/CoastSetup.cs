using System;
using System.IO;
using System.Collections.Generic;
using ProjectTest.Menu;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace ProjectTest.Gameplay.Editor
{
    public static class CoastSetup
    {
        const string Root="Assets/Resources/Coast/";
        [Serializable] sealed class Colors { public Swatch[] colors; }
        [Serializable] sealed class Swatch { public string name;public float r,g,b,metallic; }
        public static void GenerateModels()
        {
            var palette=JsonUtility.FromJson<Colors>(File.ReadAllText("Tools/Coast/Models/colors.json"));
            if(!AssetDatabase.IsValidFolder(Root+"Finishes"))AssetDatabase.CreateFolder(Root.TrimEnd('/'),"Finishes");
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            var map=new Dictionary<string,Material>();
            foreach(var p in palette.colors)
            {
                string path=Root+"Finishes/"+p.name+".mat";
                var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!mat)
                {
                    mat=new Material(shader){name=p.name,enableInstancing=true};
                    mat.SetColor("_BaseColor",new Color(p.r,p.g,p.b));
                    mat.SetFloat("_Metallic",p.metallic);mat.SetFloat("_Smoothness",.27f);
                    AssetDatabase.CreateAsset(mat,path);
                }
                if(p.name.StartsWith("Quarry_"))
                {
                    bool wood=p.name=="Quarry_Hickory" || p.name=="Quarry_Hide" || p.name=="Quarry_Cord";
                    var tx=Resources.Load<Texture2D>("Coast/Surface/"+(wood?"Larch":"boulder_01_diff"));
                    mat.SetTexture("_BaseMap",tx);
                    mat.SetColor("_BaseColor",new Color(Mathf.Min(1,p.r*1.52f),Mathf.Min(1,p.g*1.56f),Mathf.Min(1,p.b*1.62f)));
                    mat.SetFloat("_Smoothness",.19f+.32f*p.metallic);
                    EditorUtility.SetDirty(mat);
                }
                map[p.name]=mat;
            }
            foreach(string path in Directory.GetFiles(Root+"Models","*.fbx"))
            {
                var assetPath=path.Replace((char)92,'/');
                var importer=AssetImporter.GetAtPath(assetPath) as ModelImporter;
                if(importer==null)throw new FileNotFoundException(assetPath);
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                var ren=prefab.GetComponentInChildren<Renderer>();
                bool change=importer.importAnimation;
                importer.importAnimation=false;
                foreach(var mat in ren.sharedMaterials)
                {
                    if(!mat || !map.TryGetValue(mat.name,out var finish) || finish==mat)continue;
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),mat.name),finish);
                    change=true;
                }
                if(change)importer.SaveAndReimport();
            }
        }
        [MenuItem("Tools/Project Test/Coast/Sync game assets")]
        public static void Prepare()
        {
            ItemCatalog.ExportDefaults();
            CoastLootSetup.Generate();
            GenerateModels();
            foreach(bool test in new[]{false,true})
            {
                string path=Root+(test?"TestBalance":"Balance")+".asset";
                if(AssetDatabase.LoadAssetAtPath<CoastConfig>(path))continue;
                var balance=ScriptableObject.CreateInstance<CoastConfig>();
                if(test)
                {
                    balance.treeSeconds=balance.stoneSeconds=balance.ironSeconds=balance.steelSeconds=balance.coalSeconds=5;
                    balance.graceSeconds=40;balance.raidSeconds=30;balance.emberSeconds=90;balance.lootSeconds=8;balance.bossSeconds=20;
                }
                AssetDatabase.CreateAsset(balance,path);
            }
            AssetDatabase.SaveAssets();
            BuildingRuleChecks.Run();
            Debug.Log("Coast assets ready");
        }
    }
}
