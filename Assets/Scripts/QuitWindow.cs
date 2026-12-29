using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>화면 가운데에 떠서 게임을 끝낼지 묻는 창.</summary>
public class QuitWindow : MonoBehaviour
{
    [SerializeField] GameObject panel;
    [SerializeField] Button yesButton;
    [SerializeField] Button noButton;

    public bool IsOpen => panel.activeSelf;

    /// <summary>게임을 끄는 일. 에디터에서는 게임이 꺼지지 않아서, 시험할 때 다른 것으로 바꿔 끼운다.</summary>
    public Action Quit { get; set; } = Application.Quit;

    void Awake()
    {
        yesButton.onClick.AddListener(() => Quit());
        noButton.onClick.AddListener(Close);
        panel.SetActive(false);
    }

    public void Open()
    {
        panel.SetActive(true);
        // 키보드의 화살표와 엔터로도 고를 수 있게 한다. 엔터를 잘못 눌러 꺼지지 않도록 "아니"부터 고른 채로 연다.
        EventSystem.current.SetSelectedGameObject(noButton.gameObject);
    }

    public void Close() => panel.SetActive(false);
}
