using System.Collections;
using UnityEngine;

/// <summary>성냥을 쓰면 트리를 바라보고, 캐릭터 앞에 떠오른 불빛이 글자로 보인다. 캐롤이 끝나면 다시 돌아다닐 수 있다.</summary>
public class EndingSequence : MonoBehaviour
{
    [SerializeField] Inventory inventory;
    [SerializeField] ItemData match;
    [SerializeField] FollowCamera followCamera;
    [SerializeField] Transform player;
    [SerializeField] Npc tree;
    [SerializeField] SightClearer sight;
    [SerializeField] HeldMatch heldMatch;
    [SerializeField] GreetingLights greeting;
    [Tooltip("첫 불빛이 켜질 때 한 번 울리는 캐롤. 이 길이를 글자 줄 수로 나눈 만큼씩 글자가 떠 있다.")]
    [SerializeField] AudioSource carol;

    [Tooltip("트리 쪽으로 몸을 돌리는 빠르기 (1초에 도는 각도)")]
    [SerializeField] float turnSpeed = 240f;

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

        carol.Play();
        float halfHeight = Mathf.Tan(followCamera.FieldOfView * Mathf.Deg2Rad / 2f);
        yield return greeting.Shine(new Pose(followCamera.transform.position, followCamera.transform.rotation), halfHeight, followCamera.Aspect, carol.clip.length);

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
        greeting.Clear();
        IsPlaying = false;
    }
}
