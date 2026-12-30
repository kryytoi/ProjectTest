using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace ProjectTest.Gameplay.Editor
{
    [InitializeOnLoad]
    public static class SurvivalModelSetup
    {
        private const string Request = "Tools/Gameplay/model-request.txt";
        private const string Meshes = "Assets/Art/Survival/Meshes/";
        private const string Models = "Assets/Resources/Survival/Models/";
        private static double nextCheck;

        static SurvivalModelSetup() => EditorApplication.update += Poll;

        private static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.timeSinceStartup < nextCheck) return;
            nextCheck = EditorApplication.timeSinceStartup + .5;
            if (!File.Exists(Request)) return;
            string command = File.ReadAllText(Request).Trim();
            File.Delete(Request);
            try
            {
                if (command == "inspect") Inspect();
                else if (command == "install") InstallModels();
                File.WriteAllText("Tools/Gameplay/model-result.txt", "OK: " + command);
            }
            catch (Exception error)
            {
                File.WriteAllText("Tools/Gameplay/model-result.txt", error.ToString());
                Debug.LogException(error);
            }
        }

        private static void Inspect()
        {
            var report = new StringBuilder();
            report.AppendLine("Playing: " + EditorApplication.isPlaying);
            foreach (string path in Directory.GetFiles(Meshes, "*.fbx"))
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var model = UnityEngine.Object.Instantiate(asset);
                report.AppendLine(Path.GetFileName(path));
                foreach (Transform node in model.GetComponentsInChildren<Transform>())
                    report.AppendLine($"  {node.name}: p={node.position:F4} lp={node.localPosition:F4} r={node.localEulerAngles:F2} s={node.localScale:F4}");
                foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
                    report.AppendLine($"  bounds={renderer.bounds.center:F4}/{renderer.bounds.size:F4} material={renderer.sharedMaterial?.name}");
                UnityEngine.Object.DestroyImmediate(model);
            }
            File.WriteAllText("Tools/Gameplay/model-inspection.txt", report.ToString());
        }

        private static readonly string[] FieldGearIds =
        {
            "ak47", "m4a1", "arx", "aug", "barret", "m700", "mp7", "ppsh41",
            "saiga12", "scar_l", "spas12", "ammo9", "ammo556", "ammo12", "vest", "helmet"
        };

        private static readonly System.Collections.Generic.Dictionary<string, float> WeaponTips =
            new System.Collections.Generic.Dictionary<string, float>
            {
                { "ak47", 0.568f }, { "m4a1", 0.514f }, { "arx", 0.486f }, { "aug", 0.442f },
                { "barret", 0.842f }, { "m700", 0.766f }, { "mp7", 0.328f }, { "ppsh41", 0.522f },
                { "saiga12", 0.627f }, { "scar_l", 0.582f }, { "spas12", 0.652f }
            };

        [MenuItem("Tools/Project Test/Gameplay/Install Blender Models")]
        public static void InstallModels()
        {
            const string matDir = "Assets/Resources/Survival/Materials/";
            string albedoPath = matDir + "FieldFinish.png";
            string glossPath = matDir + "FieldGloss.png";
            string matPath = matDir + "FieldFinish.mat";

            var albedoImp = AssetImporter.GetAtPath(albedoPath) as TextureImporter;
            if (albedoImp != null)
            {
                albedoImp.sRGBTexture = true;
                albedoImp.mipmapEnabled = true;
                albedoImp.filterMode = FilterMode.Bilinear;
                albedoImp.wrapMode = TextureWrapMode.Clamp;
                albedoImp.SaveAndReimport();
            }
            var glossImp = AssetImporter.GetAtPath(glossPath) as TextureImporter;
            if (glossImp != null)
            {
                glossImp.sRGBTexture = false;
                glossImp.mipmapEnabled = false;
                glossImp.filterMode = FilterMode.Point;
                glossImp.wrapMode = TextureWrapMode.Clamp;
                glossImp.textureCompression = TextureImporterCompression.Uncompressed;
                glossImp.SaveAndReimport();
            }

            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
            var gloss = AssetDatabase.LoadAssetAtPath<Texture2D>(glossPath);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "FieldFinish" };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.SetTexture("_BaseMap", albedo);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_MetallicGlossMap", gloss);
            mat.SetFloat("_Metallic", 1f);
            mat.SetFloat("_Smoothness", 1f);
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);

            int installed = 0;
            foreach (string id in FieldGearIds)
            {
                string fbxPath = Meshes + id + ".fbx";
                var modelImp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
                if (modelImp == null) continue;
                bool dirtyImp = false;
                if (modelImp.importAnimation) { modelImp.importAnimation = false; dirtyImp = true; }
                if (modelImp.importCameras) { modelImp.importCameras = false; dirtyImp = true; }
                if (modelImp.importLights) { modelImp.importLights = false; dirtyImp = true; }
                if (dirtyImp) modelImp.SaveAndReimport();

                var meshAsset = AssetDatabase.LoadAssetAtPath<Mesh>(fbxPath);
                if (meshAsset == null)
                {
                    var goAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                    var mf = goAsset != null ? goAsset.GetComponentInChildren<MeshFilter>() : null;
                    if (mf != null) meshAsset = mf.sharedMesh;
                }
                if (meshAsset == null) continue;

                var root = new GameObject(id);
                var filter = root.AddComponent<MeshFilter>();
                filter.sharedMesh = meshAsset;
                var renderer = root.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = mat;

                if (WeaponTips.TryGetValue(id, out float tip))
                {
                    AddSocket(root.transform, "Muzzle", new Vector3(0f, 0.070f, tip + 0.02f));
                    AddSocket(root.transform, "RightGrip", new Vector3(0f, -0.055f, -0.005f));
                    bool vertical = id == "aug" || id == "mp7";
                    float leftZ = vertical ? 0.190f : id == "barret" ? 0.360f : id == "m700" ? 0.270f : 0.260f;
                    float leftY = vertical ? -0.055f : 0.018f;
                    AddSocket(root.transform, "LeftGrip", new Vector3(0f, leftY, leftZ));
                    AddSocket(root.transform, "Butt", new Vector3(0f, 0.025f, -0.298f));
                }

                string prefabPath = Models + id + ".prefab";
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                UnityEngine.Object.DestroyImmediate(root);
                installed++;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"SurvivalModelSetup: installed {installed} Blender FieldGear prefabs with shared PBR atlas.");
        }

        private static void AddSocket(Transform parent, string name, Vector3 localPos)
        {
            var socket = new GameObject(name);
            socket.transform.SetParent(parent, false);
            socket.transform.localPosition = localPos;
        }

        [MenuItem("Tools/Project Test/Gameplay/Configure Armor & Mobile Assets")]
        public static void ConfigureArmorAndMobileAssets()
        {
            const string armorDir = "Assets/Resources/Survival/Armor/";
            const string iconsDir = "Assets/Resources/Survival/Icons/";
            const string matDir = "Assets/Resources/Survival/Materials/";

            ConfigureTexture(armorDir + "ArmorAtlas.png", srgb: true, mipmaps: true, maxSize: 1024, pointFilter: false);
            ConfigureTexture(armorDir + "ArmorMetal.png", srgb: false, mipmaps: true, maxSize: 1024, pointFilter: false);
            ConfigureTexture(matDir + "FieldFinish.png", srgb: true, mipmaps: true, maxSize: 1024, pointFilter: false);
            ConfigureTexture(matDir + "FieldGloss.png", srgb: false, mipmaps: false, maxSize: 512, pointFilter: true);

            if (Directory.Exists(armorDir))
            {
                foreach (string fbxPath in Directory.GetFiles(armorDir, "*.fbx"))
                {
                    var imp = AssetImporter.GetAtPath(fbxPath.Replace('\\', '/')) as ModelImporter;
                    if (imp == null) continue;
                    bool dirty = false;
                    if (imp.importAnimation) { imp.importAnimation = false; dirty = true; }
                    if (imp.importCameras) { imp.importCameras = false; dirty = true; }
                    if (imp.importLights) { imp.importLights = false; dirty = true; }
                    if (imp.materialImportMode != ModelImporterMaterialImportMode.None)
                    {
                        imp.materialImportMode = ModelImporterMaterialImportMode.None;
                        dirty = true;
                    }
                    if (!imp.optimizeMeshPolygons) { imp.optimizeMeshPolygons = true; dirty = true; }
                    if (!imp.optimizeMeshVertices) { imp.optimizeMeshVertices = true; dirty = true; }
                    if (dirty) imp.SaveAndReimport();
                }
            }

            if (Directory.Exists(iconsDir))
            {
                foreach (string iconPath in Directory.GetFiles(iconsDir, "*.png"))
                {
                    ConfigureTexture(iconPath.Replace('\\', '/'), srgb: true, mipmaps: false, maxSize: 256, pointFilter: false, uiIcon: true);
                }
            }

            ItemCatalog.ExportDefaults();
            CoastLootSetup.Generate();
            AssetDatabase.SaveAssets();
            Debug.Log("SurvivalModelSetup: configured 12 3D armor FBXs, linear PBR metallic atlas, ASTC 6x6 Android overrides, ItemDefinitions, and CoastLoot.");
        }

        private static void ConfigureTexture(string path, bool srgb, bool mipmaps, int maxSize, bool pointFilter, bool uiIcon = false)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return;
            bool dirty = false;
            if (imp.sRGBTexture != srgb) { imp.sRGBTexture = srgb; dirty = true; }
            if (imp.mipmapEnabled != mipmaps) { imp.mipmapEnabled = mipmaps; dirty = true; }
            if (mipmaps && !imp.streamingMipmaps) { imp.streamingMipmaps = true; dirty = true; }
            if (imp.maxTextureSize != maxSize) { imp.maxTextureSize = maxSize; dirty = true; }
            FilterMode filter = pointFilter ? FilterMode.Point : FilterMode.Bilinear;
            if (imp.filterMode != filter) { imp.filterMode = filter; dirty = true; }
            if (uiIcon)
            {
                if (!imp.alphaIsTransparency) { imp.alphaIsTransparency = true; dirty = true; }
                if (imp.wrapMode != TextureWrapMode.Clamp) { imp.wrapMode = TextureWrapMode.Clamp; dirty = true; }
            }

            var android = imp.GetPlatformTextureSettings("Android");
            if (!android.overridden || android.maxTextureSize != maxSize || android.format != TextureImporterFormat.ASTC_6x6)
            {
                android.name = "Android";
                android.overridden = true;
                android.maxTextureSize = maxSize;
                android.format = TextureImporterFormat.ASTC_6x6;
                imp.SetPlatformTextureSettings(android);
                dirty = true;
            }
            if (dirty) imp.SaveAndReimport();
        }
    }
}
