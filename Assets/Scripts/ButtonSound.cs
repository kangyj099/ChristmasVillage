using UnityEngine;
using UnityEngine.UI;

/// <summary>이 버튼을 누르면 소리를 낸다.</summary>
[RequireComponent(typeof(Button))]
public class ButtonSound : MonoBehaviour
{
    [SerializeField] UiSound sound;

    void Awake() => GetComponent<Button>().onClick.AddListener(sound.Tap);
}
