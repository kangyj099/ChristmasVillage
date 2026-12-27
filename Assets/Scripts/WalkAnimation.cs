using UnityEngine;

/// <summary>실제로 움직인 빠르기를 보고 서기와 걷기 동작을 바꾼다. 걷기의 재생 속도도 맞춰 발이 미끄러지지 않게 한다.</summary>
[RequireComponent(typeof(Animator))]
public class WalkAnimation : MonoBehaviour
{
    static readonly int Walking = Animator.StringToHash("Walking"), Pace = Animator.StringToHash("Pace");

    [Tooltip("걷기 동작을 제 속도로 재생할 때 나아가는 빠르기 (1초에 가는 미터)")]
    [SerializeField] float strideSpeed = 0.85f;
    [Tooltip("제자리에서 돌 때 두 발이 그리는 원의 반지름 (미터)")]
    [SerializeField] float footRadius = 0.15f;
    [Tooltip("이보다 느리면 서 있는 것으로 본다 (1초에 가는 미터)")]
    [SerializeField] float stillSpeed = 0.1f;

    Animator animator;
    Vector3 lastPosition;
    Quaternion lastRotation;

    void Awake()
    {
        animator = GetComponent<Animator>();
        transform.GetPositionAndRotation(out lastPosition, out lastRotation);
    }

    void LateUpdate()
    {
        if (Time.deltaTime == 0f) return;
        Vector3 moved = transform.position - lastPosition;
        moved.y = 0f;
        float turned = Quaternion.Angle(lastRotation, transform.rotation) * Mathf.Deg2Rad * footRadius;
        float speed = Mathf.Max(moved.magnitude, turned) / Time.deltaTime;
        transform.GetPositionAndRotation(out lastPosition, out lastRotation);

        animator.SetBool(Walking, speed > stillSpeed);
        if (speed > stillSpeed) animator.SetFloat(Pace, speed / strideSpeed);
    }
}
