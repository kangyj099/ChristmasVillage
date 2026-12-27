using UnityEngine;

/// <summary>루돌프가 수레를 끌고 트리 둘레를 돈다. 대화 중이거나 앞이 막히면 멈춘다.</summary>
[RequireComponent(typeof(Npc))]
public class RudolphPatrol : MonoBehaviour
{
    [SerializeField] Transform center;
    [SerializeField] Transform cart;
    [SerializeField] Transform player;
    [Tooltip("도는 원의 반지름 (미터)")]
    [SerializeField] float radius = 4.5f;
    [Tooltip("밟고 다닌 눈길이 파인 깊이 (미터)")]
    [SerializeField] float trackDepth = 0.07f;
    [Tooltip("걷는 빠르기 (1초에 가는 미터)")]
    [SerializeField] float speed = 0.85f;
    [Tooltip("루돌프와 수레 사이의 거리 (미터)")]
    [SerializeField] float cartGap = 1.6f;
    [Tooltip("플레이어가 앞에 이만큼 가까이 있으면 멈춘다 (미터)")]
    [SerializeField] float stopDistance = 1.4f;

    Npc npc;
    float walked;

    void Awake()
    {
        npc = GetComponent<Npc>();
        Place();
        transform.rotation = npc.RestFacing;
    }

    void Update()
    {
        if (npc.IsTalking || IsBlocked()) return;
        walked += speed * Time.deltaTime;
        Place();
    }

    void Place()
    {
        transform.position = PointAt(walked);
        npc.RestFacing = FacingAt(walked);
        cart.SetPositionAndRotation(PointAt(walked - cartGap), FacingAt(walked - cartGap));
    }

    bool IsBlocked()
    {
        Vector3 toPlayer = player.position - transform.position;
        return toPlayer.magnitude < stopDistance && Vector3.Dot(toPlayer, npc.RestFacing * Vector3.forward) > 0f;
    }

    /// <summary>원을 따라 distance미터 걸어간 자리.</summary>
    Vector3 PointAt(float distance) => center.position + Quaternion.Euler(0f, Angle(distance), 0f) * new Vector3(radius, -trackDepth, 0f);

    Quaternion FacingAt(float distance) => Quaternion.Euler(0f, Angle(distance) + 180f, 0f);

    float Angle(float distance) => distance / radius * Mathf.Rad2Deg;
}
