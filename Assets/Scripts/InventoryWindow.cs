using UnityEngine;
using UnityEngine.UI;

/// <summary>가방 화면. 가진 아이템을 한 줄씩 보여 주고 "사용하기"를 누르면 쓴다.</summary>
public class InventoryWindow : MonoBehaviour
{
    [SerializeField] Inventory inventory;
    [SerializeField] GameObject panel;
    [SerializeField] Button openButton;
    [SerializeField] Button closeButton;
    [SerializeField] GameObject emptyMessage;
    [Tooltip("아이템 한 줄의 본. 이것을 복사해 쓰고, 본은 꺼 둔다.")]
    [SerializeField] ItemRow rowTemplate;

    public bool IsOpen => panel.activeSelf;

    void Awake()
    {
        openButton.onClick.AddListener(() => panel.SetActive(true));
        closeButton.onClick.AddListener(Close);
        inventory.Changed += Refresh;
        rowTemplate.gameObject.SetActive(false);
        panel.SetActive(false);
        Refresh();
    }

    public void Close() => panel.SetActive(false);

    void OnDestroy() => inventory.Changed -= Refresh;

    void Refresh()
    {
        Transform rows = rowTemplate.transform.parent;
        foreach (Transform row in rows)
            if (row != rowTemplate.transform) Destroy(row.gameObject);

        foreach (ItemData item in inventory.Items)
        {
            ItemRow row = Instantiate(rowTemplate, rows);
            row.gameObject.SetActive(true);
            row.Show(item, Use);
        }
        emptyMessage.SetActive(inventory.Items.Count == 0);
    }

    void Use(ItemData item)
    {
        panel.SetActive(false);
        inventory.Use(item);
    }
}
