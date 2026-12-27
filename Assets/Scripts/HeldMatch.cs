using UnityEngine;

/// <summary>손에 든 성냥. 켜져 있는 동안 팔을 들어 올리고 손을 따라다닌다. 캐릭터의 눈으로 볼 때는 화면 오른쪽 아래에 든다.</summary>
[DefaultExecutionOrder(1)] // 카메라가 자리를 잡은 뒤에 따라간다.
public class HeldMatch : MonoBehaviour
{
    [SerializeField] Transform upperArm;
    [SerializeField] Transform lowerArm;
    [SerializeField] Transform hand;
    [Tooltip("몸에서 본 위팔과 아래팔의 방향")]
    [SerializeField] Vector3 upperArmDirection = new(0.8f, -0.25f, 0.5f);
    [SerializeField] Vector3 lowerArmDirection = new(0.3f, 0.9f, 0.3f);
    [Tooltip("손목에서 성냥까지 (미터)")]
    [SerializeField] Vector3 offset = new(0.03f, 0.22f, 0.03f);
    [Tooltip("팔을 드는 데 걸리는 시간 (초)")]
    [SerializeField] float raiseTime = 0.4f;

    [SerializeField] Transform fire;
    [SerializeField] FollowCamera view;
    [Tooltip("캐릭터의 눈으로 볼 때 불꽃의 자리. 화면 가운데가 0, 오른쪽과 위쪽 끝이 1이다. 글자보다 오른쪽에 둔다.")]
    [SerializeField] Vector2 viewPlace = new(0.87f, -0.52f);
    [Tooltip("그때 카메라에서 떨어진 거리 (미터)")]
    [SerializeField] float viewDepth = 0.36f;
    [Tooltip("불꽃이 일렁이는 정도와 빠르기")]
    [SerializeField] Vector2 flicker = new(0.09f, 11f);

    float raised;
    bool lowering;
    Vector3 fireSize;

    public Vector3 FlamePosition => fire.position;

    void Awake() => fireSize = fire.localScale;

    void OnEnable() => (raised, lowering) = (0f, false);

    /// <summary>팔을 내리고 성냥을 치운다.</summary>
    public void PutAway() => lowering = true;

    // 서기 동작이 팔의 자세를 정한 뒤에 덮어써야 해서 LateUpdate를 쓴다.
    void LateUpdate()
    {
        raised = Mathf.MoveTowards(raised, lowering ? 0f : 1f, Time.deltaTime / raiseTime);
        float weight = Mathf.SmoothStep(0f, 1f, raised);
        Quaternion body = transform.parent.rotation;
        Point(upperArm, lowerArm, body * upperArmDirection, weight);
        Point(lowerArm, hand, body * lowerArmDirection, weight);

        Transform eye = view.transform;
        float unit = viewDepth * Mathf.Tan(view.FieldOfView * Mathf.Deg2Rad / 2f);
        Vector3 inView = eye.position + eye.forward * viewDepth + (eye.right * (viewPlace.x * view.Aspect) + eye.up * viewPlace.y) * unit;
        transform.SetPositionAndRotation(Vector3.Lerp(hand.position + body * offset, inView, view.Closeness), Quaternion.Slerp(body, eye.rotation, view.Closeness));
        // 당겨 볼 때도 화면에서 같은 크기로 보이게 한다.
        transform.localScale = Vector3.one * Mathf.Lerp(1f, view.FieldOfView / view.WideFieldOfView, view.Closeness);
        fire.rotation = eye.rotation;
        fire.localScale = fireSize * (1f + flicker.x * Mathf.Sin(Time.time * flicker.y) * Mathf.Sin(Time.time * flicker.y * 0.37f));
        if (lowering && raised == 0f) gameObject.SetActive(false);
    }

    static void Point(Transform bone, Transform next, Vector3 direction, float weight)
    {
        Quaternion turn = Quaternion.FromToRotation(next.position - bone.position, direction);
        bone.rotation = Quaternion.Slerp(Quaternion.identity, turn, weight) * bone.rotation;
    }
}
