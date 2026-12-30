using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ProjectTest.Gameplay.Editor
{
    /// <summary>Imports and validates the original Blender loot collection.</summary>
    public static class LootAssetSetup
    {
        private const string ManifestPath = "Tools/Gameplay/Blender/Loot/manifest.json";
        private const string Prefabs = "Assets/Prefabs/Loot/";
        private const string MaterialPath = "Assets/Materials/Loot/Loot_Atlas.mat";
        private const string Captures = "Captures/Loot/Unity/";

        [Serializable] private sealed class Manifest { public Entry[] models; }
        [Serializable] private sealed class Entry
        {
            public string name, category, fbx;
            public int tier, triangles;
            public float[] dimensions_blender;
        }

        private static Entry[] ReadManifest()
        {
            var data = JsonUtility.FromJson<Manifest>("{\"models\":" + File.ReadAllText(ManifestPath) + "}");
            if (data.models == null || data.models.Length != 22)
                throw new InvalidOperationException("Expected exactly 22 loot models.");
            return data.models;
        }

        private static void RequireEditMode()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play before importing loot assets.");
        }

        [MenuItem("Tools/Project Test/Loot/1 - Import and Build 22 Prefabs")]
        public static void Install()
        {
            RequireEditMode();
            Directory.CreateDirectory(Prefabs);
            Directory.CreateDirectory("Assets/Materials/Loot");
            Directory.CreateDirectory(Captures);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Texture2D baseColor = ImportTexture("Loot_BaseColor", true);
            Texture2D metallic = ImportTexture("Loot_MetallicSmoothness", false);
            Texture2D emission = ImportTexture("Loot_Emission", true);
            ImportTexture("Loot_Roughness", false);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null || !shader.isSupported) throw new InvalidOperationException("URP/Lit is unavailable.");
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            material.shader = shader;
            material.SetTexture("_BaseMap", baseColor);
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_MetallicGlossMap", metallic);
            material.SetFloat("_Metallic", 1);
            material.SetFloat("_Smoothness", 1);
            material.SetFloat("_SmoothnessTextureChannel", 0);
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.SetTexture("_EmissionMap", emission);
            material.SetColor("_EmissionColor", Color.white * 2);
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);

            foreach (var entry in ReadManifest())
            {
                var importer = AssetImporter.GetAtPath(entry.fbx) as ModelImporter;
                if (importer == null) throw new InvalidOperationException("Missing model: " + entry.fbx);
                importer.globalScale = 1;
                importer.useFileScale = true;
                importer.bakeAxisConversion = true;
                importer.importAnimation = false;
                importer.importCameras = false;
                importer.importLights = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.importNormals = ModelImporterNormals.Import;
                importer.importTangents = ModelImporterTangents.CalculateMikk;
                importer.meshCompression = ModelImporterMeshCompression.Off;
                importer.isReadable = true;
                importer.SaveAndReimport();
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(entry.fbx);
                var root = new GameObject(entry.name);
                try
                {
                    var model = (GameObject)PrefabUtility.InstantiatePrefab(source);
                    model.name = "Visual";
                    model.transform.SetParent(root.transform, false);
                    model.transform.localPosition = Vector3.zero;
                    foreach (var renderer in root.GetComponentsInChildren<Renderer>())
                    {
                        var slots = renderer.sharedMaterials;
                        for (int i = 0; i < slots.Length; i++) slots[i] = material;
                        renderer.sharedMaterials = slots;
                    }
                    Bounds bounds = GetBounds(root);
                    var collider = root.AddComponent<BoxCollider>();
                    collider.center = bounds.center;
                    collider.size = bounds.size;
                    collider.isTrigger = false;
                    // These are reusable model prefabs; existing loot tables and
                    // the player's inventory keep their original behaviour.
                    Check(root, entry, material);
                    var prefab = PrefabUtility.SaveAsPrefabAsset(root, Prefabs + entry.name + ".prefab");
                    AssetDatabase.SetLabels(prefab, new[] { "Loot", entry.category, "Tier" + entry.tier, "Metres", "BottomPivot" });
                }
                finally { UnityEngine.Object.DestroyImmediate(root); }
            }
            AssetDatabase.SaveAssets();
            Verify();
            Debug.Log("Loot Phase 1: built and verified all 22 Blender model prefabs.");
        }

        private static Texture2D ImportTexture(string name, bool srgb)
        {
            string path = "Assets/Materials/Loot/Textures/" + name + ".png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = srgb;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 1024;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Bounds GetBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) throw new InvalidOperationException("Empty model " + root.name);
            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        private static void Check(GameObject root, Entry entry, Material material)
        {
            Bounds bounds = GetBounds(root);
            Vector3 expected = new Vector3(entry.dimensions_blender[0], entry.dimensions_blender[2], entry.dimensions_blender[1]);
            if (Vector3.Distance(bounds.size, expected) > .004f)
                throw new InvalidOperationException(entry.name + " scale/axis mismatch: " + bounds.size.ToString("F4") + " expected " + expected.ToString("F4"));
            if (Mathf.Abs(bounds.min.y) > .002f || Mathf.Abs(bounds.center.x) > .002f || Mathf.Abs(bounds.center.z) > .002f)
                throw new InvalidOperationException(entry.name + " pivot is not centred on the bottom face.");
            if (root.transform.localScale != Vector3.one || root.transform.localRotation != Quaternion.identity)
                throw new InvalidOperationException(entry.name + " root transforms are not applied.");
            var collider = root.GetComponent<BoxCollider>();
            if (collider == null || !collider.enabled || collider.isTrigger || Vector3.Distance(collider.size, bounds.size) > .002f)
                throw new InvalidOperationException(entry.name + " collider mismatch.");
            foreach (var renderer in root.GetComponentsInChildren<Renderer>())
                foreach (var slot in renderer.sharedMaterials)
                    if (slot != material || slot.shader == null || !slot.shader.isSupported)
                        throw new InvalidOperationException(entry.name + " has a missing/unsupported material.");
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                if (mesh == null || mesh.vertexCount == 0 || mesh.uv.Length != mesh.vertexCount || mesh.normals.Length != mesh.vertexCount)
                    throw new InvalidOperationException(entry.name + " has missing mesh, UVs or normals.");
                foreach (Vector3 normal in mesh.normals)
                    if (normal.sqrMagnitude < .9f || float.IsNaN(normal.x))
                        throw new InvalidOperationException(entry.name + " has invalid normals.");
            }
        }

        [MenuItem("Tools/Project Test/Loot/2 - Verify and Render All Prefabs")]
        public static void Verify()
        {
            RequireEditMode();
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            var report = new StringBuilder("Phase 1 Unity validation\n");
            report.AppendLine("Pipeline: " + (GraphicsSettings.currentRenderPipeline != null ? GraphicsSettings.currentRenderPipeline.GetType().Name : "Built-in"));
            foreach (var entry in ReadManifest())
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + entry.name + ".prefab");
                if (prefab == null) throw new InvalidOperationException("Missing prefab: " + entry.name);
                var root = UnityEngine.Object.Instantiate(prefab);
                try
                {
                    root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    Check(root, entry, material);
                    var bounds = GetBounds(root);
                    report.AppendLine(entry.name + " PASS metres=" + bounds.size.ToString("F4") + " bottom=" + bounds.min.y.ToString("F5") + " UVs/normals/material/collider=OK");
                    Capture(root, entry.name);
                }
                finally { UnityEngine.Object.DestroyImmediate(root); }
            }
            report.AppendLine("PASS: 22/22 prefabs");
            File.WriteAllText("Tools/Gameplay/Blender/Loot/Unity_Verification.txt", report.ToString());
        }

        private static void Capture(GameObject model, string name)
        {
            Directory.CreateDirectory(Captures);
            var preview = EditorSceneManager.NewPreviewScene();
            var previous = RenderTexture.active;
            RenderTexture target = null;
            Texture2D image = null;
            try
            {
                SceneManager.MoveGameObjectToScene(model, preview);
                var camera = new GameObject("Loot preview camera").AddComponent<Camera>();
                SceneManager.MoveGameObjectToScene(camera.gameObject, preview);
                camera.cameraType = CameraType.Preview;
                camera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(preview);
                camera.enabled = false;
                camera.orthographic = true;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.045f, .061f, .075f, 0);
                camera.nearClipPlane = .01f;
                camera.farClipPlane = 40;
                camera.aspect = 1;
                Bounds bounds = GetBounds(model);
                Vector3 direction = new Vector3(2.7f, 1.7f, -3.3f).normalized;
                camera.transform.SetPositionAndRotation(bounds.center + direction * 6, Quaternion.LookRotation(-direction));
                Vector3 extent = Vector3.zero;
                for (int x = -1; x <= 1; x += 2)
                    for (int y = -1; y <= 1; y += 2)
                        for (int z = -1; z <= 1; z += 2)
                        {
                            Vector3 corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3(x, y, z));
                            Vector3 local = camera.transform.InverseTransformPoint(corner);
                            extent.x = Mathf.Max(extent.x, Mathf.Abs(local.x));
                            extent.y = Mathf.Max(extent.y, Mathf.Abs(local.y));
                        }
                camera.orthographicSize = Mathf.Max(extent.x, extent.y) * 1.20f;
                var key = new GameObject("Key").AddComponent<Light>();
                SceneManager.MoveGameObjectToScene(key.gameObject, preview);
                key.type = LightType.Directional;
                key.intensity = 2.5f;
                key.transform.rotation = Quaternion.Euler(38, -28, 0);
                var fill = new GameObject("Fill").AddComponent<Light>();
                SceneManager.MoveGameObjectToScene(fill.gameObject, preview);
                fill.type = LightType.Directional;
                fill.intensity = .9f;
                fill.color = new Color(.70f, .83f, 1);
                fill.transform.rotation = Quaternion.Euler(24, 140, 0);
                target = new RenderTexture(512, 512, 24, RenderTextureFormat.ARGB32);
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image = new Texture2D(512, 512, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(0, 0, 512, 512), 0, 0);
                image.Apply();
                File.WriteAllBytes(Captures + name + ".png", image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                if (image != null) UnityEngine.Object.DestroyImmediate(image);
                if (target != null) { target.Release(); UnityEngine.Object.DestroyImmediate(target); }
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        [MenuItem("Tools/Project Test/Loot/3 - Create Showcase Scene")]
        public static void Showcase()
        {
            RequireEditMode();
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var showcase = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int index = 0;
            foreach (var entry in ReadManifest())
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + entry.name + ".prefab");
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, showcase);
                instance.transform.position = new Vector3((index % 4 - 1.5f) * 2.1f, 0, index / 4 * 2.2f);
                index++;
            }
            var light = new GameObject("Studio Key").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 2;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(48, -22, 0);
            var camera = new GameObject("Loot Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(10, 14, -12);
            camera.transform.LookAt(new Vector3(0, .3f, 5.2f));
            camera.orthographic = true;
            camera.orthographicSize = 8;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.065f, .085f, .10f);
            camera.nearClipPlane = .01f;
            camera.farClipPlane = 100;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.32f, .37f, .42f);
            EditorSceneManager.SaveScene(showcase, "Assets/Scenes/LootShowcase.unity");
            if (SceneView.lastActiveSceneView != null)
                SceneView.lastActiveSceneView.LookAt(new Vector3(0, .4f, 5.2f), camera.transform.rotation, 13, true);
            Debug.Log("Loot showcase saved with all 22 prefabs at real scale.");
        }
    }
}
