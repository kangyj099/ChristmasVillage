#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>아이폰이 무음 모드여도 게임 소리가 나게 한다. 유니티는 무음 모드를 따르도록 켜지므로, 켜진 뒤에 바꾼다.</summary>
public static class SilentModeSound
{
    [DllImport("__Internal")] static extern void PlaySoundInSilentMode();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void KeepOn()
    {
        PlaySoundInSilentMode();
        // 전화를 받거나 다른 앱에 다녀오면 풀릴 수 있어 돌아올 때마다 다시 바꾼다.
        Application.focusChanged += focused => { if (focused) PlaySoundInSilentMode(); };
    }
}
#endif
