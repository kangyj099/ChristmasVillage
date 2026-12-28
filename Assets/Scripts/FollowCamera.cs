using UnityEngine;

/// <summary>플레이어를 뒤에서 따라가는 카메라. 사이에 벽이나 나무가 있으면 위로 올라가 넘겨다본다. 대화할 때는 두 사람을, 성냥을 쓸 때는 캐릭터의 눈으로 본다.</summary>
[RequireComponent(typeof(Camera))]
public class FollowCamera : MonoBehaviour
{
    [SerializeField] Transform target;
    [Tooltip("플레이어 발에서 바라보는 자리까지의 높이 (미터)")]
    [SerializeField] float focusHeight = 2.2f;
    [SerializeField] float distance = 5f;
    [Tooltip("위아래 각도의 처음 값과 한계 (도)")]
    [SerializeField] float pitch = 10f;
    [SerializeField] float minPitch = -5f;
    [SerializeField] float maxPitch = 50f;
    [Tooltip("화면 너비만큼 끌었을 때 도는 각도")]
    [SerializeField] float degreesPerScreen = 180f;
    [Tooltip("가림을 살피는 공의 반지름 (미터)")]
    [SerializeField] float probeRadius = 0.25f;
    [SerializeField] LayerMask blockers;
    [Header("집이나 나무에 가릴 때. 캐릭터를 가운데 두고 위로 올라가고, 다 올라가도 가리면 다가간다.")]
    [Tooltip("올라가는 가장 가파른 각도 (도)")]
    [SerializeField] float highestPitch = 70f; // [임시]
    [Tooltip("가리지 않는 각도를 찾을 때 올려 보는 간격 (도)")]
    [SerializeField] float pitchStep = 5f;
    [Tooltip("발에서 가슴까지의 높이. 여기가 보이는지 살피고, 다가갈수록 여기에 가까운 곳을 본다. (미터)")]
    [SerializeField] float chestHeight = 1.2f;
    [Tooltip("캐릭터에게 가장 가까이 다가간 거리 (미터)")]
    [SerializeField] float closestDistance = 1.2f; // [임시]
    [Tooltip("옮겨 가는 데 걸리는 시간. 작을수록 빠르다. (초)")]
    [SerializeField] float dodgeTime = 0.35f; // [임시]
    [Tooltip("가림이 풀린 뒤 이만큼 기다렸다가 돌아온다. 나무 사이를 걸을 때 오르내리지 않게 한다. (초)")]
    [SerializeField] float returnDelay = 0.8f; // [임시]
    [Header("대화할 때. 플레이어의 어깨 뒤에서 두 사람을 비스듬히 본다.")]
    [Tooltip("두 사람을 잇는 줄에서 옆으로 비킨 각도 (도). 앞의 것이 막히면 다음 것을 쓴다.")]
    [SerializeField] float[] talkSides = { 35f, 60f, 90f, 120f };
    [Tooltip("바라보는 자리의 높이. 대화창이 아래쪽을 가려서 허리보다 높게 잡는다. (미터)")]
    [SerializeField] float talkFocusHeight = 1.5f;
    [SerializeField] float talkPitch = 6f;
    [SerializeField] float talkDistance = 3.8f;
    [Tooltip("상대가 클 때 물러나는 거리. 상대 키의 몇 배인지")]
    [SerializeField] float talkDistancePerHeight = 1.7f;
    [Tooltip("대화 화면으로 오가는 데 걸리는 시간 (초)")]
    [SerializeField] float talkBlendTime = 0.6f;
    [Tooltip("대화 화면의 방향으로 도는 빠르기 (1초에 도는 각도)")]
    [SerializeField] float talkTurnSpeed = 240f;

    [Header("성냥을 쓸 때. 머리 위를 넘어 눈앞으로 내려가, 캐릭터가 보는 것을 보여 준다.")]
    [SerializeField] float eyeHeight = 1.5f;
    [Tooltip("몸 가운데에서 앞으로 나온 거리. 머리카락이 화면에 걸리지 않을 만큼 나온다. (미터)")]
    [SerializeField] float eyeForward = 0.13f;
    [Tooltip("보는 것이 화면 높이에서 차지하는 비율. 멀면 이만큼 보일 때까지 당겨 본다.")]
    [SerializeField] float eyeSubjectShare = 0.8f;
    [Tooltip("앞에 뜨는 글자가 화면에서 차지하는 가장 큰 비율. 글자가 넘치면 이만큼이 될 때까지 넓게 본다.")]
    [SerializeField] float eyeTextShare = 0.8f;
    [Tooltip("눈앞까지 다가가는 데 걸리는 시간 (초)")]
    [SerializeField] float eyeTime = 1.6f;
    [Tooltip("다가가기 전에 보는 것 쪽으로 도는 빠르기 (1초에 도는 각도)")]
    [SerializeField] float eyeTurnSpeed = 240f;

    [Tooltip("눈앞에서 고개가 천천히 흔들리는 거리 (미터). 가까운 것과 먼 것이 어긋나 보여 깊이가 느껴진다.")]
    [SerializeField] float eyeSway = 0.012f; // [임시]
    [Tooltip("한 번 흔들리는 데 걸리는 시간 (초)")]
    [SerializeField] float eyeSwayTime = 5f; // [임시]

    float yaw;
    float swayedFor;
    float lift, liftGoal, liftSpeed; // 사용자가 정한 각도에 더한 각도
    float room, roomGoal, roomSpeed; // 캐릭터와의 거리
    float clearFor;
    float groundHeight;
    bool throughEyes;
    float eyeBlend;
    float eyeYaw;
    float eyePitch;
    float eyeSubjectAngle;
    Vector2 eyeText; // 눈길에서 글자 끝까지 (눈에서 1미터 떨어진 곳에서 잰 길이)
    float yawBefore;
    float fieldOfView;
    Camera lens;
    Npc speaker;
    Vector3 talkFocus;
    float talkRoom;
    float talkYaw;
    float talkBlend;

    bool IsWatchingTalk => speaker != null && speaker.IsTalking;

    /// <summary>플레이어가 선 자리. 눈길의 턱을 넘을 때 화면이 튀지 않게 높이는 처음 값을 쓴다.</summary>
    Vector3 Feet => new(target.position.x, groundHeight, target.position.z);

    /// <summary>캐릭터의 눈앞에 다 다가갔는지.</summary>
    public bool IsAtEyes => throughEyes && eyeBlend == 1f;
    /// <summary>눈앞에서 물러나 원래 자리와 방향으로 돌아왔는지.</summary>
    public bool IsBack => !throughEyes && eyeBlend == 0f && yaw == yawBefore;
    /// <summary>눈앞에 내려선 정도. 뒤에서 볼 때 0, 눈앞에서 1.</summary>
    public float Closeness => Mathf.SmoothStep(0f, 1f, (eyeBlend - 0.5f) / 0.5f);
    public float FieldOfView => lens.fieldOfView;
    public float Aspect => lens.aspect;

    void Awake()
    {
        lens = GetComponent<Camera>();
        fieldOfView = lens.fieldOfView;
        (yaw, groundHeight) = (target.eulerAngles.y, target.position.y);
        yawBefore = yaw;
        room = roomGoal = distance;
    }

    public void Turn(Vector2 dragPixels)
    {
        if (!IsBack || IsWatchingTalk) return;
        float degreesPerPixel = degreesPerScreen / Screen.width;
        yawBefore = yaw += dragPixels.x * degreesPerPixel;
        pitch = Mathf.Clamp(pitch - dragPixels.y * degreesPerPixel, minPitch, maxPitch);
    }

    /// <summary>대화가 끝날 때까지 두 사람을 함께 담는다. 카메라가 물러날 자리가 있고 지금 방향과 가까운 쪽을 고른다.</summary>
    public void WatchTalk(Npc npc)
    {
        speaker = npc;
        Vector3 toSpeaker = npc.transform.position - target.position;
        toSpeaker.y = 0f;
        talkFocus = Feet + toSpeaker / 2f + Vector3.up * talkFocusHeight;
        talkRoom = Mathf.Max(talkDistance, npc.Height * talkDistancePerHeight);

        float line = Quaternion.LookRotation(toSpeaker).eulerAngles.y;
        float widest = -1f;
        foreach (float side in talkSides)
        {
            float near = Mathf.Abs(Mathf.DeltaAngle(yaw, line + side)) < Mathf.Abs(Mathf.DeltaAngle(yaw, line - side)) ? side : -side;
            foreach (float candidate in new[] { line + near, line - near })
            {
                float room = RoomBehind(talkFocus, Quaternion.Euler(talkPitch, candidate, 0f) * Vector3.back, talkRoom);
                if (room > widest) (talkYaw, widest) = (candidate, room);
            }
            if (widest >= talkRoom) return;
        }
    }

    /// <summary>캐릭터의 눈으로 subject에 선 것과 그 앞에 뜨는 글자를 본다. 먼저 그쪽으로 돌고 나서 다가간다. 다가갈 눈의 자리를 돌려준다.</summary>
    public Vector3 LookThroughEyes(Vector3 subject, float subjectHeight, Vector2 text)
    {
        throughEyes = true;
        yawBefore = yaw;
        Vector3 toMiddle = subject + Vector3.up * subjectHeight / 2f - (target.position + Vector3.up * eyeHeight);
        Vector3 look = Quaternion.LookRotation(toMiddle).eulerAngles;
        (eyePitch, eyeYaw) = (Mathf.DeltaAngle(0f, look.x), look.y);
        eyeSubjectAngle = 2f * Mathf.Atan(subjectHeight / 2f / toMiddle.magnitude) * Mathf.Rad2Deg;
        eyeText = text;
        return target.position + Vector3.up * eyeHeight + Quaternion.Euler(0f, eyeYaw, 0f) * Vector3.forward * eyeForward;
    }

    /// <summary>눈앞에서의 시야각. 트리에 맞춰 당기되, 글자가 다 들어오는 것보다 좁히지 않는다. 도중에 휴대폰을 돌려도 맞게 바뀐다.</summary>
    float EyeFieldOfView
    {
        get
        {
            float forText = 2f * Mathf.Atan(Mathf.Max(eyeText.x / lens.aspect, eyeText.y) / eyeTextShare) * Mathf.Rad2Deg;
            return Mathf.Max(forText, Mathf.Min(eyeSubjectAngle / eyeSubjectShare, fieldOfView));
        }
    }

    public void WatchPlayer() => throughEyes = false;

    // 플레이어가 걸은 뒤의 자리를 따라가야 화면이 떨리지 않아 LateUpdate를 쓴다.
    void LateUpdate()
    {
        if (IsWatchingTalk) yawBefore = yaw = Mathf.MoveTowardsAngle(yaw, talkYaw, talkTurnSpeed * Time.deltaTime);
        talkBlend = Mathf.MoveTowards(talkBlend, IsWatchingTalk ? 1f : 0f, Time.deltaTime / talkBlendTime);

        // 돌고 나서 다가가고, 다 물러난 뒤에 원래 방향으로 돈다. 눈앞에서 돌면 머리나 팔이 화면에 걸린다.
        if (!throughEyes) eyeBlend = Mathf.MoveTowards(eyeBlend, 0f, Time.deltaTime / eyeTime);
        else if (Mathf.DeltaAngle(yaw, eyeYaw) == 0f) eyeBlend = Mathf.MoveTowards(eyeBlend, 1f, Time.deltaTime / eyeTime);
        if (eyeBlend == 0f) yaw = Mathf.MoveTowardsAngle(yaw, throughEyes ? eyeYaw : yawBefore, eyeTurnSpeed * Time.deltaTime);

        // 성냥 장면에서는 올라간 각도와 거리를 그대로 두어, 끝나면 처음 자리로 돌아온다.
        if (IsBack) DodgeBlockers();
        float walkPitch = LiftedPitch(lift);
        float walkRoom = IsBack ? room : Mathf.Min(room, ClearRoom(walkPitch));

        float talk = Mathf.SmoothStep(0f, 1f, talkBlend);
        float groundPitch = Mathf.Lerp(walkPitch, talkPitch, talk);
        Vector3 focus = Vector3.Lerp(Feet + Vector3.up * Mathf.Lerp(chestHeight, focusHeight, walkRoom / distance), talkFocus, talk);
        Vector3 back = Quaternion.Euler(groundPitch, yaw, 0f) * Vector3.back;
        Vector3 position = focus + back * (talk == 0f ? walkRoom : Mathf.Lerp(walkRoom, RoomBehind(focus, back, talkRoom), talk));

        // 앞의 3/4 동안 머리 위까지 가고, 뒤의 절반 동안 눈높이로 내려간다.
        float forward = Mathf.SmoothStep(0f, 1f, eyeBlend / 0.75f), down = Closeness;
        Vector3 overHead = target.position + // 경계석을 밟고 서면 머리도 높아진다.
            Vector3.up * focusHeight + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * eyeForward;
        position = Vector3.Lerp(position, overHead, forward);
        position.y = Mathf.Lerp(position.y, target.position.y + eyeHeight, down);
        // 눈앞에 다 다가간 뒤에 멈춘 자리에서부터 서서히 흔들린다.
        swayedFor = IsAtEyes ? swayedFor + Time.deltaTime : eyeBlend == 0f ? 0f : swayedFor;
        float swing = swayedFor * 2f * Mathf.PI / eyeSwayTime;
        position += transform.right * (eyeSway * Mathf.Sin(swing) * down) + Vector3.up * (eyeSway * 0.3f * Mathf.Sin(swing * 0.6f) * down);
        lens.fieldOfView = Mathf.Lerp(fieldOfView, EyeFieldOfView, down);
        // 가파르게 내려다보던 중이었으면 머리 위에 닿기 전에 각도를 낮춘다. 그대로 지나가면 머리 안쪽이 비친다.
        float eyeward = Mathf.Lerp(Mathf.Lerp(groundPitch, pitch, forward), eyePitch, down);
        transform.SetPositionAndRotation(position, Quaternion.Euler(eyeward, yaw, 0f));
    }

    /// <summary>캐릭터가 가리면 위로 올라가고, 풀리면 잠깐 기다렸다가 돌아온다.</summary>
    void DodgeBlockers()
    {
        float seen = pitch;
        while (ClearRoom(seen) < distance && seen < highestPitch) seen = Mathf.Min(seen + pitchStep, highestPitch);
        // 덜 가린다고 조금씩 내려오면 나무 사이에서 오르내린다. 사용자가 보던 각도에서 다 보일 때만 내려온다.
        float wantedLift = seen == pitch ? 0f : Mathf.Max(liftGoal, seen - pitch);
        float wantedRoom = ClearRoom(LiftedPitch(wantedLift));

        if (wantedLift >= liftGoal && wantedRoom <= roomGoal) clearFor = 0f;
        else clearFor += Time.deltaTime;
        bool canReturn = clearFor >= returnDelay;
        liftGoal = canReturn ? wantedLift : Mathf.Max(liftGoal, wantedLift);
        roomGoal = canReturn ? wantedRoom : Mathf.Min(roomGoal, wantedRoom);

        lift = Mathf.SmoothDamp(lift, liftGoal, ref liftSpeed, dodgeTime);
        room = Mathf.SmoothDamp(room, roomGoal, ref roomSpeed, dodgeTime);
    }

    float LiftedPitch(float by) => Mathf.Min(pitch + by, Mathf.Max(pitch, highestPitch));

    /// <summary>이 각도로 물러날 때 가슴이 가리지 않고 보이는 가장 먼 거리. 머리에 닿지 않게 closestDistance보다는 멀다.</summary>
    float ClearRoom(float atPitch)
    {
        // 거리가 달라지면 보는 높이도 달라져, 카메라는 가슴에서 뻗은 이 곧은 줄 위를 오간다.
        Vector3 line = Quaternion.Euler(atPitch, yaw, 0f) * Vector3.back + Vector3.up * ((focusHeight - chestHeight) / distance);
        return Mathf.Max(RoomBehind(Feet + Vector3.up * chestHeight, line.normalized, distance * line.magnitude) / line.magnitude, closestDistance);
    }

    /// <summary>가리는 것 없이 카메라가 물러날 수 있는 거리.</summary>
    float RoomBehind(Vector3 focus, Vector3 back, float wanted)
    {
        bool blocked = Physics.SphereCast(focus, probeRadius, back, out RaycastHit hit, wanted, blockers, QueryTriggerInteraction.Ignore);
        return blocked ? hit.distance : wanted;
    }
}
