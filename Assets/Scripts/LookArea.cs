using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>화면의 빈 곳. 손가락이나 마우스로 끌면 카메라가 돈다.</summary>
public class LookArea : MonoBehaviour, IDragHandler
{
    [SerializeField] FollowCamera followCamera;

    public void OnDrag(PointerEventData drag) => followCamera.Turn(drag.delta);
}
