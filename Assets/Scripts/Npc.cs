using UnityEngine;

/// <summary>말을 걸 수 있는 캐릭터. 대화하는 동안 플레이어를 바라보고, 끝나면 원래 방향으로 돌아간다.</summary>
[RequireComponent(typeof(Collider))]
public class Npc : MonoBehaviour
{
    [SerializeField] DialogueData dialogue;
    [Tooltip("몸을 돌리는 빠르기 (1초에 도는 각도)")]
    [SerializeField] float turnSpeed = 240f;

    Collider body;
    Transform listener;

    /// <summary>대화하지 않을 때 바라볼 방향.</summary>
    public Quaternion RestFacing { get; set; }
    public bool IsTalking => listener != null;
    public DialogueData Dialogue => dialogue;
    public float Height => body.bounds.size.y;

    void Awake()
    {
        body = GetComponent<Collider>();
        RestFacing = transform.rotation;
    }

    void Update()
    {
        Quaternion facing = RestFacing;
        if (IsTalking)
        {
            Vector3 toListener = listener.position - transform.position;
            toListener.y = 0f;
            facing = Quaternion.LookRotation(toListener);
        }
        transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, turnSpeed * Time.deltaTime);
    }

    /// <summary>몸 겉면까지의 거리. 덩치가 큰 캐릭터도 겉에서 말을 걸 수 있게 한다.</summary>
    public float DistanceTo(Vector3 point) => Vector3.Distance(point, body.ClosestPoint(point));

    /// <summary>나아가는 쪽 앞에 point가 가까이 있는지. 걷는 줄에서 옆으로 halfWidth 넘게 비켜 있으면 앞이 아니다.</summary>
    public bool IsAhead(Vector3 point, float distance, float halfWidth)
    {
        Vector3 toPoint = Quaternion.Inverse(RestFacing) * (point - transform.position);
        return toPoint.magnitude < distance && toPoint.z > 0f && Mathf.Abs(toPoint.x) < halfWidth;
    }

    public void Talk(Transform player, Inventory inventory, DialogueWindow window)
    {
        listener = player;
        window.Show(dialogue, choice => GiveGift(choice, inventory), () => listener = null);
    }

    static void GiveGift(Choice choice, Inventory inventory)
    {
        if (choice.Gift != null && !inventory.Has(choice.Gift)) inventory.Add(choice.Gift);
    }
}
