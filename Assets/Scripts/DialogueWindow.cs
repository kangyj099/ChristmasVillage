using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>대화창. 대사와 선택지를 보여 주고, 무엇을 골랐는지와 닫혔는지를 부른 쪽에 알린다.</summary>
public class DialogueWindow : MonoBehaviour
{
    [SerializeField] GameObject panel;
    [SerializeField] Text speakerText;
    [SerializeField] Text lineText;
    [Tooltip("화면 어디를 눌러도 대화를 닫는 투명 버튼")]
    [SerializeField] Button closeButton;
    [SerializeField] Button[] choiceButtons;

    Choice[] choices;
    Action<Choice> onChosen;
    Action onClosed;

    public bool IsOpen => panel.activeSelf;

    void Awake()
    {
        closeButton.onClick.AddListener(Close);
        for (int i = 0; i < choiceButtons.Length; i++)
        {
            int index = i;
            choiceButtons[i].onClick.AddListener(() => Choose(choices[index]));
        }
        panel.SetActive(false);
    }

    public void Show(DialogueData dialogue, Action<Choice> onChosen, Action onClosed)
    {
        this.onChosen = onChosen;
        this.onClosed = onClosed;
        panel.SetActive(true);
        speakerText.text = dialogue.Speaker;
        ShowLine(dialogue.Line, dialogue.Choices);
    }

    /// <summary>고를 것이 없는 대사일 때만 닫는다.</summary>
    public void Close()
    {
        if (IsOpen && choices.Length == 0) Cancel();
    }

    /// <summary>고르지 않았어도 닫는다.</summary>
    public void Cancel()
    {
        panel.SetActive(false);
        onClosed();
    }

    void Choose(Choice choice)
    {
        onChosen(choice);
        ShowLine(choice.PickReply(), Array.Empty<Choice>());
    }

    void ShowLine(string line, Choice[] choices)
    {
        this.choices = choices;
        lineText.text = line;
        closeButton.gameObject.SetActive(choices.Length == 0);
        for (int i = 0; i < choiceButtons.Length; i++)
        {
            choiceButtons[i].gameObject.SetActive(i < choices.Length);
            if (i < choices.Length) choiceButtons[i].GetComponentInChildren<Text>().text = choices[i].Label;
        }
        // 키보드의 화살표와 엔터로도 고를 수 있게 한다.
        Button first = choices.Length > 0 ? choiceButtons[0] : closeButton;
        EventSystem.current.SetSelectedGameObject(first.gameObject);
    }
}
