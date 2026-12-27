using UnityEngine;

/// <summary>플레이어의 발자국 소리. 걷는 동안에만 이어서 들리고, 멈추면 짧게 줄어들며 꺼진다.</summary>
[RequireComponent(typeof(AudioSource), typeof(PlayerController))]
public class Footsteps : MonoBehaviour
{
    [Tooltip("걷는 동안의 소리 크기 (0에서 1)")]
    [SerializeField, Range(0f, 1f)] float volume = 0.3f; // [임시] 캐롤 종소리(1)보다 작게 잡은 값
    [Tooltip("재생 빠르기. 1이 원래 빠르기이고, 올리면 음도 높아진다.")]
    [SerializeField, Range(0.5f, 2f)] float pitch = 1f;
    [Tooltip("걷기 시작할 때 커지고 멈출 때 줄어드는 시간 (초)")]
    [SerializeField] float fadeTime = 0.12f;
    [SerializeField] OpeningCover opening;

    AudioSource source;
    PlayerController player;
    float level; // 지금 얼마나 커졌는지 (0에서 1)

    public float Volume => volume;

    void Awake()
    {
        source = GetComponent<AudioSource>();
        player = GetComponent<PlayerController>();
        source.volume = 0f;
        // 멈춘 채로 시작해 두고, 걸을 때마다 멈췄던 자리부터 잇는다.
        source.Play();
        source.Pause();
    }

    void Update()
    {
        bool isHeard = player.IsWalking && !opening.isActiveAndEnabled;
        level = Mathf.MoveTowards(level, isHeard ? 1f : 0f, Time.deltaTime / fadeTime);
        (source.volume, source.pitch) = (level * volume, pitch);
        if (level == 0f) source.Pause();
        else if (!source.isPlaying) source.UnPause();
    }
}
