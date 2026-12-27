using UnityEngine;

/// <summary>정한 길을 따라 마을을 천천히 돈다. 대화 중이거나 플레이어가 앞을 막으면 멈춘다. 길은 집과 나무, 루돌프가 도는 원을 비켜 놓아야 한다.</summary>
[RequireComponent(typeof(Npc))]
public class Stroll : MonoBehaviour
{
    [SerializeField] Transform player;
    [Tooltip("차례로 지나는 자리 (x, z). 끝까지 가면 처음 자리로 이어진다.")]
    [SerializeField] Vector2[] route;
    [Tooltip("걷는 빠르기. 플레이어보다 느려야 따라잡아 말을 걸 수 있다. (1초에 가는 미터)")]
    [SerializeField] float speed = 0.6f; // [임시]
    [Tooltip("걸으면서 방향을 바꾸는 빠르기 (1초에 도는 각도)")]
    [SerializeField] float turnSpeed = 90f;
    [Tooltip("자리에 이만큼 가까워지면 다음 자리로 향한다 (미터)")]
    [SerializeField] float arriveDistance = 0.4f;
    [Tooltip("플레이어가 앞에 이만큼 가까이 있으면 멈춘다 (미터)")]
    [SerializeField] float stopDistance = 1.2f;
    [Tooltip("걷는 줄에서 이만큼 옆으로 비켜 있으면 지나간다. 두 사람의 몸 너비보다 넓어야 한다. (미터)")]
    [SerializeField] float passWidth = 0.75f;

    Npc npc;
    int next;

    void Awake() => npc = GetComponent<Npc>();

    void Update()
    {
        if (npc.IsTalking) return;
        if (ToNext().magnitude < arriveDistance) next = (next + 1) % route.Length;
        Vector3 way = ToNext().normalized;
        npc.RestFacing = Quaternion.RotateTowards(npc.RestFacing, Quaternion.LookRotation(way), turnSpeed * Time.deltaTime);
        if (npc.IsAhead(player.position, stopDistance, passWidth)) return;
        // 보는 쪽으로만 나아가야 발이 옆으로 미끄러지지 않는다. 갈 곳이 옆에 있을수록 천천히 걷는다.
        transform.position += transform.forward * (speed * Mathf.Max(0f, Vector3.Dot(transform.forward, way)) * Time.deltaTime);
    }

    Vector3 ToNext() => new(route[next].x - transform.position.x, 0f, route[next].y - transform.position.z);
}
