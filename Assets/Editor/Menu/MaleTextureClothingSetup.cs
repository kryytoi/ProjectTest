using System;
using System.Collections.Generic;
using ProjectTest.Mobile;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectTest.Menu.Editor
{
    public static class MaleTextureClothingSetup
    {
        private const string Folder = "Assets/Resources/GameMenu/MaleClothing/";
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private static readonly string[] Models = { "Assets/male.obj", "Assets/Resources/GameMenu/PlayerModel.obj" };

        [MenuItem("Project Test/Clothing/Apply texture clothing to male")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Apply saved texture clothing outside Play mode.");

            ImportTexture(Folder + "Male_Outfit.png", true, false, true);
            ImportTexture(Folder + "Male_ClothingMask.png", false, false, true);
            ImportTexture(Folder + "Male_BodyRegions.png", false, true, false);
            Shader shader = Shader.Find("ProjectTest/Male Texture Clothing");
            if (shader == null || !shader.isSupported) throw new InvalidOperationException("The male clothing shader did not compile.");
            Material[] materials = CreateMaterials(shader);

            Texture2D regions = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "Male_BodyRegions.png");
            var partitions = new Dictionary<string, Mesh>();
            foreach (string path in Models)
            {
                ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) continue;
                if (!importer.isReadable) { importer.isReadable = true; importer.SaveAndReimport(); }
                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>(true))
                {
                    Mesh source = filter.sharedMesh;
                    if (source == null || source.vertexCount < 1000) continue;
                    string assetPath = Folder + (path == Models[0] ? "Male_BodyParts.asset" : "PlayerModel_BodyParts.asset");
                    Mesh copy = MaleTextureClothing.PartitionMesh(source, regions);
                    Mesh saved = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
                    if (saved == null) { AssetDatabase.CreateAsset(copy, assetPath); saved = copy; }
                    else { EditorUtility.CopySerialized(copy, saved); UnityEngine.Object.DestroyImmediate(copy); EditorUtility.SetDirty(saved); }
                    partitions[path] = saved;
                    ValidatePartition(source, saved);
                }
            }
            AssetDatabase.SaveAssets();

            Scene previous = SceneManager.GetActiveScene();
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                int updatedBodies = 0;
                foreach (GameObject root in scene.GetRootGameObjects())
                    foreach (Transform candidate in root.GetComponentsInChildren<Transform>(true))
                    {
                        Transform modelRoot = candidate;
                        if (!candidate.name.Equals("male", StringComparison.OrdinalIgnoreCase))
                        {
                            MobilePlayerController controller = candidate.GetComponent<MobilePlayerController>();
                            if (controller == null) continue;
                            modelRoot = controller.VisualRoot;
                        }
                        var targets = new List<Renderer>();
                        foreach (MeshFilter filter in modelRoot.GetComponentsInChildren<MeshFilter>(true))
                        {
                            Renderer renderer = filter.GetComponent<Renderer>();
                            Mesh source = filter.sharedMesh;
                            if (renderer == null || source == null) continue;
                            string sourcePath = AssetDatabase.GetAssetPath(source);
                            if (partitions.TryGetValue(sourcePath, out Mesh partition))
                            {
                                Undo.RecordObject(filter, "Divide male texture regions");
                                filter.sharedMesh = partition;
                            }
                            else if (!source.name.Contains(MaleTextureClothing.MeshSuffix)) continue;
                            Undo.RecordObject(renderer, "Apply male texture clothing");
                            renderer.sharedMaterials = materials;
                            PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
                            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                            EditorUtility.SetDirty(filter); EditorUtility.SetDirty(renderer);
                            targets.Add(renderer);
                        }
                        if (targets.Count == 0) continue;
                        MaleTextureClothing clothing = modelRoot.GetComponent<MaleTextureClothing>();
                        if (clothing == null) clothing = Undo.AddComponent<MaleTextureClothing>(modelRoot.gameObject);
                        Undo.RecordObject(clothing, "Configure texture wardrobe");
                        clothing.ConfigureRenderers(targets.ToArray());
                        clothing.SetEquipped(GamePreferences.Equipped("Shirt"), GamePreferences.Equipped("Pants"), GamePreferences.Equipped("Shoes"));
                        PrefabUtility.RecordPrefabInstancePropertyModifications(clothing);
                        EditorUtility.SetDirty(clothing);
                        updatedBodies++;
                    }
                if (updatedBodies == 0) throw new InvalidOperationException("No male body was found in SampleScene.");
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save SampleScene.");
                AssetDatabase.SaveAssets();
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            }
            Debug.Log("Male texture clothing saved: Shirt, Pants, Shoes and Head material regions.");
        }

        private static void ImportTexture(string path, bool srgb, bool readable, bool mipmaps)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Missing clothing texture: " + path);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = srgb;
            importer.isReadable = readable;
            importer.mipmapEnabled = mipmaps;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = readable ? FilterMode.Point : FilterMode.Bilinear;
            importer.maxTextureSize = 2048;
            importer.textureCompression = srgb ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        private static Material[] CreateMaterials(Shader shader)
        {
            var result = new Material[4];
            string[] names = { "Male_Shirt", "Male_Pants", "Male_Shoes", "Male_Head" };
            Texture2D skin = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/texturemale/FuseModel_Body_Diffuse.png");
            Texture2D outfit = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "Male_Outfit.png");
            Texture2D mask = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "Male_ClothingMask.png");
            for (int index = 0; index < result.Length; index++)
            {
                string path = Folder + names[index] + ".mat";
                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
                material.name = names[index]; material.shader = shader;
                material.DisableKeyword("_SHIRTENABLED_ON"); material.DisableKeyword("_PANTSENABLED_ON"); material.DisableKeyword("_SHOESENABLED_ON");
                material.SetTexture("_BaseMap", skin);
                material.SetTexture("_OutfitMap", outfit);
                material.SetTexture("_ClothingMask", mask);
                material.SetColor("_BaseColor", Color.white);
                material.SetFloat("_ShirtEnabled", 1); material.SetFloat("_PantsEnabled", 1); material.SetFloat("_ShoesEnabled", 1);
                EditorUtility.SetDirty(material);
                result[index] = material;
            }
            return result;
        }

        private static void ValidatePartition(Mesh source, Mesh partition)
        {
            int indices = 0;
            for (int index = 0; index < partition.subMeshCount; index++) indices += (int)partition.GetIndexCount(index);
            if (partition.subMeshCount != 4 || partition.vertexCount != source.vertexCount || indices != source.triangles.Length)
                throw new InvalidOperationException("Dividing the male regions changed the body geometry.");
        }
    }
}
