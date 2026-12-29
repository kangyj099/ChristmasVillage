using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>안드로이드 설치 파일을 만든다.</summary>
public static class AndroidBuild
{
    const string ScenePath = "Assets/Scenes/Village.unity";
    const string OutputPath = "Builds/ChristmasVillage.apk";

    /// <summary>요즘 안드로이드 휴대폰은 64비트 앱만 받는다. 유니티에서 64비트로 만들려면 IL2CPP가 필요하다.</summary>
    public static void Configure()
    {
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Christmas Village/안드로이드 설치 파일 만들기")]
    public static void Build()
    {
        Configure();
        Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
        BuildSummary result = BuildPipeline.BuildPlayer(new[] { ScenePath }, OutputPath, BuildTarget.Android, BuildOptions.None).summary;
        Debug.Log($"[빌드] {result.result} 오류 {result.totalErrors} 경고 {result.totalWarnings} 크기 {new FileInfo(OutputPath).Length / 1048576f:F1}MB 시간 {result.totalTime:mm\\:ss}");
        if (result.result != BuildResult.Succeeded) throw new Exception("안드로이드 빌드 실패");
    }
}
