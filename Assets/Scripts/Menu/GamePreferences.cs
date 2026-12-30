using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ProjectTest.Menu
{
    public static class GamePreferences
    {
        public static string Prefix {get; private set;}="ProjectTest.";
#if UNITY_EDITOR || COAST_LAN_QA
        public static void CheckProfile(bool active) => Prefix=active?"ProjectTest.Review.":"ProjectTest.";
#endif
        public static readonly string[] QualityNames = { "Низкое", "Среднее", "Высокое", "Ультра" };
        public static event System.Action Changed;
        static readonly float[] scales={.68f,.80f,.92f,1f};
        static readonly int[] ranges={170,225,290,370};
        static readonly string[] graphics={"Scale","Distance","Shadows","AA","Post"};
        public static bool Honor50(string model) {
            var id=model.ToUpperInvariant();
            return id.Contains("NTH-") || id.Contains("HONOR 50") && !id.Contains("LITE") && !id.Contains("PRO");
        }
        public static int DefaultQuality => Honor50(SystemInfo.deviceModel)?1:!Application.isMobilePlatform?2:
            SystemInfo.systemMemorySize<4000?0:1;
        public static int Quality => Mathf.Clamp(PlayerPrefs.GetInt(Prefix+"Preset",DefaultQuality),0,3);
        public static float Scale => PlayerPrefs.GetFloat(Prefix+"Scale",scales[Quality]);
        public static float Distance => PlayerPrefs.GetInt(Prefix+"Distance",ranges[Quality]);
        public static int Shadows => PlayerPrefs.GetInt(Prefix+"Shadows",Mathf.Min(2,Quality));
        public static int AA => PlayerPrefs.GetInt(Prefix+"AA",Quality==0?0:Quality==3?2:1);
        public static bool Post => PlayerPrefs.GetInt(Prefix+"Post",Quality>=2?1:0)!=0;
        public static float Hud => PlayerPrefs.GetFloat(Prefix+"Hud",.88f);
        public static bool Compass => PlayerPrefs.GetInt(Prefix+"Compass",1)!=0;
        public static bool KeepAwake => PlayerPrefs.GetInt(Prefix+"Awake",1)!=0;
        public static float Volume => PlayerPrefs.GetFloat(Prefix+"Volume",.8f);
        public static float Sensitivity => PlayerPrefs.GetFloat(Prefix+"Sensitivity",180);
        public static int Parallax => Mathf.Clamp(PlayerPrefs.GetInt(Prefix+"Parallax",65),0,100);
        public static int FieldOfView => Mathf.Clamp(PlayerPrefs.GetInt(Prefix+"Fov",90),70,110);
        public static bool MenuSound => PlayerPrefs.GetInt(Prefix+"MenuSound",1)!=0;
        public static int FrameRate => PlayerPrefs.GetInt(Prefix+"FrameRate",Quality==0?30:60);
        public static bool Equipped(string item) => PlayerPrefs.GetInt(Prefix+"Outfit."+item,1)==1;
        public static void Equip(string item,bool value) {
            PlayerPrefs.SetInt(Prefix+"Outfit."+item,value?1:0); PlayerPrefs.Save();
        }
        public static void SetVolume(float v) { PlayerPrefs.SetFloat(Prefix+"Volume",Mathf.Clamp01(v));AudioListener.volume=Volume; }
        public static void SetSensitivity(float v)=>PlayerPrefs.SetFloat(Prefix+"Sensitivity",Mathf.Clamp(v,60,360));
        public static void SetQuality(int value){
            PlayerPrefs.SetInt(Prefix+"Preset",Mathf.Clamp(value,0,3));
            foreach(string k in graphics) PlayerPrefs.DeleteKey(Prefix+k);
            Apply();
        }
        public static void SetFrameRate(int value)=>SetOption("FrameRate",value==30?30:60);
        public static void SetOption(string key,int value){PlayerPrefs.SetInt(Prefix+key,value);Apply();}
        public static void SetAmount(string key,float value){PlayerPrefs.SetFloat(Prefix+key,value);Apply();}
        public static void ResetDefaults(){
            foreach(string k in graphics) PlayerPrefs.DeleteKey(Prefix+k);
            foreach(string k in new[]{"Preset","Volume","Sensitivity","Hud","Compass","FrameRate","Awake","Parallax","Fov","MenuSound"})
                PlayerPrefs.DeleteKey(Prefix+k);
            Apply();PlayerPrefs.Save();
        }
        static UniversalRenderPipelineAsset runtime;
        static int selected=-1;
        public static void Apply(){
            AudioListener.volume=Volume;
            int maxTier=Mathf.Max(0,QualitySettings.names.Length-1);
            int tier=Mathf.Clamp(Quality>=2?1:0,0,maxTier);
            if(runtime==null || selected!=tier){

                QualitySettings.SetQualityLevel(tier,true);
                var source=(QualitySettings.GetRenderPipelineAssetAt(tier) ?? GraphicsSettings.defaultRenderPipeline) as UniversalRenderPipelineAsset;
                if(source && source!=runtime){
                    var old=runtime;
                    runtime=Object.Instantiate(source);runtime.name="Coast runtime";
                    QualitySettings.renderPipeline=runtime;
                    if(old)Object.Destroy(old);
                    selected=tier;
                }
            }
            if(runtime){
                runtime.renderScale=Scale;
                runtime.msaaSampleCount=AA==2?4:AA==1?2:1;
                runtime.shadowDistance=Shadows==0?0:Shadows==1?(Quality>=1?55:35):(Quality>=3?90:70);
                runtime.shadowCascadeCount=Quality>=2 && Shadows>0?2:1;
                runtime.mainLightShadowmapResolution=Quality>=2?2048:1024;
                runtime.shadowNormalBias=.6f;runtime.shadowDepthBias=.8f;
                runtime.supportsHDR=Post && Quality>=2;
            }
            QualitySettings.lodBias=.7f+Quality*.25f;
            bool lowRam=Application.isMobilePlatform && SystemInfo.systemMemorySize>0 && SystemInfo.systemMemorySize<3800;
            QualitySettings.globalTextureMipmapLimit=Quality==0 && lowRam ? 1 : 0;
            QualitySettings.streamingMipmapsActive=true;
            QualitySettings.streamingMipmapsMemoryBudget=lowRam ? 192f : 320f;
            QualitySettings.vSyncCount=0; Application.targetFrameRate=FrameRate;
            Screen.sleepTimeout=KeepAwake?SleepTimeout.NeverSleep:SleepTimeout.SystemSetting;
            if(CoastalLight.Active)CoastalLight.Active.Configure();
            Changed?.Invoke();
        }
    }
}