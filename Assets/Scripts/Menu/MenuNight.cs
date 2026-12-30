using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectTest.Menu
{
    internal sealed class MenuNight : MonoBehaviour
    {
        Transform stage;
        Material sky, metal, flame, glow;
        Mesh frame;
        Texture2D halo;
        Light lantern;

        public void Build(Transform anchor)
        {
            stage = anchor;
            sky = new Material(Resources.Load<Shader>("Menu/NightSky")) { name = "Mirskoy moonlight" };
            sky.SetVector("_MoonDirection", stage.TransformDirection(new Vector3(-.012f, .159f, 1f)));
            Point("Porch key", new Vector3(-1.08f, 1.59f, -1.13f), new Color(1f, .86f, .74f), 2.45f, 3.15f);
            Point("Blue rim", new Vector3(.56f, 1.63f, .86f), new Color(.39f, .69f, 1f), 2.15f, 2.35f);
            BuildLantern();
            foreach (var r in stage.root.GetComponentsInChildren<MeshRenderer>())
            {
                if (r.name != "Village") continue;
                var m = r.sharedMaterial;
                if (m.name == "C8_WorkLight") Emit(m, new Color(3.8f, 1.4f, .44f));
                if (m.name == "NF_CloudGlass") Emit(m, new Color(.34f, .115f, .03f));
                if (m.name == "NF_WS03Glaze") Emit(m, new Color(.023f, .047f, .083f));
            }
        }

        public void Apply(Light sun)
        {
            sun.transform.rotation = Quaternion.LookRotation(stage.TransformDirection(new Vector3(.22f, -.58f, -1f)));
            sun.color = new Color(.47f, .68f, 1f);
            sun.intensity = .54f;
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.28f, .39f, .59f);
            RenderSettings.ambientEquatorColor = new Color(.16f, .23f, .34f);
            RenderSettings.ambientGroundColor = new Color(.085f, .10f, .15f);
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.reflectionIntensity = .17f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(.17f, .265f, .365f);
            RenderSettings.fogDensity = .018f;
        }

        Light Point(string label, Vector3 at, Color color, float power, float radius)
        {
            var light = new GameObject(label).AddComponent<Light>();
            light.transform.SetParent(stage, false);
            light.transform.localPosition = at;
            light.type = LightType.Point;
            light.color = color;
            light.intensity = power;
            light.range = radius;
            light.shadows = LightShadows.None;
            return light;
        }

        static void Emit(Material m, Color color)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color);
        }

        void BuildLantern()
        {
            var lamp = new GameObject("Storm lantern").transform;
            lamp.SetParent(stage, false);
            lamp.localPosition = new Vector3(.72f, .09f, -.30f);
            lamp.localRotation = Quaternion.Euler(0, 25, 0);
            metal = MenuGeometry.Material("Gunmetal", new Color(.19f, .19f, .17f), .68f);
            frame = LanternFrame();
            lamp.gameObject.AddComponent<MeshFilter>().sharedMesh = frame;
            lamp.gameObject.AddComponent<MeshRenderer>().sharedMaterial = metal;
            flame = MenuGeometry.Material("Lamp glass", new Color(1, .58f, .24f));
            Emit(flame, new Color(4.5f, 1.56f, .27f));
            var center = new Vector3(0, .143f, 0);
            var glass = MenuGeometry.Part(lamp, "Chimney", PrimitiveType.Sphere, center, new Vector3(.102f, .224f, .102f), flame);
            glass.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            lantern = Point("Wick", lamp.localPosition + center, new Color(1, .555f, .235f), .175f, 1.65f);

            // A transparent halo keeps the glass luminous on devices without HDR bloom.
            halo = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                float d = (new Vector2(x - 31.5f, y - 31.5f) / 31.5f).sqrMagnitude;
                halo.SetPixel(x, y, new Color(1, .53f, .18f, .40f * Mathf.Exp(-d * 18) + .105f * Mathf.Exp(-d * 5)));
            }
            halo.Apply(false, true);
            glow = new Material(Shader.Find("Sprites/Default")) { name = "Lantern aura", mainTexture = halo };
            var aura = MenuGeometry.Part(lamp, "Warm haze", PrimitiveType.Quad, center + Vector3.back * .076f, Vector3.one * .68f, glow);
            aura.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static Mesh LanternFrame()
        {
            var points = new List<Vector3>();
            var faces = new List<int>();
            void Tube(Vector3 a, Vector3 b, float ra, float rb, int sides = 18)
            {
                int start = points.Count;
                Vector3 axis = (b - a).normalized;
                Vector3 x = Vector3.Cross(Vector3.forward, axis).normalized;
                Vector3 y = Vector3.Cross(axis, x);
                for (int i = 0; i < sides; ++i)
                {
                    float t = i * 2f * Mathf.PI / sides;
                    Vector3 n = x * Mathf.Cos(t) + y * Mathf.Sin(t);
                    points.Add(a + n * ra);
                    points.Add(b + n * rb);
                    int j = start + i*2, k = start + ((i+1)%sides)*2;
                    faces.Add(j); faces.Add(k); faces.Add(j+1);
                    faces.Add(k); faces.Add(k+1); faces.Add(j+1);
                }
            }
            void Ring(float bottom, float top, float r0, float r1) => Tube(Vector3.up * bottom, Vector3.up * top, r0, r1);
            Ring(0, .015f, .075f, .075f);
            Ring(.015f, .06f, .075f, .044f);
            Ring(.06f, .074f, .058f, .058f);
            Ring(.21f, .22f, .075f, .075f);
            Ring(.22f, .246f, .075f, .034f);
            Ring(.246f, .267f, .034f, .034f);
            Ring(.267f, .275f, .04f, .001f);
            for (int i = 0; i < 6; ++i)
            {
                Vector3 radial = Quaternion.Euler(0, 60*i, 0) * Vector3.right * .055f;
                float width = i%3 == 0 ? .006f : .002f;
                Tube(radial + Vector3.up * .067f, radial + Vector3.up * .216f, width, width, 6);
            }
            Vector3 hoop(float t) => new Vector3(.069f * Mathf.Cos(t), .219f + .144f * Mathf.Sin(t), 0);
            for (int i = 0; i < 12; ++i)
                Tube(hoop(i*Mathf.PI/12), hoop((i+1)*Mathf.PI/12), .003f, .003f, 6);
            var mesh = new Mesh { name = "Lantern cage" };
            mesh.SetVertices(points);
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            return mesh;
        }

        void Update()
        {
            float t = Time.unscaledTime;
            lantern.intensity = .173f + .009f * Mathf.Sin(t * 5.6f) + .004f * Mathf.Sin(t * 9.4f);
        }

        void OnDestroy()
        {
            Destroy(frame);
            Destroy(halo);
            Destroy(glow);
            Destroy(flame);
            Destroy(metal);
            Destroy(sky);
        }
    }
}
