using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>가방 안의 아이템 한 줄.</summary>
public class ItemRow : MonoBehaviour
{
    [SerializeField] Image icon;
    [SerializeField] Text nameText;
    [SerializeField] Text descriptionText;
    [SerializeField] Button useButton;

    public void Show(ItemData item, Action<ItemData> onUse)
    {
        icon.sprite = item.Icon;
        nameText.text = item.DisplayName;
        descriptionText.text = item.Description;
        useButton.onClick.AddListener(() => onUse(item));
    }
}
