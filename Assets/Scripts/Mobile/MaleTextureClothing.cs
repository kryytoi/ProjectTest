using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectTest.Mobile
{
    /// <summary>Original skin and dyed underlayer, also used as the distant outfit LOD.</summary>
    [DisallowMultipleComponent]
    public sealed class MaleTextureClothing : MonoBehaviour
    {
        public const string ResourceFolder = "GameMenu/MaleClothing/";
        public const string MeshSuffix = " [texture clothing]";
        public enum BodyPart { Shirt, Pants, Shoes, Head }

        [Header("Texture clothing")]
        [SerializeField] private bool shirtEquipped = true;
        [SerializeField] private bool pantsEquipped = true;
        [SerializeField] private bool shoesEquipped = true;
        [SerializeField] private Renderer[] bodyRenderers = Array.Empty<Renderer>();

        private static readonly int ShirtEnabled = Shader.PropertyToID("_ShirtEnabled");
        private static readonly int PantsEnabled = Shader.PropertyToID("_PantsEnabled");
        private static readonly int ShoesEnabled = Shader.PropertyToID("_ShoesEnabled");
        private static readonly int ShirtTint = Shader.PropertyToID("_ShirtTint");
        private static readonly int PantsTint = Shader.PropertyToID("_PantsTint");
        private static readonly int ShoesTint = Shader.PropertyToID("_ShoesTint");
        private Vector4 shirtTint = Vector4.one, pantsTint = Vector4.one, shoesTint = Vector4.one;
        private readonly List<Mesh> ownedMeshes = new List<Mesh>();
        private MaterialPropertyBlock properties;

        public Renderer[] BodyRenderers => bodyRenderers;

        public void Bind(Transform model)
        {
            if (model == null) return;
            if (bodyRenderers != null && bodyRenderers.Length > 0)
            {
                Refresh();
                return;
            }

            Texture2D regions = Resources.Load<Texture2D>(ResourceFolder + "Male_BodyRegions");
            Material[] materials = LoadMaterials();
            if (regions == null || Array.Exists(materials, material => material == null))
            {
                Debug.LogError("Male texture clothing assets are missing. Run Project Test/Clothing/Apply texture clothing to male.", this);
                return;
            }

            var targets = new List<Renderer>();
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                var skinned = renderer as SkinnedMeshRenderer;
                MeshFilter filter = renderer.GetComponent<MeshFilter>();
                Mesh source = skinned != null ? skinned.sharedMesh : filter != null ? filter.sharedMesh : null;
                if (source == null || IsAccessory(renderer.transform, model)) continue;

                if (source.vertexCount > 1000)
                {
                    if (!source.isReadable)
                    {
                        Debug.LogError("Enable Read/Write on the male model before dividing its texture regions.", renderer);
                        continue;
                    }
                    if (!source.name.Contains(MeshSuffix))
                    {
                        Mesh partition = PartitionMesh(source, regions);
                        ownedMeshes.Add(partition);
                        if (skinned != null) skinned.sharedMesh = partition;
                        else filter.sharedMesh = partition;
                    }
                    renderer.sharedMaterials = materials;
                }
                else
                {
                    // The separate eye and mouth meshes also use the original face atlas.
                    renderer.sharedMaterials = new[] { materials[(int)BodyPart.Head] };
                }
                targets.Add(renderer);
            }
            ConfigureRenderers(targets.ToArray());
        }

        public static Material[] LoadMaterials()
        {
            return new[]
            {
                Resources.Load<Material>(ResourceFolder + "Male_Shirt"),
                Resources.Load<Material>(ResourceFolder + "Male_Pants"),
                Resources.Load<Material>(ResourceFolder + "Male_Shoes"),
                Resources.Load<Material>(ResourceFolder + "Male_Head")
            };
        }

        /// <summary>Only triangle indices change. Vertices, UVs, weights and bind poses are retained.</summary>
        public static Mesh PartitionMesh(Mesh source, Texture2D regions)
        {
            if (source == null || !source.isReadable || regions == null || !regions.isReadable)
                throw new ArgumentException("The source mesh and region texture must be readable.");
            Vector2[] uv = source.uv;
            if (uv.Length != source.vertexCount)
                throw new ArgumentException("The male mesh must retain its original UV coordinates.");
            int[] triangles = source.triangles;
            var parts = new[] { new List<int>(), new List<int>(), new List<int>(), new List<int>() };
            Color32[] labels = regions.GetPixels32();
            int width = regions.width, height = regions.height;
            for (int index = 0; index < triangles.Length; index += 3)
            {
                Vector2 center = (uv[triangles[index]] + uv[triangles[index + 1]] + uv[triangles[index + 2]]) / 3f;
                int x = Mathf.Clamp(Mathf.FloorToInt(center.x * width), 0, width - 1);
                int y = Mathf.Clamp(Mathf.FloorToInt(center.y * height), 0, height - 1);
                Color32 label = labels[y * width + x];
                int part = label.r > 200 && label.g > 200 && label.b > 200 ? (int)BodyPart.Head
                    : label.b > label.r && label.b > label.g ? (int)BodyPart.Shoes
                    : label.g > label.r ? (int)BodyPart.Pants : (int)BodyPart.Shirt;
                parts[part].Add(triangles[index]);
                parts[part].Add(triangles[index + 1]);
                parts[part].Add(triangles[index + 2]);
            }
            Mesh result = Instantiate(source);
            result.name = source.name + MeshSuffix;
            result.subMeshCount = 4;
            for (int part = 0; part < parts.Length; part++) result.SetTriangles(parts[part], part, false);
            result.bounds = source.bounds;
            return result;
        }

        public void ConfigureRenderers(Renderer[] renderers)
        {
            bodyRenderers = renderers ?? Array.Empty<Renderer>();
            Refresh();
        }

        public void SetOutfit(Color shirt, Color pants, Color shoes)
        {
            shirtTint = FabricTint(shirt, new Color(.57f, .515f, .375f));
            pantsTint = FabricTint(pants, new Color(.175f, .195f, .205f));
            shoesTint = FabricTint(shoes, new Color(.165f, .145f, .12f));
            SetEquipped(shirt.a > 0, pants.a > 0, shoes.a > 0);
        }

        // Remove the base dye in Male_Outfit while retaining its seams, shading and fabric weave.
        private static Vector4 FabricTint(Color target, Color baked)
        {
            if (QualitySettings.activeColorSpace == ColorSpace.Linear)
            {
                target = target.linear;
                baked = baked.linear;
            }
            return new Vector4(target.r / baked.r, target.g / baked.g, target.b / baked.b, 1);
        }

        public void SetEquipped(bool shirt, bool pants, bool shoes)
        {
            shirtEquipped = shirt;
            pantsEquipped = pants;
            shoesEquipped = shoes;
            Refresh();
        }

        private void Refresh()
        {
            if (bodyRenderers == null) return;
            if (properties == null) properties = new MaterialPropertyBlock();
            foreach (Renderer renderer in bodyRenderers)
            {
                if (renderer == null) continue;
                properties.Clear();
                renderer.GetPropertyBlock(properties);
                properties.SetFloat(ShirtEnabled, shirtEquipped ? 1 : 0);
                properties.SetFloat(PantsEnabled, pantsEquipped ? 1 : 0);
                properties.SetFloat(ShoesEnabled, shoesEquipped ? 1 : 0);
                properties.SetVector(ShirtTint, shirtTint);
                properties.SetVector(PantsTint, pantsTint);
                properties.SetVector(ShoesTint, shoesTint);
                renderer.SetPropertyBlock(properties);
            }
        }

        private static bool IsAccessory(Transform node, Transform model)
        {
            for (Transform current = node; current != null && current != model; current = current.parent)
                if (current.name is "Backpack" or "Glasses" or "Shirt" or "Pants" or "Shoes")
                    return true;
            return false;
        }

        private void Awake() => Refresh();
        private void OnValidate() => Refresh();

        private void OnDestroy()
        {
            foreach (Mesh mesh in ownedMeshes)
                if (mesh != null)
                {
                    if (Application.isPlaying) Destroy(mesh);
                    else DestroyImmediate(mesh);
                }
        }
    }
}
