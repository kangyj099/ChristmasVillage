using UnityEngine;

/// <summary>게임이 켜질 때 한 번, 1초에 그릴 장 수를 정한다. 정하지 않으면 휴대폰에서는 30장만 그린다.</summary>
public static class FrameRate
{
    public const int Target = 60;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Apply() => Application.targetFrameRate = Target;
}
