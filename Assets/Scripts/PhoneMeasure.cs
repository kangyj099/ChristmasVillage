#if MEASURE_BUILD
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>측정용 설치 파일에만 들어간다. 켜면 그래픽 설정을 번갈아 바꾸며 한 장에 드는 그래픽 시간과 CPU 시간을 재고, 끝나면 결과를 화면에 띄운다.</summary>
public class PhoneMeasure : MonoBehaviour
{
    const int Rounds = 3; // 뜨거워지면 느려지므로 설정마다 한 번에 재지 않고 돌아가며 잰다.
    const float SettleTime = 1f, MeasureTime = 3f; // 설정을 바꾼 뒤 기다리는 시간과 재는 시간 (초)

    /// <summary>shadow가 UsePipelineSettings이면 게임이 쓰는 품질 그대로다.</summary>
    static readonly (string name, bool lod, bool baked, SoftShadowQuality shadow)[] Setups =
    {
        ("지금 게임", true, true, SoftShadowQuality.UsePipelineSettings),
        ("그림자 중간", true, true, SoftShadowQuality.Medium),
        ("LOD 끔", false, true, SoftShadowQuality.UsePipelineSettings),
        ("라이트맵 끔", true, false, SoftShadowQuality.UsePipelineSettings),
        ("둘 다 끔", false, false, SoftShadowQuality.UsePipelineSettings),
    };
    static readonly (string name, Vector3 place, Quaternion turn)[] Views =
    {
        ("시작 자리", new Vector3(0f, 2.6f, -15.5f), Quaternion.Euler(8f, 0f, 0f)),
        ("넓게", new Vector3(-9f, 5.5f, -13f), Quaternion.Euler(16f, 38f, 0f)),
    };

    /// <summary>한 설정에서 잰 시간들 (밀리초)</summary>
    class Takes
    {
        public readonly List<double> Graphics = new(), Main = new(), Drawing = new(), Waiting = new(), Frame = new();
    }

    readonly FrameTiming[] latest = new FrameTiming[1];
    string words = "";
    LODGroup[] groups;
    MeshRenderer[] still;
    int[] shadeMaps;
    Light sun;
    LightBakingOutput bakedSun;
    LightmapData[] maps;

    [RuntimeInitializeOnLoadMethod]
    static void Begin() => new GameObject("PhoneMeasure").AddComponent<PhoneMeasure>();

    IEnumerator Start()
    {
        (Application.targetFrameRate, Screen.sleepTimeout) = (120, SleepTimeout.NeverSleep);
        yield return new WaitForSeconds(4f);
        GameObject.Find("UI").SetActive(false);
        GameObject.Find("Player").GetComponent<PlayerController>().enabled = false;
        Camera view = Camera.main;
        view.GetComponent<FollowCamera>().enabled = false;
        groups = FindObjectsByType<LODGroup>(FindObjectsSortMode.None);
        still = GameObject.Find("Village").GetComponentsInChildren<MeshRenderer>();
        shadeMaps = still.Select(look => look.lightmapIndex).ToArray();
        sun = FindObjectsByType<Light>(FindObjectsSortMode.None).First(light => light.type == LightType.Directional);
        (bakedSun, maps) = (sun.bakingOutput, LightmapSettings.lightmaps);

        Takes[,] takes = new Takes[Views.Length, Setups.Length];
        for (int i = 0; i < takes.Length; i++) takes[i / Setups.Length, i % Setups.Length] = new Takes();

        int total = Rounds * Views.Length * Setups.Length, done = 0;
        for (int round = 0; round < Rounds; round++)
            for (int v = 0; v < Views.Length; v++)
            {
                view.transform.SetPositionAndRotation(Views[v].place, Views[v].turn);
                for (int s = 0; s < Setups.Length; s++)
                {
                    Use(s);
                    words = $"측정하는 중 {++done} / {total}";
                    yield return new WaitForSeconds(SettleTime);
                    for (float t = 0f; t < MeasureTime; t += Time.unscaledDeltaTime)
                    {
                        yield return null;
                        FrameTimingManager.CaptureFrameTimings();
                        if (FrameTimingManager.GetLatestTimings(1, latest) == 0) continue;
                        Takes now = takes[v, s];
                        Keep(now.Graphics, latest[0].gpuFrameTime);
                        Keep(now.Main, latest[0].cpuMainThreadFrameTime);
                        Keep(now.Drawing, latest[0].cpuRenderThreadFrameTime);
                        now.Waiting.Add(latest[0].cpuMainThreadPresentWaitTime);
                        now.Frame.Add(Time.unscaledDeltaTime * 1000f);
                    }
                }
            }
        Use(0);

        StringBuilder report = new($"측정 끝. 이 화면을 찍어 보내 주세요.\n{SystemInfo.deviceModel}  {Screen.width}x{Screen.height}\n그래픽 / CPU 게임 / CPU 그리기 / 한 장 (ms)\n");
        for (int v = 0; v < Views.Length; v++)
        {
            // 기다린 시간을 함께 적어, CPU 값에 화면을 기다리는 시간이 섞였는지 가려볼 수 있게 한다.
            report.Append($"\n[{Views[v].name}]  CPU가 화면을 기다린 시간 {Middle(takes[v, 0].Waiting)}\n");
            for (int s = 0; s < Setups.Length; s++)
            {
                Takes now = takes[v, s];
                report.Append($"{Setups[s].name}:  {Middle(now.Graphics)} / {Middle(now.Main)} / {Middle(now.Drawing)} / {Middle(now.Frame)}\n");
            }
        }
        words = report.ToString();
        Debug.Log("[측정]\n" + words);
    }

    /// <summary>휴대폰이 재지 못한 값은 0으로 온다.</summary>
    static void Keep(List<double> times, double time)
    {
        if (time > 0) times.Add(time);
    }

    /// <summary>가운데 값. 잰 것이 없으면 없다고 적는다.</summary>
    static string Middle(List<double> takes) => takes.Count == 0 ? "못 잼" : takes.OrderBy(take => take).ElementAt(takes.Count / 2).ToString("0.00");

    void Use(int setup)
    {
        (_, bool lod, bool baked, SoftShadowQuality shadow) = Setups[setup];
        foreach (LODGroup group in groups) group.ForceLOD(lod ? -1 : 0);
        LightmapSettings.lightmaps = baked ? maps : new LightmapData[0];
        for (int i = 0; i < still.Length; i++) still[i].lightmapIndex = baked ? shadeMaps[i] : -1;
        sun.bakingOutput = baked ? bakedSun : new LightBakingOutput { lightmapBakeType = LightmapBakeType.Realtime, probeOcclusionLightIndex = -1, occlusionMaskChannel = -1 };
        sun.GetComponent<UniversalAdditionalLightData>().softShadowQuality = shadow;
    }

    void OnGUI()
    {
        GUIStyle style = new(GUI.skin.box) { fontSize = Mathf.Min(Screen.width, Screen.height) / 28, alignment = TextAnchor.UpperLeft, wordWrap = true };
        style.normal.textColor = Color.white;
        Rect safe = Screen.safeArea;
        float width = Mathf.Min(safe.width, Screen.height * 1.2f) * 0.94f;
        GUIContent content = new(words);
        GUI.Box(new Rect(safe.x + safe.width * 0.03f, Screen.height - safe.yMax + 10f, width, style.CalcHeight(content, width)), content, style);
    }
}
#endif
