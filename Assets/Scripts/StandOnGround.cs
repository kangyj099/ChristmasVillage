using UnityEngine;

/// <summary>보이는 몸을 발밑 바닥에 붙인다. 충돌 통은 바닥에서 조금 떨어져 서고 비탈에서는 더 뜨기 때문이다.</summary>
public class StandOnGround : MonoBehaviour
{
    [Tooltip("몸 가운데에서 한쪽 발까지 (미터)")]
    [SerializeField] float footOffset = 0.1f;
    [Tooltip("신발이 눈에 눌려 들어가는 깊이 (미터)")]
    [SerializeField] float sink = 0.015f;
    [Tooltip("바닥 높이가 바뀔 때 몸이 따라가는 빠르기 (1초에 가는 미터)")]
    [SerializeField] float followSpeed = 3f;
    [Tooltip("이 높이에서 아래로 바닥을 찾는다. 충돌 통 안쪽이어야 한다. (미터)")]
    [SerializeField] float probeHeight = 0.6f;

    Transform root;
    float height;

    void Awake() => root = transform.parent;

    void Start() => height = FindGround();

    void LateUpdate()
    {
        height = Mathf.MoveTowards(height, FindGround(), followSpeed * Time.deltaTime);
        Vector3 at = root.position;
        at.y = height;
        transform.position = at;
    }

    /// <summary>두 발 자리 가운데 낮은 쪽. 비탈에서 한쪽 발이 뜨는 대신 다른 발이 눈에 묻힌다.</summary>
    float FindGround()
    {
        Vector3 side = root.right * footOffset;
        return Mathf.Min(GroundAt(root.position - side), GroundAt(root.position + side)) - sink;
    }

    float GroundAt(Vector3 foot) =>
        Physics.Raycast(foot + Vector3.up * probeHeight, Vector3.down, out RaycastHit hit, probeHeight * 2f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : root.position.y;
}
