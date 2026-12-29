using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>눈과 트리 사이를 가리는 집과 나무를 잠시 옅어지게 해 숨기고, 다시 나타나게 한다.</summary>
public class SightClearer : MonoBehaviour
{
    static readonly int Fade = Shader.PropertyToID("_SightFade"); // StorybookLighting.hlsl이 읽는다. 0이면 다 보이고 1이면 안 보인다.

    [Tooltip("집과 나무의 재질. 옅어지는 동안만 fading으로 바꾼다.")]
    [SerializeField] Material solid;
    [SerializeField] Material fading;
    [SerializeField] LayerMask blockerLayers;
    [Tooltip("사라지거나 나타나는 데 걸리는 시간 (초)")]
    [SerializeField] float fadeTime = 0.8f;
    [Tooltip("가리는지 살필 자리. 가로는 트리 반지름, 세로는 트리 키에 대한 비율이다.")]
    [SerializeField] Vector2[] lookPoints = { new(0f, 0.05f), new(-0.9f, 0.3f), new(0f, 0.3f), new(0.9f, 0.3f), new(-0.6f, 0.6f), new(0f, 0.6f), new(0.6f, 0.6f), new(0f, 0.85f), new(0f, 1f) };
    [SerializeField] float treeRadius = 0.85f;

    readonly HashSet<SightBlocker> hidden = new();
    bool clearing;
    float faded;

    /// <summary>숨긴 것이 하나도 없는지.</summary>
    public bool IsRestored => hidden.Count == 0;

    /// <summary>wall이 숨긴 집이나 나무의 충돌체인지.</summary>
    public bool Hides(Collider wall) => wall.GetComponentInChildren<SightBlocker>() is SightBlocker blocker && hidden.Contains(blocker);

    public void Clear(Vector3 eye, Npc tree)
    {
        ShowAll();
        Vector3 side = Vector3.Cross(Vector3.up, tree.transform.position - eye).normalized * treeRadius;
        foreach (Vector2 part in lookPoints)
        {
            Vector3 point = tree.transform.position + side * part.x + Vector3.up * (tree.Height * part.y);
            // 눈이 나뭇가지 속에 있어도 찾아내려고 트리에서 눈 쪽으로 살핀다.
            foreach (RaycastHit hit in Physics.RaycastAll(point, eye - point, Vector3.Distance(eye, point), blockerLayers, QueryTriggerInteraction.Collide))
                if (hit.collider.TryGetComponent(out SightBlocker blocker) && hidden.Add(blocker))
                    foreach (Renderer look in blocker.Looks) look.sharedMaterial = fading;
        }
        clearing = true;
    }

    public void Restore() => clearing = false;

    void Update()
    {
        if (IsRestored) return;
        faded = Mathf.MoveTowards(faded, clearing ? 1f : 0f, Time.deltaTime / fadeTime);
        Shader.SetGlobalFloat(Fade, faded);
        // 다 사라지면 그림자만 남긴다. 그림자까지 없애면 땅의 밝기가 갑자기 바뀐다.
        foreach (SightBlocker blocker in hidden)
            foreach (Renderer look in blocker.Looks) look.shadowCastingMode = faded == 1f ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        if (faded == 0f && !clearing) ShowAll();
    }

    void OnDisable() => ShowAll();

    void ShowAll()
    {
        foreach (SightBlocker blocker in hidden)
            foreach (Renderer look in blocker.Looks)
                if (look != null) (look.sharedMaterial, look.shadowCastingMode) = (solid, ShadowCastingMode.On);
        hidden.Clear();
        (clearing, faded) = (false, 0f);
        Shader.SetGlobalFloat(Fade, 0f);
    }
}
