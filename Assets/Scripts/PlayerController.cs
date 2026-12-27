using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>플레이어의 걷기와 말 걸기. 화면 조이스틱과 키보드가 같은 Move 동작으로 들어온다.</summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [SerializeField] InputActionReference moveAction;
    [SerializeField] InputActionReference talkAction;
    [Tooltip("걷는 빠르기 (1초에 가는 미터)")]
    [SerializeField] float walkSpeed = 1f;
    [Tooltip("이보다 느리면 서 있는 것으로 본다 (1초에 가는 미터)")]
    [SerializeField] float stillSpeed = 0.1f;
    [Tooltip("몸을 돌리는 빠르기 (1초에 도는 각도)")]
    [SerializeField] float turnSpeed = 540f;
    [Tooltip("말을 걸 수 있는 거리 (미터)")]
    [SerializeField] float talkDistance = 1.8f;

    [SerializeField] FollowCamera view;
    [SerializeField] Inventory inventory;
    [SerializeField] DialogueWindow dialogue;
    [SerializeField] InventoryWindow inventoryWindow;
    [SerializeField] QuitWindow quitWindow;
    [SerializeField] EndingSequence ending;
    [SerializeField] Button talkButton;
    [Tooltip("조이스틱과 가방 버튼. 창이 열려 있거나 성냥 장면이 나오는 동안 숨긴다.")]
    [SerializeField] GameObject controls;

    CharacterController body;
    Npc[] npcs;
    Npc nearest;

    /// <summary>스스로 걸어서 실제로 나아가고 있는지. 벽에 막히거나 수레에 밀릴 때는 아니다.</summary>
    public bool IsWalking { get; private set; }

    void Awake()
    {
        body = GetComponent<CharacterController>();
        npcs = FindObjectsByType<Npc>(FindObjectsSortMode.None);
        talkButton.onClick.AddListener(TalkToNearest);
    }

    void OnEnable()
    {
        moveAction.action.Enable();
        talkAction.action.Enable();
    }

    void Update()
    {
        bool canAct = !dialogue.IsOpen && !inventoryWindow.IsOpen && !quitWindow.IsOpen && !ending.IsPlaying;
        controls.SetActive(canAct);
        Walk(canAct ? moveAction.action.ReadValue<Vector2>() : Vector2.zero);

        nearest = canAct ? FindNearest() : null;
        talkButton.gameObject.SetActive(nearest != null);

        if (!talkAction.action.WasPressedThisFrame()) return;
        if (dialogue.IsOpen) dialogue.Close();
        else TalkToNearest();
    }

    void Walk(Vector2 input)
    {
        // 화면에서 위쪽이 앞이 되도록, 카메라가 보는 방향을 기준으로 걷는다.
        Vector3 direction = Quaternion.Euler(0f, view.transform.eulerAngles.y, 0f) * new Vector3(input.x, 0f, input.y);
        // 멈춰 있을 때도 불러야 움직이는 수레와 겹쳤을 때 밖으로 밀려난다.
        body.SimpleMove(direction * walkSpeed);
        IsWalking = direction != Vector3.zero && new Vector2(body.velocity.x, body.velocity.z).magnitude > stillSpeed;
        if (direction != Vector3.zero)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), turnSpeed * Time.deltaTime);
    }

    Npc FindNearest()
    {
        Npc closest = npcs.OrderBy(npc => npc.DistanceTo(transform.position)).First();
        return closest.DistanceTo(transform.position) <= talkDistance ? closest : null;
    }

    void TalkToNearest()
    {
        if (nearest == null) return;
        nearest.Talk(transform, inventory, dialogue);
        view.WatchTalk(nearest);
    }
}
