using System;
using System.Collections.Generic;
using System.IO;
using ProjectTest.Mobile;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ProjectTest.World.Editor
{
    /// <summary>Bakes an editable natural island into the existing gameplay scene.</summary>
    public static class IslandMapBuilder
    {
        const string Folder = "Assets/World/Island";
        const string ScenePath = "Assets/Scenes/SampleScene.unity";
        const string RootName = "Natural Island";
        static readonly string Bake = Path.GetFullPath("Tools/World/Baked");
        static Spec spec;

        [Serializable] public class Spec
        {
            public int seed, resolution, alphamapResolution, detailResolution;
            public float width, depth, height, seaLevel, spawnU, spawnV, spawnHeight;
            public Layer[] layers;
            public Tree[] trees;
            public Rock[] rocks;
            public Water[] waters;
        }
        [Serializable] public class Layer { public string name; public float tileSize; }
        [Serializable] public class Tree { public float u,v,y,width,height,rotation; public int prototype; }
        [Serializable] public class Rock { public float u,v,y,sx,sy,sz,rotation; public int prototype; }
        [Serializable] public class Water { public string name,kind; public float x,z,y,rx,rz; public int seed; public Point[] points; }
        [Serializable] public class Point { public float x,z,y,width; }

        [MenuItem("Tools/Project Test/World/Build Natural Island")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play before baking the island.");
            spec = JsonUtility.FromJson<Spec>(File.ReadAllText(Path.Combine(Bake,"island.json")));
            Directory.CreateDirectory("Tools/World/OriginalAssets");
            string backup = "Tools/World/OriginalAssets/SampleScene.before-island.unity.txt";
            if (!File.Exists(backup)) File.Copy(ScenePath,backup);
            foreach (string child in new[] {"Materials","Meshes","Prefabs","Terrain"}) Directory.CreateDirectory(Folder+"/"+child);
            AssetDatabase.Refresh();
            ImportTextures();
            EditorSceneManager.SaveOpenScenes();
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath);
            foreach (GameObject go in scene.GetRootGameObjects())
                if (go.name == RootName) Object.DestroyImmediate(go);
            GameObject root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root,"Create natural island");

            Material bark = Lit("Weathered bark",new Color(.30f,.24f,.16f));
            Material birch = Lit("Birch bark",new Color(.69f,.69f,.60f));
            Material pine = Lit("Pine needles",new Color(.16f,.30f,.17f));
            Material spruce = Lit("Spruce needles",new Color(.11f,.245f,.17f));
            Material oak = Lit("Broadleaf canopy",new Color(.27f,.40f,.14f));
            Material birchLeaves = Lit("Birch canopy",new Color(.38f,.48f,.18f));
            Material snowy = Lit("Snow dusted needles",new Color(.69f,.78f,.73f));
            Material[] foliage = {pine,spruce,oak,birchLeaves,snowy};
            GameObject[] treePrefabs = new GameObject[5];
            for(int i=0;i<5;i++) treePrefabs[i]=BuildTree(i,i==3?birch:bark,foliage[i]);
            TerrainData data = AssetDatabase.LoadAssetAtPath<TerrainData>(Folder+"/Terrain/IslandTerrain.asset");
            if(data==null) { data=new TerrainData(); AssetDatabase.CreateAsset(data,Folder+"/Terrain/IslandTerrain.asset"); }
            data.name="IslandTerrain";
            data.heightmapResolution=spec.resolution;
            data.size=new Vector3(spec.width,spec.height,spec.depth);
            data.alphamapResolution=spec.alphamapResolution;
            data.baseMapResolution=2048;
            float[,] heights=new float[spec.resolution,spec.resolution];
            byte[] heightBytes=File.ReadAllBytes(Path.Combine(Bake,"heightmap.bytes"));
            if(heightBytes.Length!=spec.resolution*spec.resolution*4) throw new InvalidDataException("Heightmap size mismatch.");
            Buffer.BlockCopy(heightBytes,0,heights,0,heightBytes.Length);
            data.SetHeights(0,0,heights);
            TerrainLayer[] layers=new TerrainLayer[spec.layers.Length];
            for(int i=0;i<layers.Length;i++)
            {
                Layer recipe=spec.layers[i];
                TerrainLayer layer=new TerrainLayer(); layer.name=recipe.name;
                layer.diffuseTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"/Textures/"+recipe.name+".png");
                layer.normalMapTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"/Textures/"+recipe.name+"_Normal.png");
                layer.tileSize=Vector2.one*recipe.tileSize; layer.normalScale=.45f;
                layer.smoothness=i==4?.14f:.04f; layer.metallic=0;
                layers[i]=SaveAsset(layer,Folder+"/Terrain/"+recipe.name+".terrainlayer");
            }
            data.terrainLayers=layers;
            byte[] alphaBytes=File.ReadAllBytes(Path.Combine(Bake,"alphamap.bytes"));
            int n=spec.alphamapResolution;
            float[,,] alpha=new float[n,n,layers.Length]; int cursor=0;
            for(int z=0;z<n;z++) for(int x=0;x<n;x++)
            {
                float sum=0;
                for(int l=0;l<layers.Length;l++) { alpha[z,x,l]=alphaBytes[cursor++]; sum+=alpha[z,x,l]; }
                for(int l=0;l<layers.Length;l++) alpha[z,x,l]/=Mathf.Max(1,sum);
            }
            data.SetAlphamaps(0,0,alpha);
            TreePrototype[] prototypes=new TreePrototype[5];
            for(int i=0;i<5;i++) prototypes[i]=new TreePrototype {prefab=treePrefabs[i],bendFactor=0};
            data.treePrototypes=prototypes;
            TreeInstance[] instances=new TreeInstance[spec.trees.Length];
            for(int i=0;i<instances.Length;i++)
            {
                Tree t=spec.trees[i];
                instances[i]=new TreeInstance {position=new Vector3(t.u,t.y,t.v),widthScale=t.width,heightScale=t.height,
                    rotation=t.rotation,prototypeIndex=t.prototype,color=Color.white,lightmapColor=Color.white};
            }
            data.SetTreeInstances(instances,true);
            BuildDetails(data);
            GameObject terrainObject=Terrain.CreateTerrainGameObject(data);
            terrainObject.name="Island Terrain / meadow, forest, beach, rock, snow, marsh";
            terrainObject.transform.SetParent(root.transform,false);
            terrainObject.transform.position=new Vector3(-spec.width/2,0,-spec.depth/2);
            Terrain terrain=terrainObject.GetComponent<Terrain>();
            terrain.materialTemplate=SaveAsset(new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit")),Folder+"/Materials/IslandTerrain.mat");
            terrain.drawInstanced=true; terrain.heightmapPixelError=5;
            terrain.basemapDistance=1500; terrain.treeDistance=2400;
            terrain.treeBillboardDistance=1800; terrain.treeMaximumFullLODCount=5000;
            terrain.detailObjectDistance=85; terrain.detailObjectDensity=1;
            terrain.shadowCastingMode=ShadowCastingMode.On;
            terrain.enableHeightmapRayTracing=false;
            terrain.Flush();
            BuildRocks(root.transform);
            BuildWater(root.transform,data);
            ConfigureLighting(scene);
            PlacePlayer(scene,terrain);
            foreach(GameObject go in scene.GetRootGameObjects())
                if(go.name=="Cube" || go.name=="Local test ground") go.SetActive(false);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeGameObject=terrainObject;
            FrameIsland();
            Debug.Log($"Natural island ready: {spec.width} x {spec.depth} m, {instances.Length} trees, six biomes. No structures, roads or monuments.");
        }

        static void ImportTextures()
        {
            foreach(string file in Directory.GetFiles(Folder+"/Textures","*.png"))
            {
                string path=file.Replace('\\','/'); AssetDatabase.ImportAsset(path);
                TextureImporter importer=AssetImporter.GetAtPath(path) as TextureImporter;
                if(importer==null) continue;
                importer.textureType=path.Contains("_Normal")?TextureImporterType.NormalMap:TextureImporterType.Default;
                importer.wrapMode=TextureWrapMode.Repeat; importer.mipmapEnabled=true; importer.anisoLevel=4;
                importer.maxTextureSize=512; importer.SaveAndReimport();
            }
        }

        static T SaveAsset<T>(T value,string path) where T:Object
        {
            T existing=AssetDatabase.LoadAssetAtPath<T>(path);
            if(existing==null) { AssetDatabase.CreateAsset(value,path); return value; }
            EditorUtility.CopySerialized(value,existing); EditorUtility.SetDirty(existing); Object.DestroyImmediate(value); return existing;
        }

        static Material Lit(string name,Color color)
        {
            Material m=new Material(Shader.Find("Universal Render Pipeline/Lit")); m.name=name;
            m.SetColor("_BaseColor",color); m.SetFloat("_Smoothness",.08f); m.SetFloat("_Metallic",0);
            m.enableInstancing=true; return SaveAsset(m,Folder+"/Materials/"+name.Replace(' ','_')+".mat");
        }

        static GameObject BuildTree(int kind,Material bark,Material leaves)
        {
            string[] names={"Scots Pine","Dark Spruce","Oak","Silver Birch","Alpine Pine"};
            GameObject root=new GameObject(names[kind]);
            System.Random rng=new System.Random(157+kind*73);
            float height=kind==1?14.5f:kind==3?11.5f:kind==2?10.8f:12.5f;
            List<LOD> lods=new List<LOD>();
            for(int lod=0;lod<3;lod++)
            {
                MeshShape wood=new MeshShape(), green=new MeshShape();
                int segments=lod==0?9:lod==1?6:4;
                wood.Tube(Vector3.zero,new Vector3(.15f,height*.88f,.08f),kind==3?.16f:.30f,.035f,segments,0);
                if(kind==0 || kind==1 || kind==4)
                {
                    int count=lod==0?7:lod==1?5:3;
                    for(int j=0;j<count;j++)
                    {
                        float t=(float)j/(count-1), y=height*(.19f+t*.57f);
                        float radius=(kind==1?3.0f:3.4f)*(1-t*.74f);
                        green.Crown(new Vector3(.1f,y,0),new Vector3(radius,height*(.24f-t*.045f),radius),segments,lod==0?4:2,true,kind*13+j);
                        if(lod==0)
                            for(int b=0;b<4;b++)
                            {
                                float a=(b*90+j*57)*Mathf.Deg2Rad;
                                wood.Tube(new Vector3(.1f,y+.5f,0),new Vector3(Mathf.Cos(a)*radius*.8f,y+.2f,Mathf.Sin(a)*radius*.8f),.075f,.025f,4,0);
                            }
                    }
                }
                else
                {
                    int count=lod==0?12:lod==1?6:3;
                    for(int j=0;j<count;j++)
                    {
                        float a=j*2.39996f, radial=kind==3?1.7f:2.5f;
                        Vector3 center=new Vector3(Mathf.Cos(a)*radial,height*(.64f+.055f*(j%4)),Mathf.Sin(a)*radial);
                        green.Crown(center,new Vector3(kind==3?1.8f:2.8f,kind==3?2.7f:2.0f,kind==3?1.65f:2.6f),segments,lod==0?5:3,false,j+kind*21);
                        if(lod<2) wood.Tube(new Vector3(0,height*.42f,0),center,.11f,.025f,5,0);
                    }
                }
                GameObject child=new GameObject("LOD "+lod); child.transform.SetParent(root.transform,false);
                Mesh merged=Merge(wood.Mesh("bark"),green.Mesh("leaves"),names[kind]+" LOD "+lod);
                MeshFilter filter=child.AddComponent<MeshFilter>(); filter.sharedMesh=SaveAsset(merged,Folder+"/Meshes/Tree_"+kind+"_LOD"+lod+".asset");
                MeshRenderer renderer=child.AddComponent<MeshRenderer>(); renderer.sharedMaterials=new[]{bark,leaves};
                renderer.shadowCastingMode=lod==2?ShadowCastingMode.Off:ShadowCastingMode.On;
                lods.Add(new LOD(lod==0?.10f:lod==1?.035f:.002f,new Renderer[]{renderer}));
            }
            LODGroup group=root.AddComponent<LODGroup>(); group.SetLODs(lods.ToArray()); group.RecalculateBounds();
            CapsuleCollider collider=root.AddComponent<CapsuleCollider>(); collider.radius=kind==3?.18f:.32f;
            collider.height=height*.7f; collider.center=Vector3.up*collider.height/2;
            GameObject prefab=PrefabUtility.SaveAsPrefabAsset(root,Folder+"/Prefabs/"+names[kind].Replace(' ','_')+".prefab");
            Object.DestroyImmediate(root); return prefab;
        }

        static Mesh Merge(Mesh a,Mesh b,string name)
        {
            Mesh m=new Mesh {name=name};
            m.CombineMeshes(new[]{new CombineInstance{mesh=a,transform=Matrix4x4.identity},new CombineInstance{mesh=b,transform=Matrix4x4.identity}},false,false);
            Object.DestroyImmediate(a); Object.DestroyImmediate(b); return m;
        }

        static void BuildDetails(TerrainData data)
        {
            Material material=new Material(Shader.Find("Project Test/Island Foliage")); material.name="Windblown grass";
            material.SetColor("_BaseColor",new Color(.54f,.64f,.29f)); material.SetFloat("_WindStrength",.14f); material.enableInstancing=true;
            material=SaveAsset(material,Folder+"/Materials/Grass.mat");
            Material reed= new Material(material); reed.SetColor("_BaseColor",new Color(.48f,.52f,.24f)); reed.SetFloat("_WindStrength",.21f);
            reed=SaveAsset(reed,Folder+"/Materials/Reeds.mat");
            Material flower=new Material(material); flower.SetColor("_BaseColor",Color.white);
            flower=SaveAsset(flower,Folder+"/Materials/Wildflowers.mat");
            DetailPrototype[] prototypes=new DetailPrototype[3];
            for(int kind=0;kind<3;kind++)
            {
                MeshShape mesh=new MeshShape(); System.Random rng=new System.Random(530+kind);
                for(int j=0;j<(kind==0?16:kind==1?9:5);j++)
                {
                    float angle=(float)rng.NextDouble()*Mathf.PI*2;
                    Vector3 start=new Vector3((float)rng.NextDouble()*.95f-.475f,0,(float)rng.NextDouble()*.95f-.475f);
                    float h=kind==1?1.3f+(float)rng.NextDouble()*.5f:kind==2?.65f:.35f+(float)rng.NextDouble()*.45f;
                    Vector3 bend=new Vector3(Mathf.Cos(angle)*.25f,0,Mathf.Sin(angle)*.25f);
                    Vector3 side=new Vector3(-Mathf.Sin(angle),0,Mathf.Cos(angle))*(kind==1?.034f:.042f);
                    for(int k=0;k<3;k++)
                    {
                        float t=k/3f, t2=(k+1)/3f;
                        Vector3 p=start+Vector3.up*h*t+bend*t*t, q=start+Vector3.up*h*t2+bend*t2*t2;
                        Color c=new Color(.65f+t*.35f,.68f+t*.32f,.62f+t*.38f,t);
                        mesh.Quad(p-side*(1-t),p+side*(1-t),q+side*(1-t2),q-side*(1-t2),c,new Color(1,1,.92f,t2));
                    }
                    if(kind==2)
                    {
                        Vector3 top=start+Vector3.up*h+bend;
                        mesh.Crown(top,new Vector3(.075f,.052f,.075f),5,2,false,j);
                        int last=mesh.vertices.Count;
                        for(int v=Mathf.Max(0,last-18);v<last;v++) mesh.colors[v]=j%2==0?new Color(.95f,.87f,.52f,1):new Color(.72f,.71f,.87f,1);
                    }
                }
                string name=kind==0?"Meadow Grass":kind==1?"Marsh Reeds":"Wildflowers";
                GameObject go=new GameObject(name);
                go.AddComponent<MeshFilter>().sharedMesh=SaveAsset(mesh.Mesh(name),Folder+"/Meshes/Detail_"+kind+".asset");
                MeshRenderer renderer=go.AddComponent<MeshRenderer>(); renderer.sharedMaterial=kind==0?material:kind==1?reed:flower;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                GameObject prefab=PrefabUtility.SaveAsPrefabAsset(go,Folder+"/Prefabs/Detail_"+kind+".prefab"); Object.DestroyImmediate(go);
                prototypes[kind]=new DetailPrototype{prototype=prefab,usePrototypeMesh=true,useInstancing=true,renderMode=DetailRenderMode.VertexLit,
                    minWidth=.8f,maxWidth=1.3f,minHeight=.8f,maxHeight=1.2f,noiseSpread=.2f,noiseSeed=614+kind,healthyColor=Color.white,dryColor=Color.white};
            }
            data.SetDetailResolution(spec.detailResolution,16);
            data.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
            data.detailPrototypes=prototypes;
            string[] names={"grass","reeds","flowers"};
            for(int i=0;i<3;i++)
            {
                byte[] bytes=File.ReadAllBytes(Path.Combine(Bake,names[i]+".bytes"));
                int[,] counts=new int[spec.detailResolution,spec.detailResolution];
                for(int z=0;z<spec.detailResolution;z++) for(int x=0;x<spec.detailResolution;x++) counts[z,x]=bytes[z*spec.detailResolution+x];
                data.SetDetailLayer(0,0,i,counts);
            }
        }

        static void BuildRocks(Transform parent)
        {
            GameObject root=new GameObject("Natural rock outcrops"); root.transform.SetParent(parent,false);
            Material stone=Lit("Coastal granite",new Color(.38f,.405f,.39f));
            stone.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"/Textures/Granite.png"));
            stone.SetColor("_BaseColor",new Color(.92f,.95f,.93f));
            Mesh[] shapes=new Mesh[3];
            for(int i=0;i<3;i++)
            {
                MeshShape shape=new MeshShape(); shape.Crown(Vector3.zero,Vector3.one,9,5,false,491+i);
                shapes[i]=SaveAsset(shape.Mesh("Granite "+i),Folder+"/Meshes/Rock_"+i+".asset");
            }
            foreach(Rock r in spec.rocks)
            {
                GameObject go=new GameObject("Granite outcrop"); go.transform.SetParent(root.transform,false);
                go.transform.position=new Vector3((r.u-.5f)*spec.width,r.y-.28f,(r.v-.5f)*spec.depth);
                go.transform.rotation=Quaternion.Euler(0,r.rotation,0); go.transform.localScale=new Vector3(r.sx,r.sy,r.sz);
                go.AddComponent<MeshFilter>().sharedMesh=shapes[r.prototype];
                go.AddComponent<MeshRenderer>().sharedMaterial=stone;
                go.AddComponent<MeshCollider>().sharedMesh=shapes[r.prototype];
            }
        }

        static void BuildWater(Transform parent,TerrainData terrain)
        {
            Material ocean=new Material(Shader.Find("Project Test/Island Water")); ocean.name="Ocean ripples";
            ocean.SetFloat("_WaveScale",.30f); ocean=SaveAsset(ocean,Folder+"/Materials/Ocean.mat");
            Material fresh=new Material(ocean); fresh.name="Fresh water";
            fresh.SetColor("_DeepColor",new Color(.045f,.205f,.22f)); fresh.SetColor("_ShallowColor",new Color(.12f,.30f,.265f));
            fresh.SetFloat("_WaveScale",.65f); fresh=SaveAsset(fresh,Folder+"/Materials/FreshWater.mat");
            GameObject root=new GameObject("Ocean, river and natural lakes"); root.transform.SetParent(parent,false);
            MeshShape sea=new MeshShape();
            // Subdividing the sea carries shallow/deep tint through the coast without render textures.
            int columns=160,rows=100; float width=5000,depth=3200;
            for(int z=0;z<=rows;z++) for(int x=0;x<=columns;x++)
            {
                float wx=(x/(float)columns-.5f)*width,wz=(z/(float)rows-.5f)*depth;
                float ground=terrain.GetInterpolatedHeight(Mathf.Clamp01(wx/spec.width+.5f),Mathf.Clamp01(wz/spec.depth+.5f));
                float d=Mathf.Clamp01((spec.seaLevel-ground)/18);
                sea.Add(new Vector3(wx,spec.seaLevel,wz),new Color(d,d,d,1));
            }
            for(int z=0;z<rows;z++) for(int x=0;x<columns;x++)
            {
                int a=z*(columns+1)+x,b=a+1,c=a+columns+1,d=c+1;
                sea.triangles.AddRange(new[]{a,c,b,b,c,d});
            }
            WaterObject("Open sea",sea,root.transform,ocean);
            foreach(Water water in spec.waters)
            {
                MeshShape mesh=new MeshShape();
                if(water.kind=="river")
                {
                    for(int i=0;i<water.points.Length;i++)
                    {
                        Point p=water.points[i],a=water.points[Mathf.Max(0,i-1)],b=water.points[Mathf.Min(water.points.Length-1,i+1)];
                        Vector3 side=Vector3.Cross(Vector3.up,new Vector3(b.x-a.x,0,b.z-a.z)).normalized*p.width;
                        float offset=.035f-.06f*(1-Mathf.Clamp01((p.y-spec.seaLevel)/.3f));
                        Vector3 center=new Vector3(p.x,p.y+offset,p.z);
                        mesh.Add(center-side,new Color(.45f,.45f,.45f,1)); mesh.Add(center+side,new Color(.45f,.45f,.45f,1));
                        if(i>0) {int q=i*2; mesh.triangles.AddRange(new[]{q-2,q,q-1,q-1,q,q+1});}
                    }
                }
                else
                {
                    Vector3 center=new Vector3(water.x,water.y+.035f,water.z); mesh.Add(center,new Color(.75f,.75f,.75f,1));
                    int count=64;
                    for(int j=0;j<=count;j++)
                    {
                        float a=j*Mathf.PI*2/count, vary=1+.06f*Mathf.Sin(a*3+water.seed)+.025f*Mathf.Cos(a*7);
                        mesh.Add(center+new Vector3(Mathf.Cos(a)*water.rx*vary,0,Mathf.Sin(a)*water.rz*vary),new Color(.20f,.20f,.20f,1));
                        if(j>0)mesh.triangles.AddRange(new[]{0,j+1,j});
                    }
                }
                WaterObject(water.name,mesh,root.transform,fresh);
            }
        }

        static void WaterObject(string name,MeshShape mesh,Transform parent,Material material)
        {
            GameObject go=new GameObject(name); go.transform.SetParent(parent,false);
            go.AddComponent<MeshFilter>().sharedMesh=SaveAsset(mesh.Mesh(name),Folder+"/Meshes/Water_"+name.Replace(' ','_')+".asset");
            MeshRenderer renderer=go.AddComponent<MeshRenderer>(); renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off; renderer.receiveShadows=false;
        }

        static void ConfigureLighting(Scene scene)
        {
            Light sun=null;
            foreach(GameObject go in scene.GetRootGameObjects())
                foreach(Light light in go.GetComponentsInChildren<Light>()) if(light.type==LightType.Directional) {sun=light;break;}
            if(sun==null) sun=new GameObject("Directional Light").AddComponent<Light>();
            sun.type=LightType.Directional; sun.color=new Color(1,.956f,.85f); sun.intensity=1.5f;
            sun.transform.rotation=Quaternion.Euler(48,-32,0); sun.shadows=LightShadows.Soft; sun.shadowStrength=.72f;
            RenderSettings.sun=sun; RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.49f,.64f,.77f);
            RenderSettings.ambientEquatorColor=new Color(.34f,.41f,.32f);
            RenderSettings.ambientGroundColor=new Color(.18f,.20f,.14f);
            RenderSettings.fog=true; RenderSettings.fogMode=FogMode.ExponentialSquared;
            RenderSettings.fogColor=new Color(.56f,.68f,.74f); RenderSettings.fogDensity=.00062f;
            Material sky=new Material(Shader.Find("Skybox/Procedural")); sky.SetFloat("_SunSize",.025f);
            sky.SetFloat("_AtmosphereThickness",.85f); sky.SetColor("_SkyTint",new Color(.50f,.62f,.75f));
            sky.SetColor("_GroundColor",new Color(.30f,.37f,.30f)); sky.SetFloat("_Exposure",1.1f);
            RenderSettings.skybox=SaveAsset(sky,Folder+"/Materials/IslandSky.mat");
        }

        static void PlacePlayer(Scene scene,Terrain terrain)
        {
            MobilePlayerController player=Object.FindAnyObjectByType<MobilePlayerController>();
            if(player==null) throw new InvalidOperationException("Existing gameplay player was not found.");
            CharacterController controller=player.GetComponent<CharacterController>(); bool enabled=controller.enabled;
            controller.enabled=false;
            Vector3 p=new Vector3((spec.spawnU-.5f)*spec.width,0,(spec.spawnV-.5f)*spec.depth);
            p.y=terrain.SampleHeight(p)+.12f; player.transform.SetPositionAndRotation(p,Quaternion.identity);
            controller.enabled=enabled;
            Camera camera=Camera.main;
            camera.orthographic=false; camera.farClipPlane=3000; camera.nearClipPlane=.10f; camera.fieldOfView=60;
            Quaternion rot=Quaternion.Euler(12,0,0);
            camera.transform.SetPositionAndRotation(p+Vector3.up*1.45f+rot*Vector3.back*3.5f,rot);
            UniversalAdditionalCameraData additional=camera.GetComponent<UniversalAdditionalCameraData>();
            if(additional!=null) additional.renderPostProcessing=false;
            EditorUtility.SetDirty(player); EditorUtility.SetDirty(camera);
        }

        [MenuItem("Tools/Project Test/World/Frame Island")]
        public static void FrameIsland()
        {
            SceneView view=SceneView.lastActiveSceneView;
            if(view!=null) view.LookAt(new Vector3(0,60,0),Quaternion.Euler(70,0,0),1150,false,true);
        }

        [MenuItem("Tools/Project Test/World/Capture Island Overview")]
        public static void CaptureOverview()
        {
            Camera camera=new GameObject("Temporary island overview").AddComponent<Camera>();
            camera.enabled=false; camera.orthographic=true; camera.orthographicSize=650;
            camera.aspect=16f/9; camera.farClipPlane=5000;
            camera.transform.SetPositionAndRotation(new Vector3(0,2200,0),Quaternion.Euler(90,0,0));
            bool fog=RenderSettings.fog;
            try {RenderSettings.fog=false; Capture(camera,"Captures/World/island-overview.png");}
            finally {RenderSettings.fog=fog;Object.DestroyImmediate(camera.gameObject);}
        }

        public static void Capture(Camera camera,string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            RenderTexture previous=camera.targetTexture,active=RenderTexture.active;
            RenderTexture target=RenderTexture.GetTemporary(1600,900,24,RenderTextureFormat.ARGB32);
            Texture2D texture=new Texture2D(1600,900,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture=target; camera.Render(); RenderTexture.active=target;
                texture.ReadPixels(new Rect(0,0,1600,900),0,0); texture.Apply(); File.WriteAllBytes(path,texture.EncodeToPNG());
            }
            finally {camera.targetTexture=previous;RenderTexture.active=active;RenderTexture.ReleaseTemporary(target);Object.DestroyImmediate(texture);}
        }

        // Geometry is saved as ordinary mesh assets; no terrain generation runs on a phone.
        sealed class MeshShape
        {
            public readonly List<Vector3> vertices=new List<Vector3>();
            public readonly List<Color> colors=new List<Color>();
            public readonly List<int> triangles=new List<int>();
            public void Add(Vector3 p,Color color) {vertices.Add(p);colors.Add(color);}
            public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color bottom,Color top)
            {
                int n=vertices.Count;Add(a,bottom);Add(b,bottom);Add(c,top);Add(d,top);
                triangles.AddRange(new[]{n,n+2,n+1,n,n+3,n+2});
            }
            public void Tube(Vector3 a,Vector3 b,float ra,float rb,int segments,int seed)
            {
                Vector3 axis=(b-a).normalized, right=Vector3.Cross(axis,Vector3.forward).normalized;
                if(right.sqrMagnitude<.1f) right=Vector3.right;
                Vector3 forward=Vector3.Cross(axis,right); int start=vertices.Count;
                for(int ring=0;ring<2;ring++) for(int j=0;j<=segments;j++)
                {
                    float t=j*Mathf.PI*2/segments;
                    Add((ring==0?a:b)+(right*Mathf.Cos(t)+forward*Mathf.Sin(t))*(ring==0?ra:rb),Color.white);
                }
                for(int j=0;j<segments;j++) {int q=start+j;triangles.AddRange(new[]{q,q+1,q+segments+1,q+1,q+segments+2,q+segments+1});}
            }
            public void Crown(Vector3 center,Vector3 size,int segments,int rings,bool cone,int seed)
            {
                int start=vertices.Count;
                for(int ring=0;ring<=rings;ring++) for(int j=0;j<=segments;j++)
                {
                    float t=ring/(float)rings,a=j*Mathf.PI*2/segments;
                    float radial=cone?Mathf.Max(.012f,(1-t)) : Mathf.Max(.012f,Mathf.Sin(t*Mathf.PI));
                    float irregular=1+.13f*Mathf.Sin(a*3+seed)+.065f*Mathf.Cos(a*5+ring*1.7f+seed);
                    Vector3 p=new Vector3(Mathf.Cos(a)*size.x*radial*irregular,(cone?t:t*2-1)*size.y,Mathf.Sin(a)*size.z*radial*irregular);
                    Add(center+p,Color.white);
                }
                for(int ring=0;ring<rings;ring++) for(int j=0;j<segments;j++)
                {
                    int a=start+ring*(segments+1)+j,b=a+1,c=a+segments+1,d=c+1;
                    triangles.AddRange(new[]{a,c,b,b,c,d});
                }
                if(cone)
                {
                    int n=vertices.Count; Add(center,Color.white);
                    for(int j=0;j<segments;j++) triangles.AddRange(new[]{n,start+j,start+j+1});
                }
            }
            public Mesh Mesh(string name)
            {
                Mesh m=new Mesh{name=name};if(vertices.Count>65535)m.indexFormat=IndexFormat.UInt32;
                m.SetVertices(vertices);m.SetColors(colors);m.SetTriangles(triangles,0);
                Vector2[] uv=new Vector2[vertices.Count];
                for(int i=0;i<uv.Length;i++) uv[i]=new Vector2(vertices[i].x*.2f+vertices[i].z*.17f,vertices[i].y*.25f);
                m.uv=uv;m.RecalculateNormals();m.RecalculateBounds();return m;
            }
        }
    }
}
