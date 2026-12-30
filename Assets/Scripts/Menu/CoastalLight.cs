using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace ProjectTest.Menu
{
    public sealed class CoastalLight : MonoBehaviour
    {
        public static CoastalLight Active { get; private set; }

        Volume postVolume;
        VolumeProfile runtimeProfile;
        Material runtimeSkybox;
        static bool hookRegistered;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (!hookRegistered)
            {
                SceneManager.sceneLoaded += OnSceneLoaded;
                hookRegistered = true;
            }
            Ensure().Configure();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Ensure().Configure();
        }

        public static CoastalLight Ensure()
        {
            if (Active) return Active;
            var existing = FindAnyObjectByType<CoastalLight>();
            if (existing)
            {
                Active = existing;
                return existing;
            }
            var go = new GameObject("CoastalLight");
            return go.AddComponent<CoastalLight>();
        }

        void Awake()
        {
            if (Active && Active != this)
            {
                Destroy(gameObject);
                return;
            }
            Active = this;
        }

        void OnEnable()
        {
            if (!Active) Active = this;
        }

        void Start()
        {
            Configure();
        }

        MenuNight menuNight;

        public void BindMenuNight(Transform stage)
        {
            if (!menuNight)
            {
                menuNight = stage.gameObject.AddComponent<MenuNight>();
                menuNight.Build(stage);
            }
            Configure();
        }

        public void Configure()
        {
            ConfigureSun();
            if (menuNight) menuNight.Apply(RenderSettings.sun);
            else
            {
                ConfigureAmbientAndFog();
                ConfigureSkybox();
            }
            ConfigurePostProcessing();
            ConfigureCamera();
        }

        void ConfigureSun()
        {
            Light sun = RenderSettings.sun;
            if (!sun || sun.type != LightType.Directional)
            {
                var lights = FindObjectsByType<Light>();
                for (int i = 0; i < lights.Length; i++)
                {
                    if (lights[i] && lights[i].type == LightType.Directional)
                    {
                        sun = lights[i];
                        break;
                    }
                }
            }

            if (!sun)
            {
                var sunGo = new GameObject("Coastal Sun");
                sunGo.transform.SetParent(transform, false);
                sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
            }

            RenderSettings.sun = sun;
            sun.transform.rotation = Quaternion.Euler(34f, 148f, 0f);
            sun.color = new Color(1.0f, 0.91f, 0.785f);
            sun.intensity = 1.32f;
            sun.shadows = GamePreferences.Shadows == 0 ? LightShadows.None : LightShadows.Soft;
            sun.shadowStrength = GamePreferences.Shadows == 1 ? 0.78f : 0.85f;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.45f;
            sun.shadowNearPlane = 0.25f;
        }

        void ConfigureAmbientAndFog()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.54f, 0.66f, 0.80f);
            RenderSettings.ambientEquatorColor = new Color(0.71f, 0.69f, 0.64f);
            RenderSettings.ambientGroundColor = new Color(0.32f, 0.30f, 0.25f);
            RenderSettings.ambientIntensity = 1.0f;
            RenderSettings.reflectionIntensity = 0.7f;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(.665f,.695f,.707f);

            float dist = Mathf.Max(80f, GamePreferences.Distance);
            RenderSettings.fogDensity = Mathf.Clamp(1.32f / dist, 0.0022f, 0.0085f);
        }

        void ConfigureSkybox()
        {
            var sky = RenderSettings.skybox;
            if (!sky) return;

            if (sky != runtimeSkybox)
            {
                if (runtimeSkybox) Destroy(runtimeSkybox);
                runtimeSkybox = new Material(sky) { name = "Coastal Skybox Runtime" };
                RenderSettings.skybox = runtimeSkybox;
                sky = runtimeSkybox;
            }

            if (sky.HasProperty("_AtmosphereThickness")) sky.SetFloat("_AtmosphereThickness", 0.92f);
            if (sky.HasProperty("_SkyTint")) sky.SetColor("_SkyTint", new Color(0.46f, 0.58f, 0.74f));
            if (sky.HasProperty("_GroundColor")) sky.SetColor("_GroundColor", new Color(0.42f, 0.40f, 0.36f));
            if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", 1.08f);
            if (sky.HasProperty("_SunSize")) sky.SetFloat("_SunSize", 0.032f);
            if (sky.HasProperty("_SunSizeConvergence")) sky.SetFloat("_SunSizeConvergence", 6.0f);
        }

        void ConfigurePostProcessing()
        {
            if (!postVolume)
            {
                postVolume = GetComponent<Volume>();
                if (!postVolume) postVolume = gameObject.AddComponent<Volume>();
                postVolume.isGlobal = true;
                postVolume.priority = 1f;
            }

            if (!runtimeProfile)
            {
                runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
                runtimeProfile.name = "Coastal Post Profile";

                var tonemap = runtimeProfile.Add<Tonemapping>(true);
                tonemap.mode.Override(TonemappingMode.ACES);

                var color = runtimeProfile.Add<ColorAdjustments>(true);
                color.postExposure.Override(0.05f);
                color.contrast.Override(menuNight ? 6f : 11f);
                color.saturation.Override(menuNight ? 6f : -28f);
                color.colorFilter.Override(menuNight ? Color.white : new Color(.99f,.98f,.94f));

                var bloom = runtimeProfile.Add<Bloom>(true);
                bloom.threshold.Override(1.05f);
                bloom.intensity.Override(menuNight ? .18f : .07f);
                bloom.scatter.Override(0.55f);

                var vignette = runtimeProfile.Add<Vignette>(true);
                vignette.intensity.Override(0.14f);
                vignette.smoothness.Override(0.36f);

                postVolume.sharedProfile = runtimeProfile;
            }

            if (runtimeProfile.TryGet<Bloom>(out var b))
                b.highQualityFiltering.Override(GamePreferences.Quality >= 2);

            postVolume.enabled = GamePreferences.Post;
        }

        void ConfigureCamera()
        {
            var cam = Camera.main;
            if (!cam) cam = FindAnyObjectByType<Camera>();
            if (!cam) return;

            cam.farClipPlane = GamePreferences.Distance + 24f;
            var data = cam.GetUniversalAdditionalCameraData();
            if (data)
            {
                data.renderPostProcessing = GamePreferences.Post;
                data.antialiasing = GamePreferences.AA == 0
                    ? AntialiasingMode.None
                    : AntialiasingMode.FastApproximateAntialiasing;
            }
        }

        void OnDestroy()
        {
            if (Active == this) Active = null;
            if (runtimeProfile) Destroy(runtimeProfile);
            if (runtimeSkybox) Destroy(runtimeSkybox);
        }
    }
}
