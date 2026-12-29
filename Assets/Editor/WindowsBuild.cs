using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>윈도우 실행 파일을 만든다.</summary>
public static class WindowsBuild
{
    const string ScenePath = "Assets/Scenes/Village.unity";
    const string OutputPath = "Builds/Windows/ChristmasVillage.exe";

    [MenuItem("Christmas Village/윈도우 실행 파일 만들기")]
    public static void Build()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
        // 그대로 두면 컴파일러가 만든 PC의 폴더 경로를 dll에 적는다. 나눠 줄 파일에 PC 사용자 이름이 남지 않게 지운다.
        string[] before = PlayerSettings.GetAdditionalCompilerArguments(NamedBuildTarget.Standalone);
        PlayerSettings.SetAdditionalCompilerArguments(NamedBuildTarget.Standalone, new[] { $"-pathmap:\"{Directory.GetCurrentDirectory()}\"=." });
        BuildSummary result = BuildPipeline.BuildPlayer(new[] { ScenePath }, OutputPath, BuildTarget.StandaloneWindows64, BuildOptions.None).summary;
        PlayerSettings.SetAdditionalCompilerArguments(NamedBuildTarget.Standalone, before);
        Debug.Log($"[빌드] {result.result} 오류 {result.totalErrors} 경고 {result.totalWarnings} 크기 {result.totalSize / 1048576f:F1}MB 시간 {result.totalTime:mm\\:ss}");
        if (result.result != BuildResult.Succeeded) throw new Exception("윈도우 빌드 실패");
    }
}
