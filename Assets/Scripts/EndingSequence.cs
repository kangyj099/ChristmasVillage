using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>성냥을 쓰면 트리를 바라보고, 캐릭터와 트리 사이에서 별과 글자가 터진다. 캐롤이 끝나면 다시 돌아다닐 수 있다.</summary>
public class EndingSequence : MonoBehaviour
{
    const char DotMark = '#';
    const float GoldenAngle = 2.39996f; // 이 각도씩 돌리면 별이 한쪽에 몰리지 않고 고르게 퍼진다. (라디안)

    [SerializeField] Inventory inventory;
    [SerializeField] ItemData match;
    [SerializeField] FollowCamera followCamera;
    [SerializeField] Transform player;
    [SerializeField] Npc tree;
    [SerializeField] SightClearer sight;
    [SerializeField] HeldMatch heldMatch;
    [Tooltip("글자를 이루는 점")]
    [SerializeField] ParticleSystem sparks;
    [Tooltip("글자 뒤에 까는 어두운 빛. 밝은 하늘 앞에서도 글자가 읽히게 한다.")]
    [SerializeField] ParticleSystem halos;
    [SerializeField] ParticleSystem stars;
    [Tooltip("점으로 그린 글자. #이 점 하나이고, 빈 줄에서 글자 줄이 나뉜다. 캐롤이 울리는 동안 한 줄씩 차례로 뜬다.")]
    [SerializeField] TextAsset dotText;
    [Tooltip("별이 터질 때 한 번 울리는 캐롤. 글자가 떠 있는 시간은 이 길이를 글자 줄 수로 나눈 만큼이다.")]
    [SerializeField] AudioSource carol;

    [Header("자리와 크기. 1은 화면 높이의 절반이다.")]
    [Tooltip("화면 너비에서 글자가 차지하는 비율")]
    [SerializeField] float textWidth = 0.76f;
    [Tooltip("글자 자리를 정할 때 쓰는 가장 넓은 화면 비율. 더 넓은 화면에서는 양옆이 남는다.")]
    [SerializeField] float widestAspect = 16f / 9f;
    [Tooltip("별이 터지고 글자가 뜨는 높이")]
    [SerializeField] float textCenter = 0.4f;
    [Tooltip("점 사이 간격의 몇 배로 점을 그리는지")]
    [SerializeField] float dotScale = 1.25f;
    [SerializeField] float haloScale = 5f;
    [SerializeField] Color haloColor = new(0.3f, 0.1f, 0.42f, 0.4f);
    [SerializeField] float starSize = 0.17f;
    [SerializeField] float bigStarSize = 0.9f;
    [Tooltip("별이 퍼지는 가장 먼 거리 (가로, 세로)")]
    [SerializeField] Vector2 starSpread = new(1.6f, 0.95f);
    [SerializeField] Color[] lineColors = { new(1f, 0.97f, 0.86f), new(1f, 0.93f, 0.5f) };
    [SerializeField] Color[] starColors = { new(1f, 0.84f, 0.35f), new(1f, 0.97f, 0.86f), new(0.93f, 0.33f, 0.3f), new(0.5f, 0.82f, 0.52f) };
    [SerializeField] int starCount = 60;
    [Tooltip("성냥에서 날아가는 불씨의 수")]
    [SerializeField] int trailCount = 14;

    [Header("캐릭터 앞 어디에 띄우는지 (미터)")]
    [SerializeField] float farthest = 1.5f;
    [Tooltip("벽이나 트리에 바짝 붙었을 때의 거리. 카메라가 그릴 수 있는 가장 가까운 거리보다 멀어야 한다.")]
    [SerializeField] float nearest = 0.4f;
    [Tooltip("앞을 막은 것과 띄우는 틈")]
    [SerializeField] float margin = 0.12f;

    [Header("시간 (초)")]
    [Tooltip("트리 쪽으로 몸을 돌리는 빠르기 (1초에 도는 각도)")]
    [SerializeField] float turnSpeed = 240f;
    [SerializeField] float flyTime = 0.9f;
    [SerializeField] float spreadTime = 0.8f;
    [Tooltip("글자가 바뀔 때, 앞 글자가 옅어지는 시간이자 뒤 글자가 나타나는 시간")]
    [SerializeField] float changeTime = 0.6f; // [임시]
    [Tooltip("캐롤이 끝나는 때에 맞춰 마지막 글자와 별이 옅어지는 시간")]
    [SerializeField] float fadeTime = 1.2f;

    public bool IsPlaying { get; private set; }

    void Awake()
    {
        heldMatch.gameObject.SetActive(false);
        inventory.Used += OnItemUsed;
    }

    void OnDestroy() => inventory.Used -= OnItemUsed;

    void OnItemUsed(ItemData item)
    {
        if (item == match && !IsPlaying) StartCoroutine(Play());
    }

    IEnumerator Play()
    {
        IsPlaying = true;
        heldMatch.gameObject.SetActive(true);
        Vector3 eye = followCamera.LookThroughEyes(tree.transform.position, tree.Height);
        sight.Clear(eye, tree);

        Vector3 toTree = tree.transform.position - player.position;
        toTree.y = 0f;
        Quaternion facing = Quaternion.LookRotation(toTree);
        while (!followCamera.IsAtEyes || Quaternion.Angle(player.rotation, facing) > 0.1f)
        {
            player.rotation = Quaternion.RotateTowards(player.rotation, facing, turnSpeed * Time.deltaTime);
            yield return null;
        }

        yield return Burst();

        followCamera.WatchPlayer();
        heldMatch.PutAway();
        while (followCamera.Closeness > 0f) yield return null; // 눈앞에서 물러난 뒤에 집과 나무를 되돌린다.
        sight.Restore();
        while (!followCamera.IsBack || !sight.IsRestored) yield return null;
        IsPlaying = false;
    }

    // 장면이 중간에 끊겨도 다시 돌아다닐 수 있게 되돌린다.
    void OnDisable()
    {
        if (!IsPlaying) return;
        StopAllCoroutines();
        sight.Restore();
        followCamera.WatchPlayer();
        heldMatch.gameObject.SetActive(false);
        foreach (ParticleSystem effect in new[] { sparks, halos, stars }) effect.Clear();
        IsPlaying = false;
    }

    IEnumerator Burst()
    {
        Transform eye = followCamera.transform;
        float halfHeight = Mathf.Tan(followCamera.FieldOfView * Mathf.Deg2Rad / 2f);
        List<Vector2>[] lines = LayOutText(out float spacing); // 줄마다 점의 자리. 화면 가운데에서 잰다.
        ParticleSystem.Particle[] shapes = new ParticleSystem.Particle[1 + trailCount + starCount];
        ParticleSystem.Particle[] dots = new ParticleSystem.Particle[lines.Max(line => line.Count)];
        ParticleSystem.Particle[] shades = new ParticleSystem.Particle[dots.Length];
        float song = carol.clip.length, lineTime = song / lines.Length; // 한 줄이 떠 있는 시간
        bool hasBurst = false;

        for (float time = 0f; time < flyTime + song; time += Time.deltaTime)
        {
            // 눈에서 가까울수록 그만큼 작게 그린다. 화면에서는 늘 같은 크기로 보이고, 앞에 무엇이 지나가도 그보다 앞에 뜬다.
            float depth = FindDepth(eye, halfHeight);
            float unit = depth * halfHeight;
            Vector3 center = eye.position + eye.forward * depth;
            Vector3 At(Vector2 place) => center + (eye.right * place.x + eye.up * place.y) * unit;

            float sinceBurst = time - flyTime;
            if (!hasBurst && sinceBurst >= 0f)
            {
                hasBurst = true;
                carol.Play();
            }
            float fade = Mathf.SmoothStep(0f, 1f, (sinceBurst - song + fadeTime) / fadeTime);
            Vector2 burst = Vector2.up * textCenter;

            // 첫 줄은 별과 함께 터져 나오고, 다음 줄은 앞 줄이 사라진 자리에 나타난다.
            int current = Mathf.Clamp((int)(sinceBurst / lineTime), 0, lines.Length - 1);
            List<Vector2> line = lines[current];
            float age = sinceBurst - current * lineTime;
            float spread = current == 0 ? EaseOut(age / spreadTime) : 1f;
            float appear = current == 0 ? 1f : Mathf.SmoothStep(0f, 1f, age / changeTime);
            float leave = Mathf.SmoothStep(0f, 1f, (lineTime - age) / (current == lines.Length - 1 ? fadeTime : changeTime));
            Color shown = new(1f, 1f, 1f, appear * leave);
            for (int i = 0; i < line.Count; i++)
            {
                Vector2 place = Vector2.Lerp(burst, line[i], spread);
                float size = spacing * spread * unit; // 퍼지면서 커진다.
                float twinkle = 0.92f + 0.08f * Mathf.Sin(time * 7f + i);
                Draw(ref dots[i], At(place), size * dotScale * twinkle, 0f, lineColors[current] * shown);
                Draw(ref shades[i], At(place), size * haloScale, 0f, haloColor * shown);
            }

            // 가운데에서 커졌다 사라지는 큰 별
            float pop = Mathf.Clamp01(sinceBurst / spreadTime);
            Draw(ref shapes[0], At(burst), Mathf.Sin(pop * Mathf.PI) * bigStarSize * unit, 40f * pop, starColors[0]);

            // 성냥에서 나와 빙글 돌며 가운데로 모이는 불씨
            Vector3 flame = heldMatch.FlamePosition;
            for (int i = 0; i < trailCount; i++)
            {
                float along = (time - i * 0.025f) / (flyTime - trailCount * 0.025f);
                float curl = along * 9f + i * 0.35f;
                Vector2 swing = new Vector2(Mathf.Cos(curl), Mathf.Sin(curl)) * (0.16f * Mathf.Sin(Mathf.Clamp01(along) * Mathf.PI));
                Vector3 place = Vector3.Lerp(flame, At(burst), Mathf.SmoothStep(0f, 1f, along)) + (eye.right * swing.x + eye.up * swing.y) * unit;
                float size = along <= 0f || sinceBurst > 0f ? 0f : starSize * (1f - 0.6f * i / trailCount) * Vector3.Dot(place - eye.position, eye.forward) * halfHeight;
                Draw(ref shapes[1 + i], place, size, curl * Mathf.Rad2Deg, starColors[i % 2]);
            }

            // 사방으로 퍼졌다가 눈처럼 천천히 내려오는 별
            for (int i = 0; i < starCount; i++)
            {
                float reach = Mathf.Sqrt((i + 6f) / (starCount + 6f)), angle = i * GoldenAngle;
                Vector2 place = burst * 0.5f + Vector2.Scale(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * reach, starSpread) * EaseOut(sinceBurst / (spreadTime * 1.4f));
                place += new Vector2(0.03f * Mathf.Sin(time * 1.3f + i), -0.05f * Mathf.Max(0f, sinceBurst));
                float twinkle = 0.65f + 0.35f * Mathf.Sin(time * 4f + i * 1.7f);
                float size = sinceBurst < 0f ? 0f : starSize * (0.55f + 0.45f * Mathf.Sin(i * 5.3f)) * twinkle * (1f - fade) * unit;
                Draw(ref shapes[1 + trailCount + i], At(place), Mathf.Max(0f, size), i * 40f + 25f * time, starColors[i % starColors.Length]);
            }

            sparks.SetParticles(dots, line.Count);
            halos.SetParticles(shades, line.Count);
            stars.SetParticles(shapes, shapes.Length);
            yield return null;
        }
        sparks.Clear();
        halos.Clear();
        stars.Clear();
    }

    static float EaseOut(float t)
    {
        float rest = 1f - Mathf.Clamp01(t);
        return 1f - rest * rest * rest;
    }

    static void Draw(ref ParticleSystem.Particle particle, Vector3 position, float size, float turn, Color color)
    {
        (particle.position, particle.startSize, particle.rotation, particle.startColor) = (position, size, turn, color);
        particle.startLifetime = particle.remainingLifetime = 1f;
    }

    /// <summary>글자가 지나는 폭을 살펴, 앞을 막은 것보다 가까운 거리를 고른다.</summary>
    float FindDepth(Transform eye, float halfHeight)
    {
        float depth = farthest;
        for (float side = -1f; side <= 1f; side += 0.5f)
        {
            Vector3 way = eye.forward + eye.right * (side * textWidth * widestAspect * halfHeight) + eye.up * (textCenter * halfHeight);
            if (Physics.SphereCast(eye.position, margin, way, out RaycastHit hit, farthest * way.magnitude, ~0, QueryTriggerInteraction.Ignore))
                depth = Mathf.Min(depth, hit.distance / way.magnitude - margin);
        }
        return Mathf.Max(depth, nearest);
    }

    /// <summary>점으로 그린 글자를 화면 가운데에서 잰 자리로 바꾼다. 줄마다 같은 자리의 가운데에 놓고, 점의 크기는 가장 긴 줄에 맞춘다.</summary>
    List<Vector2>[] LayOutText(out float spacing)
    {
        string[][] lines = dotText.text.Replace("\r", "").Trim('\n').Split("\n\n").Select(line => line.Split('\n')).ToArray();
        spacing = 2f * textWidth * Mathf.Min(followCamera.Aspect, widestAspect) / lines.Max(rows => Columns(rows));
        List<Vector2>[] layout = new List<Vector2>[lines.Length];
        for (int n = 0; n < lines.Length; n++)
        {
            string[] rows = lines[n];
            Vector2 middle = new((Columns(rows) - 1) / 2f, (rows.Length - 1) / 2f);
            layout[n] = new List<Vector2>();
            for (int y = 0; y < rows.Length; y++)
                for (int x = 0; x < rows[y].Length; x++)
                    if (rows[y][x] == DotMark) layout[n].Add(new Vector2(x - middle.x, middle.y - y) * spacing + Vector2.up * textCenter);
        }
        return layout;
    }

    static int Columns(string[] rows) => rows.Max(row => row.Length);
}
