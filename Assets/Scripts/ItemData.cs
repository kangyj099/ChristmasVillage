using UnityEngine;

/// <summary>아이템 한 종류의 이름, 설명, 그림.</summary>
[CreateAssetMenu(menuName = "Christmas Village/Item")]
public class ItemData : ScriptableObject
{
    [SerializeField] string displayName;
    [SerializeField, TextArea] string description;
    [SerializeField] Sprite icon;
    [Tooltip("받았을 때 화면에 뜨는 말")]
    [SerializeField] string pickupMessage;

    public string DisplayName => displayName;
    public string Description => description;
    public Sprite Icon => icon;
    public string PickupMessage => pickupMessage;
}
