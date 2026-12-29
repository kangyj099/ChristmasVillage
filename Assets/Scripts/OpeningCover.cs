using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>게임을 켤 때 화면을 덮고 있다가 서서히 사라지는 단색. 처음 그리는 한 장은 재질의 색이 뒤섞여서 이 뒤에서 미리 그린다.</summary>
public class OpeningCover : MonoBehaviour
{
    [SerializeField] Image cover;
    [Tooltip("덮은 채로 미리 그리는 장 수")]
    [SerializeField] int hiddenFrames = 3;
    [Tooltip("사라지기 전에 덮고 있는 시간 (초)")]
    [SerializeField] float holdTime = 0.3f;
    [Tooltip("사라지는 시간 (초)")]
    [SerializeField] float fadeTime = 0.9f;

    IEnumerator Start()
    {
        while (!SplashScreen.isFinished) yield return null;
        for (int i = 0; i < hiddenFrames; i++) yield return null;
        yield return new WaitForSeconds(holdTime);

        Color color = cover.color;
        for (float time = 0f; time < fadeTime; time += Time.deltaTime)
        {
            color.a = 1f - Mathf.SmoothStep(0f, 1f, time / fadeTime);
            cover.color = color;
            yield return null;
        }
        gameObject.SetActive(false);
    }
}
