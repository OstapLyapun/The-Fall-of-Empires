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
        const string directory="Builds/Win08";
        Directory.CreateDirectory(directory);
        PlayerSettings.companyName="TheFallOfEmpires";
        PlayerSettings.productName="The Fall of Empires";
        PlayerSettings.bundleVersion="0.8.0";
        PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth=1280;PlayerSettings.defaultScreenHeight=800;
        PlayerSettings.resizableWindow=true;
        var result=BuildPipeline.BuildPlayer(new[]{"Assets/Scenes/TinFord.unity"},directory+"/TheFallOfEmpires.exe",BuildTarget.StandaloneWindows64,BuildOptions.None);
        Debug.Log("EMPIRES BUILD "+result.summary.result+" errors "+result.summary.totalErrors);
    }
}




