using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>의상 세 벌의 재질을 만들고, 앞뒤 모습을 사진으로 저장한다. 저장할 폴더는 실행 인자 -previewDir로 받는다.</summary>
public static class CostumePreview
{
    const string CostumeDir = "Assets/Art/Costumes/";
    const string Cardigan = "SnowmanCardigan", Rudolph = "RudolphSet", Tree = "TreeCostume";
    const string HeadBone = "J_Bip_C_Head";
    const string PreviewDirArg = "-previewDir";
    const int Width = 1200, Height = 1200;

    public static void Capture()
    {
        string[] args = Environment.GetCommandLineArgs();
        string dir = args[Array.IndexOf(args, PreviewDirArg) + 1];

        foreach (string name in new[] { Cardigan, Rudolph, Tree }) Prepare(name);

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        Light sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.shadows = LightShadows.Soft;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.72f, 0.74f, 0.88f);

        GameObject tree = Spawn(Tree), cardigan = Spawn(Cardigan), rudolph = Spawn(Rudolph);
        foreach (GameObject costume in new[] { tree, cardigan, rudolph }) Report(costume);

        // 루돌프는 머리 뼈에 붙여야 하는 의상이라, 트리의 뼈대를 빌려 자리와 방향이 맞는지 본다.
        GameObject wearer = Spawn(Tree);
        Transform head = wearer.GetComponentsInChildren<Transform>().First(t => t.name == HeadBone);
        Debug.Log($"[미리보기] 머리 뼈 위치 {head.position:F3} 방향 {head.eulerAngles:F1} 크기 {head.lossyScale:F3}");
        rudolph.transform.SetParent(head, false);
        Debug.Log($"[미리보기] 붙인 뒤 루돌프 방향 {rudolph.transform.eulerAngles:F1}");

        Shoot(tree, sun, dir);
        Shoot(cardigan, sun, dir);
        wearer.GetComponentInChildren<SkinnedMeshRenderer>().enabled = false;
        Shoot(rudolph, sun, dir);
    }

    static void Prepare(string name)
    {
        ModelImporter model = (ModelImporter)AssetImporter.GetAtPath(CostumeDir + name + ".fbx");
        model.materialImportMode = ModelImporterMaterialImportMode.None;
        model.importAnimation = false;
        model.SaveAndReimport();

        string path = CostumeDir + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find("Christmas Village/Storybook");
        if (material == null) AssetDatabase.CreateAsset(material = new Material(shader), path);
        material.shader = shader;
        material.CopyPropertiesFromMaterial(new Material(shader));
        material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CostumeDir + name + ".png"));
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();
    }

    static GameObject Spawn(string name)
    {
        GameObject costume = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(CostumeDir + name + ".fbx"));
        costume.name = name;
        Material material = AssetDatabase.LoadAssetAtPath<Material>(CostumeDir + name + ".mat");
        foreach (Renderer part in costume.GetComponentsInChildren<Renderer>())
            part.sharedMaterials = part.sharedMaterials.Select(_ => material).ToArray();
        return costume;
    }

    static void Report(GameObject costume)
    {
        foreach (Renderer part in costume.GetComponentsInChildren<Renderer>())
        {
            Mesh mesh = part is SkinnedMeshRenderer skin ? skin.sharedMesh : part.GetComponent<MeshFilter>().sharedMesh;
            int bones = part is SkinnedMeshRenderer s ? s.bones.Length : 0;
            Debug.Log($"[미리보기] {costume.name}/{part.name} 삼각형 {mesh.triangles.Length / 3} 정점 {mesh.vertexCount} 뼈 {bones} 최소 {part.bounds.min:F3} 최대 {part.bounds.max:F3} 방향 {part.transform.eulerAngles:F1}");
        }
    }

    static void Shoot(GameObject target, Light sun, string dir)
    {
        Renderer[] all = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
        bool[] shown = all.Select(r => r.enabled).ToArray();
        foreach (Renderer r in all) r.enabled &= r.transform.IsChildOf(target.transform);

        Renderer[] parts = target.GetComponentsInChildren<Renderer>();
        Bounds box = parts[0].bounds;
        foreach (Renderer r in parts) box.Encapsulate(r.bounds);

        Camera camera = new GameObject("Camera").AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.62f, 0.66f, 0.78f);
        camera.orthographic = true;
        camera.orthographicSize = Mathf.Max(box.extents.x, box.extents.y) * 1.08f;
        camera.nearClipPlane = 0.01f;
        RenderTexture image = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        camera.targetTexture = image;

        foreach ((string side, Vector3 look) in new[] { ("front", Vector3.back), ("back", Vector3.forward) })
        {
            camera.transform.SetPositionAndRotation(box.center - look * 5f, Quaternion.LookRotation(look));
            sun.transform.rotation = camera.transform.rotation * Quaternion.Euler(35f, 30f, 0f);
            camera.Render();
            RenderTexture.active = image;
            Texture2D shot = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            shot.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            File.WriteAllBytes(Path.Combine(dir, $"unity_{target.name}_{side}.png"), shot.EncodeToPNG());
            RenderTexture.active = null;
        }
        UnityEngine.Object.DestroyImmediate(camera.gameObject);
        for (int i = 0; i < all.Length; i++) all[i].enabled = shown[i];
    }
}
