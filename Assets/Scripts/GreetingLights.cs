using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

/// <summary>마을 공간에 떠 있는 작은 불빛들. 거리는 저마다 다르지만 눈의 자리에서 보면 겹쳐서 글자로 읽힌다.</summary>
public class GreetingLights : MonoBehaviour
{
    const float GoldenRatio = 0.618034f; // 이만큼씩 건너뛰면 이웃한 불빛의 거리가 서로 크게 달라진다.

    [Tooltip("불빛 하나를 이루는 그림. 아래에서부터 번지는 빛, 알, 알의 밝은 곳, 켜질 때 피는 막대 불꽃이다.")]
    [SerializeField] ParticleSystem glows;
    [SerializeField] ParticleSystem bulbs;
    [SerializeField] ParticleSystem cores;
    [SerializeField] ParticleSystem sparkles;
    [Tooltip("불빛의 자리. Tools/draw_greeting.py가 만든다.")]
    [SerializeField] TextAsset dotText;
    [Tooltip("돌아다니는 것. 불빛이 몸속에 박혀 보이지 않게, 닿은 불빛은 지나갈 때까지 꺼 둔다.")]
    [SerializeField] Collider[] walkers;
    [SerializeField] SightClearer sight;

    [Header("글자의 크기와 자리. 눈에서 1미터 떨어진 곳에서 잰 길이 (미터). 화면 모양과 카메라 배율이 달라도 늘 같다.")]
    [Tooltip("소문자 x의 높이")]
    [SerializeField] float letterSize = 0.074f; // [임시]
    [Tooltip("눈길에서 글자 가운데까지 올라간 높이")]
    [SerializeField] float textRise = 0.14f; // [임시]
    [Tooltip("가운데 거리에 있는 불빛 알의 지름. 가장자리가 옅어져 이보다 작아 보인다. 글자 크기에 대한 비율이다.")]
    [SerializeField] float bulbSize = 0.336f; // [임시]
    [Tooltip("알마다 크기가 다른 정도")]
    [SerializeField] float sizeVariety = 0.18f; // [임시]
    [Tooltip("먼 불빛을 키워 그리는 정도. 0이면 거리만큼 작아 보이고, 1이면 멀어도 똑같은 크기로 보인다.")]
    [SerializeField, Range(0f, 1f)] float sizeByDepth = 0.65f; // [임시]
    [Tooltip("알 지름의 몇 배로 그리는지")]
    [SerializeField] float glowScale = 2f, coreScale = 0.43f, sparkleScale = 2.9f; // [임시]
    [SerializeField] float glowStrength = 0.35f; // [임시]
    [Tooltip("불빛마다 하나를 고른다. 트리 전구와 섞여 보이지 않게 금빛이 많다.")]
    [SerializeField] Color[] colors = { new(1f, 0.8f, 0.28f), new(1f, 0.8f, 0.28f), new(1f, 0.95f, 0.7f), new(1f, 0.95f, 0.7f), new(1f, 0.66f, 0.2f), new(1f, 0.42f, 0.36f) }; // [임시]

    [Header("눈에서 떨어진 거리 (미터)")]
    [SerializeField] float nearest = 0.9f; // [임시]
    [SerializeField] float farthest = 3.6f; // [임시]
    [Tooltip("벽이나 트리에 바짝 붙었을 때의 거리. 카메라가 그릴 수 있는 가장 가까운 거리보다 멀어야 한다.")]
    [SerializeField] float closest = 0.4f;
    [Tooltip("벽이나 나무, 돌아다니는 것과 띄우는 틈")]
    [SerializeField] float margin = 0.15f;

    [Header("시간 (초)")]
    [Tooltip("첫 불빛부터 마지막 불빛이 켜질 때까지")]
    [SerializeField] float bloomSpan = 1.8f; // [임시]
    [Tooltip("불빛 하나가 부풀었다가 제 크기가 될 때까지")]
    [SerializeField] float bloomTime = 0.5f; // [임시]
    [Tooltip("글자 한 줄의 불빛이 모두 꺼지는 데 걸리는 시간")]
    [SerializeField] float fadeTime = 1f; // [임시]

    /// <summary>불빛 하나. 자리는 한 번 정하면 움직이지 않는다.</summary>
    class Light
    {
        public Vector3 Place;
        public float Size;
        public Color Color;
        public float BloomAt;
        public float FadeAt;
        public float Lit = 1f; // 돌아다니는 것이 닿으면 0이 된다.
    }

    ParticleSystem.Particle[] glow, bulb, core, sparkle; // 프레임마다 다시 채워 쓴다.

    /// <summary>눈길에서 글자의 가장 먼 끝까지. x는 옆으로, y는 위아래로 벌어진 정도이고 눈에서 1미터 떨어진 곳에서 잰다. 카메라가 이만큼 담는다.</summary>
    public Vector2 Reach
    {
        get
        {
            Vector2[] places = ReadDots().SelectMany(line => line).Select(Place).ToArray();
            return new Vector2(places.Max(place => Mathf.Abs(place.x)), places.Max(place => Mathf.Abs(place.y)));
        }
    }

    Vector2 Place(Vector2 dot) => dot * letterSize + Vector2.up * textRise;

    /// <summary>글자 줄마다 time을 똑같이 나눠 차례로 켰다가 끈다. eye가 보는 쪽에 띄운다.</summary>
    public IEnumerator Shine(Pose eye, float time)
    {
        Vector2[][] lines = ReadDots();
        float lineTime = time / lines.Length, start = Time.time;
        int most = lines.Max(line => line.Length);
        (glow, bulb, core, sparkle) = (new ParticleSystem.Particle[most], new ParticleSystem.Particle[most], new ParticleSystem.Particle[most], new ParticleSystem.Particle[most]);
        for (int n = 0; n < lines.Length; n++)
        {
            List<Light> lights = Hang(lines[n], eye, lineTime);
            for (float age = Time.time - start - n * lineTime; age < lineTime; age = Time.time - start - n * lineTime)
            {
                Draw(lights, age);
                yield return null;
            }
        }
        Clear();
    }

    public void Clear()
    {
        foreach (ParticleSystem layer in new[] { glows, bulbs, cores, sparkles }) layer.Clear();
    }

    Vector2[][] ReadDots() => dotText.text.Replace("\r", "").Trim().Split("\n\n").Select(line => line.Split('\n').Select(row =>
    {
        string[] place = row.Split(' ');
        return new Vector2(float.Parse(place[0], CultureInfo.InvariantCulture), float.Parse(place[1], CultureInfo.InvariantCulture));
    }).ToArray()).ToArray();

    /// <summary>눈에서 글자의 점마다 선을 긋고, 그 선 위의 서로 다른 거리에 불빛을 건다.</summary>
    List<Light> Hang(Vector2[] dots, Pose eye, float lineTime)
    {
        float width = dots.Max(dot => dot.x) - dots.Min(dot => dot.x);
        List<Light> lights = new();
        for (int i = 0; i < dots.Length; i++)
        {
            Vector2 place = Place(dots[i]);
            Vector3 way = eye.rotation * new Vector3(place.x, place.y, 1f);
            float room = Mathf.Max(ClearRoom(eye.position, way), closest), near = Mathf.Min(nearest, room);
            float depth = Mathf.Lerp(near, room, i * GoldenRatio % 1f), middle = Mathf.Sqrt(near * room);
            lights.Add(new Light
            {
                Place = eye.position + way * depth,
                // 멀수록 작게 보여야 깊이가 느껴지지만, 거리만큼 다 작아지면 글자가 읽히지 않아 일부만 따른다.
                Size = bulbSize * letterSize * middle * Mathf.Pow(depth / middle, sizeByDepth) * (1f + Random.Range(-sizeVariety, sizeVariety)),
                Color = colors[Random.Range(0, colors.Length)],
            });
        }
        // 왼쪽이 조금 먼저, 그래도 여기저기서 켜진다.
        int[] order = Enumerable.Range(0, dots.Length).OrderBy(i => dots[i].x / width * 0.7f + Random.value).ToArray();
        for (int rank = 0; rank < order.Length; rank++) lights[order[rank]].BloomAt = bloomSpan * rank / order.Length;
        foreach (Light light in lights) light.FadeAt = lineTime - fadeTime * Random.Range(0.5f, 1f);
        return lights;
    }

    /// <summary>벽이나 나무에 닿기 전까지 way의 몇 배를 갈 수 있는지. 트리를 보려고 숨긴 집과 나무는 없는 것으로 친다.</summary>
    float ClearRoom(Vector3 from, Vector3 way)
    {
        float room = farthest;
        foreach (RaycastHit hit in Physics.SphereCastAll(from, margin, way, farthest * way.magnitude, ~0, QueryTriggerInteraction.Ignore))
            if (hit.distance > 0f && !sight.Hides(hit.collider)) room = Mathf.Min(room, hit.distance / way.magnitude); // 0이면 이미 닿아 있던 플레이어의 몸이다.
        return room;
    }

    bool IsTouched(Light light)
    {
        foreach (Collider walker in walkers)
            if (Vector3.Distance(walker.ClosestPoint(light.Place), light.Place) < margin + light.Size) return true;
        return false;
    }

    void Draw(List<Light> lights, float age)
    {
        int count = lights.Count;
        for (int i = 0; i < count; i++)
        {
            Light light = lights[i];
            light.Lit = Mathf.MoveTowards(light.Lit, IsTouched(light) ? 0f : 1f, Time.deltaTime / bloomTime);

            float bloom = (age - light.BloomAt) / bloomTime;
            float fade = Mathf.SmoothStep(1f, 0f, (age - light.FadeAt) / (fadeTime * 0.5f)) * light.Lit;
            float size = bloom <= 0f ? 0f : light.Size * Swell(bloom) * Mathf.Lerp(0.6f, 1f, fade);
            float flicker = 0.88f + 0.12f * Mathf.Sin(Time.time * 2.6f + i * 1.7f);
            glow[i] = Particle(light.Place, size * glowScale, 0f, light.Color, glowStrength * flicker * fade);
            bulb[i] = Particle(light.Place, size, 0f, light.Color, fade);
            core[i] = Particle(light.Place, size * coreScale, 0f, Color.white, flicker * fade);
            float open = Mathf.Clamp01(bloom);
            sparkle[i] = Particle(light.Place, bloom <= 0f ? 0f : light.Size * sparkleScale * (1f - (1f - open) * (1f - open)), i * 47f, Color.Lerp(light.Color, Color.white, 0.6f), (1f - open) * fade);
        }
        glows.SetParticles(glow, count);
        bulbs.SetParticles(bulb, count);
        cores.SetParticles(core, count);
        sparkles.SetParticles(sparkle, count);
    }

    /// <summary>0에서 커져 제 크기를 조금 넘었다가 1로 돌아온다.</summary>
    static float Swell(float t)
    {
        const float Over = 2.8f;
        float rest = Mathf.Clamp01(t) - 1f;
        return 1f + (Over + 1f) * rest * rest * rest + Over * rest * rest;
    }

    static ParticleSystem.Particle Particle(Vector3 place, float size, float turn, Color color, float alpha)
    {
        color.a = alpha;
        return new ParticleSystem.Particle { position = place, startSize = size, rotation = turn, startColor = color, startLifetime = 1f, remainingLifetime = 1f };
    }
}
