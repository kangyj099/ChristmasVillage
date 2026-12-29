using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>아이템을 받으면 알림을 띄우고, 화살표와 커졌다 작아지는 가방 버튼으로 가방을 가리킨다.</summary>
public class ItemNotice : MonoBehaviour
{
    [SerializeField] Inventory inventory;
    [SerializeField] GameObject notice;
    [SerializeField] Image icon;
    [SerializeField] Text message;
    [SerializeField] RectTransform arrow;
    [SerializeField] RectTransform bagButton;
    [Tooltip("알림이 떠 있는 시간 (초)")]
    [SerializeField] float showTime = 4f;
    [Tooltip("1초에 강조가 되풀이되는 횟수")]
    [SerializeField] float pulsesPerSecond = 1.5f;
    [Tooltip("가방 버튼이 커지는 정도 (0.15면 15퍼센트)")]
    [SerializeField] float bagGrowth = 0.15f;
    [Tooltip("화살표가 가방 쪽으로 움직이는 거리 (화면 단위)")]
    [SerializeField] float arrowSwing = 24f;

    void Awake()
    {
        notice.SetActive(false);
        inventory.Added += OnItemAdded;
    }

    void OnDestroy() => inventory.Added -= OnItemAdded;

    void OnItemAdded(ItemData item) => StartCoroutine(PointAtBag(item));

    IEnumerator PointAtBag(ItemData item)
    {
        // 대화하는 동안에는 가방 버튼이 숨어 있으므로, 대화가 끝나 버튼이 나올 때까지 기다린다.
        yield return new WaitUntil(() => bagButton.gameObject.activeInHierarchy);

        icon.sprite = item.Icon;
        message.text = item.PickupMessage;
        notice.SetActive(true);
        Vector2 arrowHome = arrow.anchoredPosition;
        // 가방을 열면 버튼이 숨으므로 안내도 함께 끝난다.
        for (float time = 0f; time < showTime && bagButton.gameObject.activeInHierarchy; time += Time.deltaTime)
        {
            float pulse = (1f - Mathf.Cos(time * pulsesPerSecond * 2f * Mathf.PI)) / 2f;
            bagButton.localScale = Vector3.one * (1f + bagGrowth * pulse);
            arrow.anchoredPosition = arrowHome + Vector2.right * (arrowSwing * pulse);
            yield return null;
        }
        bagButton.localScale = Vector3.one;
        arrow.anchoredPosition = arrowHome;
        notice.SetActive(false);
    }
}
