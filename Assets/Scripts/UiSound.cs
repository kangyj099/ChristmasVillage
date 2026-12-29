using UnityEngine;

/// <summary>버튼을 누를 때와 창이 열릴 때 나는 짧은 소리. 버튼을 눌러 창이 열리면 창 소리만 낸다.</summary>
[RequireComponent(typeof(AudioSource))]
public class UiSound : MonoBehaviour
{
    [SerializeField] AudioClip tap;
    [SerializeField] AudioClip open;
    [Tooltip("켜질 때 소리를 낼 창")]
    [SerializeField] GameObject[] windows;

    AudioSource source;
    bool[] wasOpen;
    bool isTapped;

    void Awake()
    {
        source = GetComponent<AudioSource>();
        wasOpen = new bool[windows.Length];
    }

    public void Tap() => isTapped = true;

    void LateUpdate()
    {
        bool isOpened = false;
        for (int i = 0; i < windows.Length; i++)
        {
            isOpened |= windows[i].activeInHierarchy && !wasOpen[i];
            wasOpen[i] = windows[i].activeInHierarchy;
        }
        if (isOpened) source.PlayOneShot(open);
        else if (isTapped) source.PlayOneShot(tap);
        isTapped = false;
    }
}
