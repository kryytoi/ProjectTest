using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace ProjectTest.Menu
{
    // One draw per item. Vertex alpha selects the user dye; UV1 carries metal and gloss
    // (negative gloss selects the cracked hide channel instead of the woven channel).
    internal readonly struct Finish
    {
        internal readonly Color Color;
        internal readonly Vector2 Surface;
        internal Finish(int rgb, float gloss = .19f, float metal = 0, bool dye = false)
        {
            Color c = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, (byte)(dye ? 255 : 0));
            Color = QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;
            Surface = new Vector2(metal, gloss);
        }
        internal static readonly Finish Cloth = new(0xffffff, dye:true);
        internal static readonly Finish Seam = new(0xc2bfb8, dye:true);
        internal static readonly Finish Brass = new(0xba9361, .57f, .76f);
        internal static readonly Finish Steel = new(0x665e52, .53f, .78f);
        internal static readonly Finish Thread = new(0xc9aa77);
        internal static readonly Finish Hide = new(0x633d26, -.34f);
        internal static readonly Finish Edge = new(0x97623e, -.28f);
        internal static readonly Finish Dark = new(0x30241d, -.25f);
    }

    /// <summary>Lofts in millimetres, with shared row normals and distance-based textile UVs.</summary>
    internal sealed class TrailMesh
    {
        internal const float Turn = PI * 2;
        internal readonly List<Vector3> Points = new();
        private readonly List<Color32> colors = new();
        private readonly List<Vector2> uv = new(), finish = new();
        private readonly List<int> triangles = new();
        private readonly List<(int a, int b)> seams = new();

        internal static float Round(float v, float power) => Sign(v) * Pow(Abs(v), power);

        internal void Grid(Finish fabric, int cols, int rows, Func<float,int,Vector3> point,
            bool loop = false, bool flip = false, Func<float,int,float> shading = null)
        {
            int stride = cols + 1;
            float height = 0;
            for (int row = 0; row <= rows; row++)
            {
                int start = Points.Count;
                float width = 0;
                for (int i = 0; i <= cols; i++)
                {
                    float u = (float)i / cols;
                    Vector3 p = point(loop && i == cols ? 0 : u, row);
                    int at = Points.Count;
                    if (i > 0) width += Vector3.Distance(Points[at - 1], p);
                    if (row > 0 && i == 0) height += Vector3.Distance(Points[at - stride], p);
                    Points.Add(p);
                    uv.Add(new Vector2(width, height) / 245f);
                    finish.Add(fabric.Surface);
                    Color c = fabric.Color;
                    float light = shading?.Invoke(u, row) ?? 1f;
                    colors.Add(new Color(c.r * light, c.g * light, c.b * light, c.a));
                    if (row == 0 || i == 0) continue;
                    int a = at - stride - 1, b = flip ? at - 1 : at - stride, d = flip ? at - stride : at - 1;
                    triangles.Add(a); triangles.Add(b); triangles.Add(at);
                    triangles.Add(a); triangles.Add(at); triangles.Add(d);
                }
                if (loop) seams.Add((start, start + cols));
            }
        }

        // Rounded padded panel; its local front is +Z. The first and last rings close the ends.
        internal void Pad(Finish fabric, Vector3 center, Vector3 size, Quaternion rotation,
            float taper = 0, float rumple = 0, int sides = 12)
        {
            Vector3 radius = size * .5f;
            Grid(fabric, sides, 6, (u, i) =>
            {
                float a = u * Turn;
                float h = i switch { 0 or 1 => -1, 2 => -.83f, 3 => 0, 4 => .83f, _ => 1 };
                float t = i switch { 0 or 6 => .01f, 1 or 5 => .86f, 3 => 1.02f, _ => 1 };
                float x = Round(Sin(a), .46f) * radius.x * t * (1 + h * taper);
                float z = Round(Cos(a), .46f) * radius.z * t;
                float wrinkle = rumple * t * Sin(5*a + 1.5f*i);
                return center + rotation * new Vector3(x, h * radius.y + wrinkle, z + wrinkle * .64f);
            }, true, shading: (u,i) => i switch { 0 or 1 => .56f, 2 => .81f, 4 => 1.08f, _ => .96f });
        }

        internal void Cord(Finish fabric, float radius, params Vector3[] path) =>
            Strap(fabric, radius * 2, radius * 2, Vector3.zero, path, 6);

        internal void Strap(Finish fabric, float width, float thickness, Vector3 across, Vector3[] path, int sides = 8)
        {
            var wide = new Vector3[path.Length];
            var normal = new Vector3[path.Length];
            for (int i = 0; i < path.Length; i++)
            {
                Vector3 dir = (path[Min(i+1,path.Length-1)] - path[Max(i-1,0)]).normalized;
                if (i == 0 && across == Vector3.zero) across = Abs(dir.y) > .85f ? Vector3.right : Vector3.up;
                if (Vector3.Cross(across, dir).sqrMagnitude < .0001f) across = Vector3.forward;
                normal[i] = Vector3.Cross(across, dir).normalized;
                wide[i] = across = Vector3.Cross(dir, normal[i]);
            }
            float power = width > thickness * 1.25f ? .45f : 1f;
            Grid(fabric, sides, path.Length - 1, (u,i) => path[i]
                + wide[i] * (.5f * width * Round(Sin(u*Turn),power))
                + normal[i] * (.5f * thickness * Round(Cos(u*Turn),power)), true);
        }

        internal void Stitches(Vector3 a, Vector3 b, float pitch = 9)
        {
            int count = Max(1,RoundToInt(Vector3.Distance(a,b)/pitch));
            for (int i = 0; i < count; i++)
                Strap(Finish.Thread, 1.7f, 1.7f, Vector3.zero, new[] {
                    Vector3.Lerp(a,b,(i+.15f)/count), Vector3.Lerp(a,b,(i+.78f)/count) }, 4);
        }

        internal Mesh Bake(string name, Vector3 origin = default)
        {
            var mesh = new Mesh { name = "Trail wear / " + name };
            var vertices = new Vector3[Points.Count];
            for (int i = 0; i < Points.Count; i++) vertices[i] = (Points[i] - origin) * .001f;
            mesh.vertices = vertices;
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, finish);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            Vector3[] normals = mesh.normals;
            foreach (var (a,b) in seams) normals[a] = normals[b] = (normals[a] + normals[b]).normalized;
            mesh.normals = normals;
            mesh.RecalculateTangents();
            return mesh;
        }

        // Seamless, mipmapped grain. R: cross twill, G: oil-darkened hide, BA: slopes.
        internal static Texture2D Grain()
        {
            const int n = 192;
            var tex = new Texture2D(n,n,TextureFormat.RGBA32,true,true) { name = "Trail wear / grain", anisoLevel = 2 };
            var pixels = new Color32[n*n];
            var random = new System.Random(725);
            var noise = new float[n*n];
            for (int i=0; i<noise.Length; i++) noise[i] = (float)random.NextDouble() - .5f;
            float GrainAt(int x,int y,int size)
            {
                int i = x / size, j = y / size, period = n/size;
                float Sample(int a,int b) => noise[(a % period) + (b % period) * n];
                float f = (x % size) / (float)size;
                return Lerp(Lerp(Sample(i,j),Sample(i+1,j),f), Lerp(Sample(i,j+1),Sample(i+1,j+1),f), (y%size)/(float)size);
            }
            for (int y=0; y<n; y++)
            for (int x=0; x<n; x++)
            {
                int i = y*n+x;
                float mottling = GrainAt(x,y,24) * .36f + GrainAt(x,y,8) * .29f;
                float fibre = noise[i] * .31f + GrainAt(x,y,3) * .28f;
                float twill = Sin((x+y) * Turn/6) * .075f + Cos(x*PI) * .052f + Sin(y*Turn/3) * .055f;
                float crease = Max(0,1-Abs(GrainAt(x,y,12)+fibre*.13f)*24);
                pixels[i] = new Color(.5f + mottling + fibre + twill, .54f + mottling + fibre - crease*.31f,
                    .5f + fibre + twill, .5f + noise[(i+1)%noise.Length]*.45f - twill);
            }
            tex.SetPixels32(pixels);
            tex.Apply(true,true);
            return tex;
        }
    }
}
