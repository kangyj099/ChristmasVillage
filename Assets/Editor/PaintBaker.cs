using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>구운 그림자 그림에서 비어 있는 칸에 붓 자국(g)과 하늘이 트인 정도(b)를 그려 넣는다. 게임은 그림자와 함께 한 번에 읽는다.</summary>
static class PaintBaker
{
    public static void Fill()
    {
        Material brush = new(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Editor/PaintBake.shader"));
        LightmapData[] maps = LightmapSettings.lightmaps;
        MeshRenderer[] looks = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
        float open = 0f;
        for (int i = 0; i < maps.Length; i++)
        {
            // 가져온 그림은 휴대폰용으로 압축되어 있어 원본 파일을 읽는다.
            string path = AssetDatabase.GetAssetPath(maps[i].shadowMask);
            Texture2D mask = new(2, 2, TextureFormat.RGBA32, false, true);
            mask.LoadImage(File.ReadAllBytes(path));
            Texture2D light = Raw(AssetDatabase.GetAssetPath(maps[i].lightmapColor));
            RenderTexture strokes = new(mask.width, mask.height, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            RenderTexture done = new(mask.width, mask.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            CommandBuffer draw = new();
            draw.SetRenderTarget(strokes);
            draw.ClearRenderTarget(false, true, Color.clear);
            foreach (MeshRenderer look in looks.Where(look => look.lightmapIndex == i))
            {
                MaterialPropertyBlock place = new();
                place.SetVector("_Place", look.lightmapScaleOffset);
                draw.DrawMesh(look.GetComponent<MeshFilter>().sharedMesh, look.localToWorldMatrix, brush, 0, 0, place);
            }
            Graphics.ExecuteCommandBuffer(draw);
            brush.SetTexture("_Strokes", strokes);
            brush.SetTexture("_Light", light);
            if (i == 0) open = OpenBrightness(light);
            brush.SetFloat("_Open", open);
            Graphics.Blit(mask, done, brush, 1);
            Texture2D picture = new(mask.width, mask.height, TextureFormat.RGB24, false, true);
            RenderTexture.active = done;
            picture.ReadPixels(new Rect(0, 0, mask.width, mask.height), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes(path, picture.EncodeToPNG());
            byte[] opens = picture.GetPixels32().Where(p => p.g != 127 && p.g != 128).Select(p => p.b).OrderBy(b => b).ToArray();
            Debug.Log($"[붓] {path} {mask.width}x{mask.height} 트인 정도 {opens[opens.Length / 20]} {opens[opens.Length / 4]} {opens[opens.Length / 2]} {opens[opens.Length * 3 / 4]} {opens[opens.Length * 19 / 20]}");
            AssetDatabase.ImportAsset(path);
            AssetDatabase.DeleteAsset(RawPath);
        }
    }

    /// <summary>
    /// 사람의 몸과 옷에 붓 자국과 틈새 명암을 꼭짓점 색으로 칠한다. 원래 모델은 그대로 두고 칠한 사본을 입힌다.
    /// 틈새는 꼭짓점에서 사방으로 선을 뻗어 가까이에서 막히는 비율로 알아낸다.
    /// </summary>
    public static void PaintPerson(GameObject root, string name)
    {
        const int Rays = 48;
        const float Reach = 0.45f; // 이보다 먼 것은 틈새로 치지 않는다. (m)
        Renderer[] parts = root.GetComponentsInChildren<Renderer>().Where(part => part.sharedMaterial.shader.name.Contains("Storybook")).ToArray();
        List<(Renderer part, Mesh source, Vector3[] places, Vector3[] normals)> bodies = new();
        List<GameObject> walls = new();
        foreach (Renderer part in parts)
        {
            Mesh source, posed;
            if (part is SkinnedMeshRenderer skin)
            {
                source = skin.sharedMesh;
                skin.BakeMesh(posed = new Mesh(), true);
            }
            else source = posed = part.GetComponent<MeshFilter>().sharedMesh;
            GameObject wall = new("Wall");
            Matrix4x4 at = part.transform.localToWorldMatrix;
            wall.transform.SetPositionAndRotation(at.GetPosition(), at.rotation);
            wall.transform.localScale = at.lossyScale;
            wall.AddComponent<MeshCollider>().sharedMesh = posed;
            walls.Add(wall);
            bodies.Add((part, source, posed.vertices.Select(at.MultiplyPoint3x4).ToArray(), posed.normals.Select(normal => at.MultiplyVector(normal).normalized).ToArray()));
        }
        Physics.SyncTransforms();
        HashSet<Collider> own = walls.Select(wall => wall.GetComponent<Collider>()).ToHashSet();
        Vector3[] ways = Enumerable.Range(0, Rays).Select(i =>
        {
            float up = 1f - (i + 0.5f) / Rays, turn = i * 2.39996f; // 반구에 고르게 퍼진 방향
            float flat = Mathf.Sqrt(1f - up * up);
            return new Vector3(Mathf.Cos(turn) * flat, Mathf.Sin(turn) * flat, up);
        }).ToArray();

        string path = $"Assets/Art/Characters/Painted{name}.asset";
        AssetDatabase.DeleteAsset(path);
        foreach ((Renderer part, Mesh source, Vector3[] places, Vector3[] normals) in bodies)
        {
            Mesh painted = Object.Instantiate(source);
            painted.name = source.name;
            Color[] colors = source.colors.Length > 0 ? source.colors : Enumerable.Repeat(Color.white, places.Length).ToArray();
            for (int i = 0; i < places.Length; i++)
            {
                Quaternion facing = Quaternion.FromToRotation(Vector3.forward, normals[i]);
                float blocked = 0f, all = 0f;
                foreach (Vector3 way in ways)
                {
                    all += way.z;
                    if (Physics.Raycast(places[i] + normals[i] * 0.008f, facing * way, out RaycastHit hit, Reach) && own.Contains(hit.collider)) blocked += way.z * (1f - hit.distance / Reach);
                }
                float open = Mathf.Pow(1f - blocked / all, 1.8f), stroke = Stroke(places[i], normals[i], 0.2f) * 0.18f;
                Color tint = Color.Lerp(new Color(0.42f, 0.4f, 0.58f), Color.white, open);
                float glow = colors[i].a;
                colors[i] *= new Color(tint.r * (1f + stroke), tint.g * (1f + stroke * 0.85f), tint.b * (1f + stroke * 0.65f));
                colors[i].a = glow;
            }
            painted.colors = colors;
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) == null) AssetDatabase.CreateAsset(painted, path);
            else AssetDatabase.AddObjectToAsset(painted, path);
            if (part is SkinnedMeshRenderer skin) skin.sharedMesh = painted;
            else part.GetComponent<MeshFilter>().sharedMesh = painted;
        }
        foreach (GameObject wall in walls) Object.DestroyImmediate(wall);
    }

    /// <summary>PaintBake 셰이더의 Strokes와 같은 방법으로 붓 자국의 진하기를 정한다.</summary>
    static float Stroke(Vector3 place, Vector3 normal, float size)
    {
        place /= size;
        Vector3Int cell = Vector3Int.FloorToInt(place);
        Vector3 side = Vector3.Cross(normal, new Vector3(0.35f, 1f, 0.2f)).normalized, up = Vector3.Cross(side, normal);
        float sum = 0f, weights = 0.0001f;
        for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++)
        {
            Vector3Int home = cell + new Vector3Int(x, y, z);
            System.Random random = new(home.x * 73856093 ^ home.y * 19349663 ^ home.z * 83492791);
            float Next() => (float)random.NextDouble();
            Vector3 away = place - home - new Vector3(Next(), Next(), Next());
            float angle = (Next() - 0.5f) * 2.2f + 0.7f, order = Next(), shade = Next() * 2f - 1f;
            Vector3 along = side * Mathf.Cos(angle) + up * Mathf.Sin(angle), across = Vector3.Cross(normal, along);
            Vector3 spot = new(Vector3.Dot(away, along) / 1.05f, Vector3.Dot(away, across) / 0.5f, Vector3.Dot(away, normal) / 0.9f);
            float weight = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.6f, 1f, spot.sqrMagnitude)) * Mathf.Exp(9f * order);
            (sum, weights) = (sum + shade * weight, weights + weight);
        }
        return sum / weights;
    }

    /// <summary>첫 그림의 대부분을 차지하는 트인 눈밭의 밝기.</summary>
    static float OpenBrightness(Texture2D light)
    {
        RenderTexture copy = new(light.width, light.height, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
        Graphics.Blit(light, copy);
        Texture2D readable = new(light.width, light.height, TextureFormat.RGBAFloat, false, true);
        RenderTexture.active = copy;
        readable.ReadPixels(new Rect(0, 0, light.width, light.height), 0, 0);
        RenderTexture.active = null;
        float[] all = readable.GetPixels().Select(p => 0.2126f * p.r + 0.7152f * p.g + 0.0722f * p.b).Where(b => b > 0f).OrderBy(b => b).ToArray();
        Debug.Log($"[붓] 밝기 {all[all.Length / 20]} {all[all.Length / 4]} {all[all.Length / 2]} {all[all.Length * 3 / 4]} {all[all.Length * 19 / 20]}");
        return all[all.Length / 2];
    }

    const string RawPath = "Assets/Editor/BakedLight.exr";

    static Texture2D Raw(string path)
    {
        AssetDatabase.CopyAsset(path, RawPath);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(RawPath);
        (importer.textureType, importer.sRGBTexture, importer.mipmapEnabled) = (TextureImporterType.Default, false, false);
        (importer.textureCompression, importer.maxTextureSize) = (TextureImporterCompression.Uncompressed, 4096);
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(RawPath);
    }
}
