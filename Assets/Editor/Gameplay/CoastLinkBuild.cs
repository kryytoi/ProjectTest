using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
namespace ProjectTest.Gameplay.Editor
{
    internal static class CoastLinkBuild
    {
        const string Request="Tools/CoastLink/windows.request";
        [InitializeOnLoadMethod]
        static void Load(){
            if(File.Exists(Request))EditorApplication.update+=Check;
        }
        static void Check(){
            if(EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)return;
            EditorApplication.update-=Check;
            if(!File.Exists(Request) || File.ReadAllText(Request).Trim()!="Two peers")return;
            File.Delete(Request);Run();
        }
        [MenuItem("Tools/Project Test/Coast/Build local pair")]
        public static void Run(){
            string file="Tools/CoastLink/Windows-build.txt";
            Directory.CreateDirectory("Builds/CoastLink-QA");
            File.WriteAllText(file,"Start "+DateTime.Now+" on "+EditorUserBuildSettings.activeBuildTarget+"\n");
            // Build the mobile renderer for the standalone test pair. The PC
            // renderer has a different feature set and desktop-only passes.
            int mobile=Array.IndexOf(QualitySettings.names,"Mobile");
            bool add=mobile>=0 && !QualitySettings.IsPlatformIncluded("Standalone",mobile);
            if(add){
                QualitySettings.TryIncludePlatformAt("Standalone",mobile,out var error);
                if(error!=null)throw error;
            }
            try{
                var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
                    scenes=new[]{"Assets/Scenes/MainMenu.unity","Assets/Scenes/Coast.unity"},
                    target=BuildTarget.StandaloneWindows64,targetGroup=BuildTargetGroup.Standalone,
                    locationPathName="Builds/CoastLink-QA/ProjectTestPair.exe",
                    options=BuildOptions.CompressWithLz4,
                    extraScriptingDefines=new[]{"COAST_LAN_QA"}
                });
                File.AppendAllText(file,result.summary.result+" errors="+result.summary.totalErrors+
                    " time="+result.summary.totalTime+" target="+EditorUserBuildSettings.activeBuildTarget+"\n");
            }catch(Exception e){File.AppendAllText(file,e.ToString());throw;}
            finally{
                if(add){
                    QualitySettings.TryExcludePlatformAt("Standalone",mobile,out var error);
                    if(error!=null)Debug.LogException(error);
                }
            }
        }
    }
}
