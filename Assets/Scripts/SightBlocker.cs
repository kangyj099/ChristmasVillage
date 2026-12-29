using UnityEngine;

/// <summary>성냥 장면에서 트리를 가리면 숨길 수 있는 것. 보이는 모양을 감싼 충돌체와 함께 둔다.</summary>
public class SightBlocker : MonoBehaviour
{
    [Tooltip("가까이에서 보는 모델과 멀리서 보는 모델")]
    [SerializeField] Renderer[] looks;

    public Renderer[] Looks => looks;
}
