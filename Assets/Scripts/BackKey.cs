using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>안드로이드의 뒤로 가기(키보드의 Esc). 열린 창을 닫고, 열린 창이 없으면 게임을 끝낼지 묻는다.</summary>
public class BackKey : MonoBehaviour
{
    [SerializeField] InputActionReference backAction;
    [SerializeField] DialogueWindow dialogue;
    [SerializeField] InventoryWindow inventoryWindow;
    [SerializeField] QuitWindow quitWindow;
    [SerializeField] EndingSequence ending;
    [SerializeField] OpeningCover opening;

    void OnEnable() => backAction.action.Enable();

    void Update()
    {
        if (!backAction.action.WasPressedThisFrame() || opening.isActiveAndEnabled || ending.IsPlaying) return;
        if (quitWindow.IsOpen) quitWindow.Close();
        else if (dialogue.IsOpen) dialogue.Cancel();
        else if (inventoryWindow.IsOpen) inventoryWindow.Close();
        else quitWindow.Open();
    }
}
