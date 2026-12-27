using System;
using UnityEngine;

/// <summary>캐릭터 한 명의 대사. 선택지가 비어 있으면 첫 대사만 하고 끝난다.</summary>
[CreateAssetMenu(menuName = "Christmas Village/Dialogue")]
public class DialogueData : ScriptableObject
{
    [SerializeField] string speaker;
    [SerializeField, TextArea] string line;
    [SerializeField] Choice[] choices;

    public string Speaker => speaker;
    public string Line => line;
    public Choice[] Choices => choices;
}

/// <summary>플레이어가 고를 수 있는 답 하나. 답을 고르면 replies 가운데 하나가 무작위로 나온다.</summary>
[Serializable]
public class Choice
{
    [SerializeField] string label;
    [SerializeField, TextArea] string[] replies;
    [Tooltip("이 답을 고르면 받는 아이템. 없으면 비워 둔다.")]
    [SerializeField] ItemData gift;

    public string Label => label;
    public ItemData Gift => gift;
    public string PickReply() => replies[UnityEngine.Random.Range(0, replies.Length)];
}
