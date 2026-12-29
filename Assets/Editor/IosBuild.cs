using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>아이폰 설치 파일을 만들 Xcode 프로젝트를 뽑는다. 설치 파일은 맥에서 이 프로젝트를 빌드해 만든다.</summary>
public static class IosBuild
{
    const string ScenePath = "Assets/Scenes/Village.unity";
    const string OutputPath = "Builds/iOS";
    const string MeasureDefine = "MEASURE_BUILD"; // PhoneMeasure.cs가 이 이름으로 켜진다.

    /// <summary>시뮬레이터가 아닌 실제 아이폰용으로 뽑는다. 실제 아이폰용은 언제나 IL2CPP와 arm64로 만들어진다.</summary>
    [MenuItem("Christmas Village/아이폰 Xcode 프로젝트 뽑기")]
    public static void Build() => Build(false);

    /// <summary>켜면 스스로 그래픽 속도를 재는 측정용. 내보낼 게임에는 쓰지 않는다.</summary>
    [MenuItem("Christmas Village/아이폰 측정용 Xcode 프로젝트 뽑기")]
    public static void BuildMeasure() => Build(true);

    static void Build(bool measure)
    {
        bool timing = PlayerSettings.enableFrameTimingStats;
        PlayerSettings.enableFrameTimingStats = measure;
        PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
        Directory.CreateDirectory(OutputPath);
        BuildSummary result = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath }, locationPathName = OutputPath, target = BuildTarget.iOS,
            extraScriptingDefines = measure ? new[] { MeasureDefine } : new string[0],
        }).summary;
        PlayerSettings.enableFrameTimingStats = timing;
        Debug.Log($"[빌드] {result.result} 오류 {result.totalErrors} 경고 {result.totalWarnings} 시간 {result.totalTime:mm\\:ss}");
        if (result.result != BuildResult.Succeeded) throw new Exception("아이폰 빌드 실패");
    }
}
