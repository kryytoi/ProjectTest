using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Splash = UnityEditor.PlayerSettings.SplashScreen;

namespace ProjectTest.Editor
{
    // Keep Unity's generated activity and the remaining manifest permissions intact.
    internal sealed class CoastWifiManifest : UnityEditor.Android.IPostGenerateGradleAndroidProject
    {
        public int callbackOrder=>90;
        public void OnPostGenerateGradleAndroidProject(string path)
        {
            var manifest=Path.Combine(path,"src","main","AndroidManifest.xml");
            var document=new System.Xml.XmlDocument{PreserveWhitespace=true};
            document.Load(manifest);
            var root=document.DocumentElement;
            const string ns="http://schemas.android.com/apk/res/android";
            const string permission="android.permission.CHANGE_WIFI_MULTICAST_STATE";
            foreach(System.Xml.XmlElement entry in root.GetElementsByTagName("uses-permission"))
                if(entry.GetAttribute("name",ns)==permission)return;
            var element=document.CreateElement("uses-permission");
            var name=document.CreateAttribute("android","name",ns);
            name.Value=permission;
            element.Attributes.Append(name);
            root.InsertBefore(element,root.SelectSingleNode("application"));
            document.Save(manifest);
        }
    }
    public static class AndroidApkBuilder
    {
        private const string ScorpionApk = "Builds/ProjectTest_Honor50_Scorpion.apk";
        private static readonly string[] BuildScenes =
        {
            "Assets/Scenes/MainMenu.unity",
            "Assets/Scenes/Coast.unity"
        };

        [MenuItem("Tools/Project Test/Build/Build Android APK (Honor 50)")]
        public static void BuildMenu()
        {
            string outPath = "Builds/ProjectTest_Honor50_Fix.apk";
            BuildApk(outPath);
        }

        [MenuItem("Tools/Project Test/Build/Build Frontier")]
        public static void BuildFrontier(){
            PlayerSettings.Android.bundleVersionCode=Math.Max(PlayerSettings.Android.bundleVersionCode,4);
            BuildApk("Builds/ProjectTest_Honor50_Frontier.apk");
        }
        [MenuItem("Tools/Project Test/Build/Build K17")]
        public static void BuildK17(){
            PlayerSettings.Android.bundleVersionCode=Math.Max(PlayerSettings.Android.bundleVersionCode,5);
            PlayerSettings.bundleVersion="0.2.0";
            BuildApk("Builds/ProjectTest_Honor50_K17.apk");
        }
        [MenuItem("Tools/Project Test/Build/Build CoastLink")]
        public static void BuildCoastLink(){
            PlayerSettings.Android.bundleVersionCode=Math.Max(PlayerSettings.Android.bundleVersionCode,6);
            PlayerSettings.bundleVersion="0.3.0";
            PlayerSettings.Android.forceInternetPermission=true;
            BuildApk("Builds/ProjectTest_CoastLink.apk");
        }
        [MenuItem("Tools/Project Test/Build/Build Outlands")]
        public static void BuildOutlands(){
            PlayerSettings.Android.bundleVersionCode=Math.Max(PlayerSettings.Android.bundleVersionCode,7);
            PlayerSettings.bundleVersion="0.4.0";
            PlayerSettings.Android.forceInternetPermission=true;
            BuildApk("Builds/ProjectTest_Outlands.apk");
        }
        public static void BatchBuild()
        {
            string outPath = "Builds/ProjectTest_Honor50_Fix.apk";
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-apkOutput" && !string.IsNullOrWhiteSpace(args[i + 1]))
                    outPath = args[i + 1];
            }

            bool ok = BuildApk(outPath);
            EditorApplication.Exit(ok ? 0 : 1);
        }

        [InitializeOnLoadMethod]
        static void BuildOnRequest()
        {
            if(File.Exists("Builds/android.request")) EditorApplication.update+=CheckRequest;
        }
        static void CheckRequest()
        {
            if(EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)return;
            EditorApplication.update-=CheckRequest;
            const string request="Builds/android.request";
            if(!File.Exists(request))return;
            var command=File.ReadAllText(request).Trim();
            if(command!="Build Honor 50" && command!="Build Scorpion" && command!="Build Frontier" && command!="Build K17" && command!="Build CoastLink" && command!="Build Outlands")return;
            File.Delete(request);
            if(command=="Build Outlands")BuildOutlands();
            else if(command=="Build CoastLink")BuildCoastLink();
            else if(command=="Build K17")BuildK17();
            else if(command=="Build Frontier")BuildFrontier();
            else if(command=="Build Scorpion"){
                PlayerSettings.Android.bundleVersionCode=Math.Max(PlayerSettings.Android.bundleVersionCode,3);
                BuildApk(ScorpionApk);
            }else BuildMenu();
        }
        public static bool BuildApk(string outputPath)
        {
            ConfigureEmbeddedAndroidToolchain();
            PrepareMobileRenderer();
            ConfigureProjectTestIntro();

            string dir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;
            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.projecttest.survival");
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.stripUnusedMeshComponents = true;

            var options = new BuildPlayerOptions
            {
                scenes = BuildScenes,
                locationPathName = outputPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.CompressWithLz4HC
            };

            Debug.Log("AndroidApkBuilder: starting Android IL2CPP Release APK build -> " + outputPath);
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            string reportText =
                $"Result: {summary.result}\n" +
                $"OutputPath: {summary.outputPath}\n" +
                $"TotalSizeMB: {summary.totalSize / (1024.0 * 1024.0):F2}\n" +
                $"TotalTimeSec: {summary.totalTime.TotalSeconds:F1}\n" +
                $"TotalErrors: {summary.totalErrors}\n" +
                $"TotalWarnings: {summary.totalWarnings}\n";

            if (!string.IsNullOrEmpty(dir))
                File.WriteAllText(Path.Combine(dir, "build-report.txt"), reportText);

            Debug.Log("AndroidApkBuilder summary:\n" + reportText);
            return summary.result == BuildResult.Succeeded && File.Exists(outputPath);
        }

        // Use the engine's loading time for the intro. No second loading scene
        // or repeated animation when the player returns to the main menu.
        [MenuItem("Tools/Project Test/Build/Set ProjectTest intro")]
        public static void ConfigureProjectTestIntro()
        {
            const string path = "Assets/Settings/ProjectTestIntro.png";
            var mark = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (!mark) throw new InvalidOperationException("Missing ProjectTest intro sprite: " + path);
            Splash.show = true;
            Splash.showUnityLogo = false;
            Splash.drawMode = Splash.DrawMode.AllSequential;
            Splash.background = null;
            Splash.backgroundPortrait = null;
            Splash.backgroundColor = new Color32(9, 17, 24, 255);
            Splash.overlayOpacity = 0f;
            Splash.animationMode = Splash.AnimationMode.Custom;
            Splash.animationBackgroundZoom = 0f;
            Splash.animationLogoZoom = 0.42f;
            Splash.logos = new[] { PlayerSettings.SplashScreenLogo.Create(2.4f, mark) };
            AssetDatabase.SaveAssets();
            var logos = Splash.logos;
            if (!Splash.show || Splash.showUnityLogo || logos.Length != 1 || logos[0].logo != mark)
                throw new InvalidOperationException("Expected only the ProjectTest logo at startup.");
            Debug.Log("ProjectTest intro validated: " + mark.name + ", Unity logo disabled.");
        }

        // After Play mode the build cache can retain a destroyed runtime copy
        // of the URP asset. Load the actual Android asset before URP enumerates it.
        static void PrepareMobileRenderer()
        {
            const string path="Assets/Settings/Mobile_RPAsset.asset";
            var pipeline=AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset>(path);
            if(!pipeline)throw new FileNotFoundException("Missing Android URP asset",path);
            int mobile=Array.IndexOf(QualitySettings.names,"Mobile");
            if(mobile<0)throw new InvalidOperationException("Missing Mobile quality level");
            int previous=QualitySettings.GetQualityLevel();
            var linked=QualitySettings.GetRenderPipelineAssetAt(mobile);
            if(!linked || !EditorUtility.IsPersistent(linked)){
                try{
                    if(previous!=mobile)QualitySettings.SetQualityLevel(mobile,false);
                    QualitySettings.renderPipeline=pipeline;
                }finally{
                    if(previous!=mobile)QualitySettings.SetQualityLevel(previous,false);
                }
            }
            var data=UnityEditor.Rendering.CoreBuildData.instance;
            if(data.renderPipelineAssets.Exists(asset=>!asset || !EditorUtility.IsPersistent(asset))){
                data.Dispose();
                data=UnityEditor.Rendering.CoreBuildData.instance;
            }
            if(data.renderPipelineAssets.Count==0 ||
               data.renderPipelineAssets.Exists(asset=>!asset || !EditorUtility.IsPersistent(asset)))
                throw new InvalidOperationException("Invalid pipeline reference before Android build");
            foreach(var asset in data.renderPipelineAssets)
                Debug.Log("Project Test Android render pipeline "+AssetDatabase.GetAssetPath(asset));
        }

        private static void ConfigureEmbeddedAndroidToolchain()
        {
            string editorDir = Path.GetDirectoryName(EditorApplication.applicationPath);
            if (string.IsNullOrEmpty(editorDir)) return;

            string androidEngine = Path.Combine(editorDir, "Data", "PlaybackEngines", "AndroidPlayer");
            string jdk = Path.Combine(androidEngine, "OpenJDK");
            string sdk = Path.Combine(androidEngine, "SDK");
            string ndk = Path.Combine(androidEngine, "NDK");

            Type settingsType = Type.GetType("UnityEditor.Android.AndroidExternalToolsSettings, UnityEditor.Android.Extensions");
            if (settingsType == null) return;

            SetIfValid(settingsType, "jdkRootPath", jdk);
            SetIfValid(settingsType, "sdkRootPath", sdk);
            SetIfValid(settingsType, "ndkRootPath", ndk);

            PropertyInfo heapProp = settingsType.GetProperty("maxJvmHeapSize", BindingFlags.Public | BindingFlags.Static);
            if (heapProp != null && heapProp.CanWrite)
                heapProp.SetValue(null, 2048);
        }

        private static void SetIfValid(Type type, string propName, string path)
        {
            if (!Directory.Exists(path)) return;
            PropertyInfo prop = type.GetProperty(propName, BindingFlags.Public | BindingFlags.Static);
            if (prop == null || !prop.CanWrite) return;
            string current = prop.GetValue(null) as string;
            if (string.IsNullOrEmpty(current) || !Directory.Exists(current))
                prop.SetValue(null, path.Replace('\\', '/'));
        }
    }
}

