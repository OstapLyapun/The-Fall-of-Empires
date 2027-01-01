using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class EmpiresBuild {
    [MenuItem("Empires/Play Tin Ford")]
    public static void Run(){
        if(EditorSceneManager.GetActiveScene().isDirty)return;
        EditorSceneManager.OpenScene("Assets/Scenes/TinFord.unity");
        EditorApplication.isPlaying=true;
    }
    [MenuItem("Empires/Build Windows")]
    public static void Build(){
        BuildPlayer(BuildTarget.StandaloneWindows64,"Builds/Win16","TheFallOfEmpires.exe");
    }
    [MenuItem("Empires/Build Linux x64")]
    public static void BuildLinux(){
        BuildPlayer(BuildTarget.StandaloneLinux64,"Builds/Linux16","TheFallOfEmpires.x86_64");
    }
    static void BuildPlayer(BuildTarget target,string directory,string executable){
        if(!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone,target)){
            Debug.LogError("Install Unity Hub build support for "+target+" before building.");
            return;
        }
        Directory.CreateDirectory(directory);
        PlayerSettings.companyName="TheFallOfEmpires";
        PlayerSettings.productName="The Fall of Empires";
        PlayerSettings.bundleVersion="1.1.0-alpha";
        PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth=1280;PlayerSettings.defaultScreenHeight=800;
        PlayerSettings.resizableWindow=true;
        var result=BuildPipeline.BuildPlayer(new[]{"Assets/Scenes/TinFord.unity"},Path.Combine(directory,executable),target,BuildOptions.None);
        Debug.Log("EMPIRES BUILD "+result.summary.result+" errors "+result.summary.totalErrors);
    }
}




