using System.Collections.Generic;
using UnityEngine;

namespace ProjectTest.Menu
{
    public static class MenuGeometry
    {
        public static Material Material(string name, Color color, float metallic = 0f)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var material = new Material(shader) { name = name, color = color };
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", 0.35f);
            return material;
        }

        public static GameObject Part(Transform parent, string name, PrimitiveType type,
            Vector3 position, Vector3 scale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = material;
            Collider collider = part.GetComponent<Collider>();
            if (collider != null) Object.Destroy(collider);
            return part;
        }

        public static void SetLayer(GameObject root, int layer)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = layer;
        }

        public static Mesh Extrude(Vector2[] outline, float depth)
        {
            float area = 0;
            for (int i = 0; i < outline.Length; i++)
            {
                Vector2 a = outline[i], b = outline[(i + 1) % outline.Length];
                area += a.x * b.y - b.x * a.y;
            }
            if (area < 0) { outline = (Vector2[])outline.Clone(); System.Array.Reverse(outline); }
            // Convex outlines are used for the axe's steel head and cutting edge.
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            void Triangle(Vector3 a, Vector3 b, Vector3 c)
            {
                int start = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
            }
            for (int i = 1; i < outline.Length - 1; i++)
            {
                Triangle(new Vector3(outline[0].x, outline[0].y, -depth / 2),
                    new Vector3(outline[i + 1].x, outline[i + 1].y, -depth / 2),
                    new Vector3(outline[i].x, outline[i].y, -depth / 2));
                Triangle(new Vector3(outline[0].x, outline[0].y, depth / 2),
                    new Vector3(outline[i].x, outline[i].y, depth / 2),
                    new Vector3(outline[i + 1].x, outline[i + 1].y, depth / 2));
            }
            for (int i = 0; i < outline.Length; i++)
            {
                Vector2 a = outline[i], b = outline[(i + 1) % outline.Length];
                var af = new Vector3(a.x, a.y, -depth / 2); var ab = new Vector3(a.x, a.y, depth / 2);
                var bf = new Vector3(b.x, b.y, -depth / 2); var bb = new Vector3(b.x, b.y, depth / 2);
                Triangle(af, bf, bb); Triangle(af, bb, ab);
            }
            var mesh = new Mesh { name = "Extruded axe geometry" };
            mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        public static GameObject Axe(Transform parent)
        {
            var axe = new GameObject("3D Axe embedded in title");
            axe.transform.SetParent(parent, false);
            var wood = Material("Axe / weathered wood", new Color(0.3f, 0.16f, 0.065f));
            var steel = Material("Axe / forged steel", new Color(0.28f, 0.32f, 0.36f), 0.85f);
            var edge = Material("Axe / sharpened edge", new Color(0.68f, 0.71f, 0.7f), 0.9f);
            var wrap = Material("Axe / grip", new Color(0.075f, 0.06f, 0.045f));
            Part(axe.transform, "Wooden handle", PrimitiveType.Cylinder, new Vector3(0, -0.5f, 0), new Vector3(0.08f, 0.65f, 0.065f), wood);
            for (int i = 0; i < 7; i++)
                Part(axe.transform, "Leather grip", PrimitiveType.Cylinder, new Vector3(0, -0.95f + i * 0.038f, 0),
                    new Vector3(0.09f, 0.012f, 0.08f), wrap);
            CreateBlade("Forged head", new[] { new Vector2(-0.15f, 0.19f), new Vector2(0.55f, 0.4f),
                new Vector2(0.68f, -0.18f), new Vector2(-0.15f, -0.08f) }, 0.12f, steel);
            CreateBlade("Bright cutting edge", new[] { new Vector2(0.55f, 0.4f), new Vector2(0.61f, 0.43f),
                new Vector2(0.74f, -0.2f), new Vector2(0.68f, -0.18f) }, 0.125f, edge);
            Part(axe.transform, "Steel socket", PrimitiveType.Cube, Vector3.zero, new Vector3(0.15f, 0.27f, 0.17f), steel);
            return axe;

            void CreateBlade(string name, Vector2[] points, float depth, Material material)
            {
                var blade = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                blade.transform.SetParent(axe.transform, false);
                blade.GetComponent<MeshFilter>().sharedMesh = Extrude(points, depth);
                blade.GetComponent<MeshRenderer>().sharedMaterial = material;
            }
        }
    }
}
