using UnityEngine;

/// <summary>카메라 구멍과 둥근 모서리, 홈 막대를 피한 자리에 이 칸을 맞춘다. 휴대폰을 돌리면 다시 맞춘다.</summary>
[RequireComponent(typeof(RectTransform))]
public class SafeArea : MonoBehaviour
{
    Rect fitted;
    Vector2 screen;

    void OnEnable() => Fit();

    void Update()
    {
        if (Screen.safeArea != fitted || new Vector2(Screen.width, Screen.height) != screen) Fit();
    }

    void Fit()
    {
        (fitted, screen) = (Screen.safeArea, new Vector2(Screen.width, Screen.height));
        RectTransform area = (RectTransform)transform;
        (area.anchorMin, area.anchorMax) = (fitted.min / screen, fitted.max / screen);
    }
}
