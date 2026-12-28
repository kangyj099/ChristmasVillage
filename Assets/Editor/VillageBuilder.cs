using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>회색 상자 마을을 만든다. 데이터, 프리팹, 장면을 모두 새로 쓰므로, 유니티에서 손으로 고친 뒤에는 돌리지 않는다.</summary>
public static class VillageBuilder
{
    const string BakePath = "Assets/Settings/ShadowBake.lighting";
    const float ViewAngle = 50f; // 카메라가 위아래로 보는 각도
    const float SimpleFrom = 12f; // 집과 나무가 이보다 멀면 단순한 모델로 바뀐다. (미터) [임시]
    const string DataDir = "Assets/Data/", PrefabDir = "Assets/Prefabs/", MaterialDir = "Assets/Art/Greybox/";
    const string ScenePath = "Assets/Scenes/Village.unity";
    const string InputPath = "Assets/InputSystem_Actions.inputactions";
    const string UiArtDir = "Assets/Art/UI/"; // Tools/draw_ui.py가 그린 그림
    const string StorybookShader = "Christmas Village/Storybook", GlowShader = "Universal Render Pipeline/Unlit";
    const string CharacterDir = "Assets/Art/Characters/", CostumeDir = "Assets/Art/Costumes/";
    const string BodyPath = CharacterDir + "VillagerBody.fbx";
    const float WalkStride = 0.85f, TreeStride = 0.36f; // 동작을 제 속도로 재생할 때 나아가는 빠르기 (몸 자료에 적힌 값)
    const float TreeScale = 1.75f; // 트리 옷의 키를 주변 나무와 비슷하게 맞춘다.
    const int TreeLightCount = 90;
    static readonly string[] BulbColors = { "FF6B5E", "FFD36B", "7FD88F", "7CC4F2" }; // Tools/build_village.py의 전구 색과 같다.
    const string EffectDir = "Assets/Art/Effects/";
    const string CarolPath = "Assets/Audio/CarolHandbell.wav";
    const string TapPath = "Assets/Audio/UiTap.wav", OpenPath = "Assets/Audio/UiOpen.wav"; // Tools/make_ui_sounds.py가 만든 소리
    const float UiVolume = 0.5f;
    const string FootstepPath = "Assets/Footstep(Snow and Grass)/StepsLoop/grass/slowsteps/Slowsteps-2.wav"; // 에셋스토어에서 받은 자리 그대로 둔다.
    const string ShapeDir = "Assets/Art/Village/";
    const string SkyPath = "Assets/Art/Sky/Sky"; // Tools/draw_sky.py가 그린 그림
    const string FontPath = "Assets/Art/Fonts/BMJUA.ttf";
    const string LightText = "FFF8EC";
    const int UiArtScale = 2; // 그림 파일이 화면 기준 길이의 몇 배로 그려졌는지
    const int PaperBorder = 50, ButtonBorder = 45, RowBorder = 26; // 늘이지 않는 모서리 (화면 기준 길이)
    const int RibbonEnds = 70; // 리본은 양 끝만 그대로 두고 가운데를 옆으로만 늘인다.
    const int WindowMargin = 30; // 창과 화면 가장자리 사이에 남기는 폭
    const int SeeThroughLayer = 2; // Ignore Raycast. 사람과 수레처럼 카메라가 비켜 가지 않아도 되는 것.

    /// <summary>가디건이 거니는 길 (x, z). 루돌프가 도는 원 바깥으로 마을을 한 바퀴 돈다. 집, 나무, 가로등, 선물에서 45cm 넘게 떨어지고 높은 눈 둔덕을 비켜 간다.</summary>
    static readonly Vector2[] CardiganRoute =
    {
        new(3.4f, -7f), new(0f, -8.2f), new(-4.4f, -7.8f), new(-4.9f, -4.6f), new(-6.2f, -2.4f), new(-8f, -0.2f), new(-8.1f, 2f), new(-7.6f, 4f), new(-5.2f, 4.6f),
        new(-3.2f, 6.5f), new(0.4f, 6.9f), new(4.4f, 7f), new(7.4f, 5.2f), new(8.6f, 2.6f), new(8.2f, -0.5f), new(6.6f, -2.6f), new(4.9f, -4.5f), new(4f, -5.8f),
    };

    static Font font;

    [MenuItem("Christmas Village/회색 상자 마을 다시 만들기")]
    public static void Build()
    {
        foreach (string dir in new[] { DataDir, PrefabDir, MaterialDir, "Assets/Scenes" }) Directory.CreateDirectory(dir);
        AssetDatabase.Refresh();
        font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        ImportBody();

        ItemData match = Data<ItemData>("Match");
        Set(match, ("displayName", "성냥"), ("description", "불을 피울 수 있다."), ("pickupMessage", "성냥을 받았다"), ("icon", LoadSprite("MatchIcon")));
        DialogueData treeTalk = Data<DialogueData>("Dialogue_Tree");
        Set(treeTalk, ("speaker", "트리"), ("line", "크리스마스에는 축복을"));
        DialogueData cardiganTalk = Data<DialogueData>("Dialogue_Cardigan");
        Set(cardiganTalk, ("speaker", "가디건"), ("line", "메리 크리스마스야"));
        DialogueData rudolphTalk = Data<DialogueData>("Dialogue_Rudolph");
        Set(rudolphTalk, ("speaker", "루돌프"), ("line", "올 한해 착하게 살았니?"));
        SetChoices(rudolphTalk,
            ("응", match, new[] { "네가 있어서 올해가 따듯했던 거구나", "네 덕분에 세상이 조금 따듯해졌어", "내년에도 잘 부탁해", "그렇구나, 고마워" }),
            ("아니", null, new[] { "그럼 한 바퀴 돌고 올게. 다시 생각해 봐.", "솔직하네. 내년엔 착하게 살자!", "괜찮아, 올해 아직 남았어." }));

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SetSky();

        GameObject village = new("Village");
        Material snowGround = Paint("SnowGround", "DAD6E6", StorybookShader);
        snowGround.SetFloat("_RimStrength", 0f); // 납작한 땅은 멀리까지 모두 가장자리로 잡힌다.
        foreach (Transform floor in new[] { Shape(village.transform, "Ground", snowGround), Shape(village.transform, "PathTiles") })
        {
            Walkable(floor);
            // 해가 낮아서, 완만한 눈 둔덕이 제 위에 드리우는 그림자는 그림자 그림의 칸 모양대로 각진다. 둔덕의 그늘은 재질이 칠한다.
            floor.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        Transform curb = Shape(village.transform, "TreeCurb");
        Walkable(curb);
        curb.gameObject.layer = SeeThroughLayer;
        Shape(village.transform, "Forest");
        foreach (Vector3 side in new[] { Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
        {
            BoxCollider wall = new GameObject("Boundary").AddComponent<BoxCollider>();
            wall.transform.SetParent(village.transform);
            wall.transform.SetPositionAndRotation(side * 14f + Vector3.up * 2f, Quaternion.LookRotation(side));
            wall.size = new Vector3(28f, 6f, 1f);
            wall.gameObject.layer = SeeThroughLayer;
        }

        GameObject pine = Prefab("Pine", root => MakePine(root, "Pine")), decorated = Prefab("PineDecorated", root => MakePine(root, "PineDecorated")), lamp = Prefab("StreetLamp", MakeLamp);
        foreach ((float x, float z) in new[] { (-6.5f, 1.5f), (6.8f, 2.5f), (-3.2f, 8.5f), (4f, 9.5f) })
            Place(decorated, village, x, z, x * 40f);
        foreach ((float x, float z) in new[] { (-9.5f, -4f), (10f, -5f), (-10.5f, 6f), (11f, 8f), (0.5f, 12f), (-5f, -14.2f), (4.8f, -14.4f), (-12.4f, -9f), (12.2f, -9.4f) })
            Place(pine, village, x, z, x * 40f);
        foreach ((string kind, float x, float z, float turn) in new[] { ("HouseCream", -10.5f, 1f, 90f), ("HouseBlue", 10.8f, -0.5f, -90f), ("HouseGreen", -7f, 11f, 150f), ("HouseRed", 7.5f, 11.5f, 200f), ("HouseRed", -8.6f, -11.6f, 35f), ("HouseCream", 8.8f, -12f, -30f) })
        {
            GameObject house = Place(Prefab(kind, root => MakeHouse(root, kind)), village, x, z, turn);
            foreach (float side in new[] { -1.9f, 1.75f })
                Shape(village.transform, "SnowPile").SetPositionAndRotation(house.transform.TransformPoint(side, 0f, 1.35f), house.transform.rotation);
        }
        Place(lamp, village, -5.8f, -4.5f, 0f);
        Place(lamp, village, 5.8f, -4.5f, 0f);
        foreach ((string kind, float x, float z, float turn) in new[] { ("GiftRed", -7.4f, -6f, 15f), ("GiftGreen", -6.6f, -6.4f, 50f), ("GiftCream", -7.1f, -5.2f, 0f), ("GiftCream", 7.6f, -2.8f, 30f), ("GiftRed", 8.2f, -3.4f, -10f) })
            Place(Prefab(kind, root => MakeGift(root, kind)), village, x, z, turn);
        MakeSnowfall(village.transform);

        foreach (MeshRenderer look in village.GetComponentsInChildren<MeshRenderer>())
        {
            GameObjectUtility.SetStaticEditorFlags(look.gameObject, StaticEditorFlags.ContributeGI);
            look.receiveGI = ReceiveGI.Lightmaps;
            if (look.name is not ("Ground" or "PathTiles")) look.scaleInLightmap = 2f; // 가까이서 보는 벽과 나무는 붓 자국을 더 또렷하게 굽는다.
        }
        MakeShadeProbes(village.transform);

        GameObject tree = Place(Prefab("Npc_Tree", MakeTreeNpc), null, 0f, 0f, 0f);
        Set(tree.GetComponent<Npc>(), ("dialogue", treeTalk));
        GameObject cardigan = Place(Prefab("Npc_Cardigan", MakeCardiganNpc), null, CardiganRoute[0].x, CardiganRoute[0].y, 200f);
        Set(cardigan.GetComponent<Npc>(), ("dialogue", cardiganTalk));
        GameObject rudolph = Place(Prefab("Npc_Rudolph", MakeRudolphNpc), null, 4.5f, 0f, 180f);
        Set(rudolph.GetComponent<Npc>(), ("dialogue", rudolphTalk));
        GameObject cart = Place(Prefab("GiftCart", MakeCart), null, 4.5f, 1.6f, 180f);

        GameObject player = Place(Prefab("Player", MakePlayer), null, 0f, -11f, 0f);
        Set(cardigan.GetComponent<Stroll>(), ("player", player.transform), ("route", CardiganRoute));

        Camera camera = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
        camera.gameObject.AddComponent<AudioListener>();
        camera.clearFlags = CameraClearFlags.Skybox;
        camera.fieldOfView = ViewAngle;
        camera.farClipPlane = 80f;
        FollowCamera follow = camera.gameObject.AddComponent<FollowCamera>();
        Set(player.GetComponentInChildren<HeldMatch>(true), ("view", follow));
        Set(follow, ("target", player.transform), ("blockers", (LayerMask)~(1 << SeeThroughLayer)));

        Inventory inventory = player.GetComponent<Inventory>();
        Material solid = Paint("Village", "FFFFFF", StorybookShader), fading = Paint("VillageFading", "FFFFFF", StorybookShader);
        fading.EnableKeyword("_SIGHT_FADE");
        EndingSequence ending = new GameObject("Ending").AddComponent<EndingSequence>();
        SightClearer sight = ending.gameObject.AddComponent<SightClearer>();
        GreetingLights greeting = ending.gameObject.AddComponent<GreetingLights>();
        Set(greeting, ("glows", MakeLights(ending.transform, "Glows", "Snowflake", 0)), ("bulbs", MakeLights(ending.transform, "Bulbs", "Bulb", 1)), ("cores", MakeLights(ending.transform, "Cores", "Snowflake", 2)), ("sparkles", MakeLights(ending.transform, "Sparkles", "Sparkle", 3)),
            ("dotText", AssetDatabase.LoadAssetAtPath<TextAsset>(DataDir + "GreetingLights.txt")), ("sight", sight), ("walkers", new[] { cardigan, rudolph, cart }.Select(walker => walker.GetComponent<Collider>()).ToArray()));
        AudioSource carol = ending.gameObject.AddComponent<AudioSource>();
        (carol.clip, carol.playOnAwake, carol.loop, carol.spatialBlend) = (LoadSound(CarolPath), false, false, 0f);
        Set(sight, ("solid", solid), ("fading", fading), ("blockerLayers", (LayerMask)(1 << SeeThroughLayer)));
        Set(ending, ("inventory", inventory), ("match", match), ("followCamera", follow), ("player", player.transform), ("tree", tree.GetComponent<Npc>()), ("sight", sight), ("heldMatch", player.GetComponentInChildren<HeldMatch>(true)),
            ("greeting", greeting), ("carol", carol));

        RudolphPatrol patrol = rudolph.GetComponent<RudolphPatrol>();
        Set(patrol, ("center", tree.transform), ("cart", cart.transform), ("player", player.transform));

        (DialogueWindow dialogue, InventoryWindow bag, Button talk, GameObject controls, QuitWindow quit, BackKey back, OpeningCover opening) = MakeUi(inventory, follow);
        Set(player.GetComponent<PlayerController>(), ("view", follow), ("inventory", inventory), ("dialogue", dialogue),
            ("inventoryWindow", bag), ("quitWindow", quit), ("ending", ending), ("talkButton", talk), ("controls", controls));
        Set(back, ("ending", ending));
        Set(player.GetComponent<Footsteps>(), ("opening", opening));

        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
        BakeShadows();
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = PlayerSettings.allowedAutorotateToPortraitUpsideDown = true;
        PlayerSettings.allowedAutorotateToLandscapeLeft = PlayerSettings.allowedAutorotateToLandscapeRight = true;
        AssetDatabase.SaveAssets();
        Debug.Log("[마을] 완성");
    }

    // ---- 프리팹 ----

    /// <summary>해 지기 직전의 하늘, 낮은 햇빛, 보랏빛 그늘, 옅은 안개.</summary>
    static void SetSky()
    {
        TextureImporter picture = (TextureImporter)AssetImporter.GetAtPath(SkyPath + ".png");
        if (picture.maxTextureSize != 1024 || picture.mipmapEnabled)
        {
            (picture.maxTextureSize, picture.mipmapEnabled) = (1024, false);
            (picture.wrapModeU, picture.wrapModeV) = (TextureWrapMode.Repeat, TextureWrapMode.Clamp);
            picture.SaveAndReimport();
        }
        Material sky = AssetDatabase.LoadAssetAtPath<Material>(SkyPath + ".mat");
        if (sky == null) AssetDatabase.CreateAsset(sky = new Material(Shader.Find("Skybox/Panoramic")), SkyPath + ".mat");
        sky.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(SkyPath + ".png"));
        RenderSettings.skybox = sky;

        // 그늘에서도 위는 밝고 아래는 어둡게 번지게 한다.
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        (RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor) = (Hex("C2BADB"), Hex("9E91AD"), Hex("666185"));
        (RenderSettings.fog, RenderSettings.fogMode, RenderSettings.fogColor) = (true, FogMode.Linear, Hex("9A8FC4"));
        (RenderSettings.fogStartDistance, RenderSettings.fogEndDistance) = (18f, 70f);

        Light sun = new GameObject("Sun").AddComponent<Light>();
        (sun.type, sun.shadows, sun.color, sun.intensity) = (LightType.Directional, LightShadows.Soft, Hex("FFCFC2"), 0.9f);
        sun.shadowStrength = 0.82f;
        // 움직이지 않는 것의 그림자는 구워 두고, 걷는 사람의 그림자만 그때그때 그린다. 구운 그림자는 멀리 드리울수록 번진다.
        (sun.lightmapBakeType, sun.shadowAngle) = (LightmapBakeType.Mixed, 3f);
        sun.transform.rotation = Quaternion.Euler(24f, 238f, 0f); // 분홍 구름이 있는 앞쪽의 오른편에서 낮게 비춘다.
    }

    /// <summary>가까우면 자세한 모델, 멀면 이름이 _Far로 끝나는 단순한 모델을 보인다.</summary>
    static Renderer[] NearAndFar(GameObject root, string shape)
    {
        Transform model = Model(root);
        Renderer[] looks = { Shape(model, shape).GetComponent<Renderer>(), Shape(model, shape + "_Far").GetComponent<Renderer>() };
        LODGroup group = root.AddComponent<LODGroup>();
        (group.fadeMode, group.animateCrossFading) = (LODFadeMode.CrossFade, true); // 바뀌는 순간이 튀지 않게 두 모델을 잠시 겹쳐 섞는다.
        group.SetLODs(new[] { new LOD(1f, new[] { looks[0] }), new LOD(0f, new[] { looks[1] }) });
        group.RecalculateBounds();
        // 유니티는 거리 대신 화면 높이에서 차지하는 비율로 바꿀 때를 정한다.
        float share = group.size / (2f * SimpleFrom * Mathf.Tan(ViewAngle / 2f * Mathf.Deg2Rad));
        group.SetLODs(new[] { new LOD(share, new[] { looks[0] }), new LOD(0f, new[] { looks[1] }) });
        return looks;
    }

    /// <summary>걷는 사람이 제자리가 그늘인지 알 수 있게, 다닐 수 있는 곳에 라이트 프로브를 바둑판으로 놓는다.</summary>
    static void MakeShadeProbes(Transform village)
    {
        const float Reach = 14f, Gap = 1f;
        LightProbeGroup probes = new GameObject("ShadeProbes").AddComponent<LightProbeGroup>();
        probes.transform.SetParent(village);
        List<Vector3> places = new();
        for (float x = -Reach; x <= Reach; x += Gap)
            for (float z = -Reach; z <= Reach; z += Gap)
                foreach (float height in new[] { 0.5f, 1.6f, 3.6f })
                    if (!Physics.CheckSphere(new Vector3(x, height, z), 0.05f, ~0, QueryTriggerInteraction.Collide)) places.Add(new Vector3(x, height, z));
        probes.probePositions = places.ToArray();
    }

    static void BakeShadows()
    {
        LightingSettings settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(BakePath);
        if (settings == null) AssetDatabase.CreateAsset(settings = new LightingSettings(), BakePath);
        (settings.bakedGI, settings.realtimeGI, settings.mixedBakeMode) = (true, false, MixedLightingMode.Shadowmask);
        (settings.lightmapper, settings.directionalityMode, settings.ao) = (LightingSettings.Lightmapper.ProgressiveCPU, LightmapsMode.NonDirectional, true);
        (settings.aoMaxDistance, settings.aoExponentIndirect) = (1.8f, 2.2f); // 틈새 명암이 번지는 거리(m)와 진하기
        (settings.lightmapResolution, settings.lightmapMaxSize) = (12f, 1024); // 1m에 놓는 칸 수와 그림 한 장의 크기
        (settings.directSampleCount, settings.indirectSampleCount, settings.environmentSampleCount, settings.maxBounces) = (32, 32, 64, 1);
        EditorUtility.SetDirty(settings);
        Lightmapping.lightingSettings = settings;
        if (!Lightmapping.Bake()) throw new System.Exception("그림자를 굽지 못했다");
        PaintBaker.Fill();
        // 셰이더는 구운 그림자만 읽는다. 함께 만들어지는 빛 색깔 그림은 쓰지 않으므로 가장 작게 줄인다.
        foreach (LightmapData map in LightmapSettings.lightmaps)
        {
            TextureImporter color = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(map.lightmapColor));
            color.maxTextureSize = 32;
            color.SaveAndReimport();
        }
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
    }

    static void MakePine(GameObject root, string shape)
    {
        BlocksSight(root, NearAndFar(root, shape));
        Capsule(root, 0.9f, 3.8f);
    }

    static void MakeTreeNpc(GameObject root)
    {
        HangLights(Wear(Body(root, "BodyTree", "WalkTree", TreeStride, TreeScale), "TreeCostume"));
        PaintBaker.PaintPerson(root, "Tree");
        Capsule(root, 0.85f, 3.5f);
        root.AddComponent<Npc>();
    }

    static void MakeCardiganNpc(GameObject root)
    {
        root.layer = SeeThroughLayer;
        Transform person = Body(root, "BodyCardigan", "Walk", WalkStride);
        Wear(person, "SnowmanCardigan");
        PaintBaker.PaintPerson(root, "Cardigan");
        person.parent.gameObject.AddComponent<StandOnGround>();
        Capsule(root, 0.3f, 1.65f);
        Kinematic(root);
        root.AddComponent<Npc>();
        root.AddComponent<Stroll>();
    }

    static void MakeRudolphNpc(GameObject root)
    {
        root.layer = SeeThroughLayer;
        Transform body = Body(root, "BodyRudolph", "Walk", WalkStride);
        GameObject antlers = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CostumeDir + "RudolphSet.fbx"), Bone(body, "J_Bip_C_Head"));
        foreach (Renderer part in antlers.GetComponentsInChildren<Renderer>())
            part.sharedMaterial = CostumePaint("RudolphSet");
        PaintBaker.PaintPerson(root, "Rudolph");
        Capsule(root, 0.3f, 1.65f);
        Kinematic(root);
        root.AddComponent<Npc>();
        root.AddComponent<RudolphPatrol>();
    }

    static void MakePlayer(GameObject root)
    {
        root.layer = SeeThroughLayer;
        Transform person = Body(root, "BodyPlayer", "Walk", WalkStride);
        PaintBaker.PaintPerson(root, "Player");
        person.parent.gameObject.AddComponent<StandOnGround>();
        CharacterController body = root.AddComponent<CharacterController>();
        (body.radius, body.height, body.center) = (0.3f, 1.65f, new Vector3(0, 0.85f, 0));
        root.AddComponent<Inventory>();
        PlayerController controller = root.AddComponent<PlayerController>();
        AudioSource steps = root.AddComponent<AudioSource>();
        (steps.clip, steps.playOnAwake, steps.loop, steps.spatialBlend) = (LoadSound(FootstepPath), false, true, 0f);
        root.AddComponent<Footsteps>();
        InputActionReference[] actions = AssetDatabase.LoadAllAssetsAtPath(InputPath).OfType<InputActionReference>().ToArray();
        Set(controller, ("moveAction", Action(actions, "Player/Move")), ("talkAction", Action(actions, "Player/Talk")));

        Transform flame = new GameObject("MatchFlame").transform;
        flame.SetParent(root.transform);
        flame.localPosition = new Vector3(0.42f, 1.4f, 0.3f);
        HeldMatch held = flame.gameObject.AddComponent<HeldMatch>();
        Set(held, ("upperArm", Bone(person, "J_Bip_R_UpperArm")), ("lowerArm", Bone(person, "J_Bip_R_LowerArm")), ("hand", Bone(person, "J_Bip_R_Hand")));
        Part(flame, PrimitiveType.Cube, "Stick", new Vector3(0, -0.125f, 0), new Vector3(0.008f, 0.18f, 0.008f), "Bark", "7A5238");
        Transform fire = Part(flame, PrimitiveType.Quad, "Fire", Vector3.zero, new Vector3(0.09f, 0.11f, 1f), "Flame", "FFFFFF");
        fire.GetComponent<Renderer>().sharedMaterial = ParticlePaint("Flame");
        Set(held, ("fire", fire));
        Light glow = flame.gameObject.AddComponent<Light>();
        (glow.color, glow.range, glow.intensity) = (Hex("FFB060"), 7f, 2.5f);
        flame.gameObject.SetActive(false);
    }

    /// <summary>몸 파일의 동작이 되풀이되게 하고, 동작마다 서기와 걷기를 오가는 컨트롤러를 만든다. 몸 파일을 바꿔 끼운 뒤에도 그대로 돌리면 된다.</summary>
    static void ImportBody()
    {
        ModelImporter importer = (ModelImporter)AssetImporter.GetAtPath(BodyPath);
        (importer.materialImportMode, importer.animationType, importer.avatarSetup) = (ModelImporterMaterialImportMode.None, ModelImporterAnimationType.Generic, ModelImporterAvatarSetup.CreateFromThisModel);
        ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
        foreach (ModelImporterClipAnimation clip in clips) (clip.name, clip.loopTime) = (clip.name.Split('|').Last(), true);
        importer.clipAnimations = clips;
        importer.SaveAndReimport();

        Dictionary<string, AnimationClip> motions = AssetDatabase.LoadAllAssetsAtPath(BodyPath).OfType<AnimationClip>().ToDictionary(clip => clip.name);
        foreach (string walk in new[] { "Walk", "WalkTree" })
        {
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(CharacterDir + walk + ".controller");
            controller.AddParameter("Walking", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Pace", AnimatorControllerParameterType.Float);
            AnimatorState idle = controller.AddMotion(motions["Idle"]), walking = controller.AddMotion(motions[walk]);
            (walking.speedParameter, walking.speedParameterActive) = ("Pace", true);
            foreach ((AnimatorState from, AnimatorState to, AnimatorConditionMode when) in new[] { (idle, walking, AnimatorConditionMode.If), (walking, idle, AnimatorConditionMode.IfNot) })
            {
                AnimatorStateTransition change = from.AddTransition(to);
                change.AddCondition(when, 0f, "Walking");
                (change.hasExitTime, change.hasFixedDuration, change.duration) = (false, true, 0.15f);
            }
        }
    }

    /// <summary>몸 네 개 가운데 하나만 켜고 동작을 붙인다. stride는 걷기를 제 속도로 재생할 때 나아가는 빠르기다.</summary>
    static Transform Body(GameObject root, string shape, string walk, float stride, float scale = 1f)
    {
        GameObject body = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(BodyPath), Model(root));
        body.transform.localScale = Vector3.one * scale;
        Material paint = Paint("Body", "FFFFFF", StorybookShader);
        paint.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CharacterDir + "VillagerBody.png"));
        foreach (SkinnedMeshRenderer skin in body.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            skin.sharedMaterial = paint;
            skin.gameObject.SetActive(skin.name == shape);
        }
        body.GetComponent<Animator>().runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<AnimatorController>(CharacterDir + walk + ".controller");
        Set(body.AddComponent<WalkAnimation>(), ("strideSpeed", stride * scale), ("footRadius", 0.15f * scale));
        return body.transform;
    }

    static Transform Bone(Transform body, string name) => body.GetComponentsInChildren<Transform>().First(bone => bone.name == name);

    /// <summary>의상이 제 뼈대 대신 몸의 같은 이름 뼈를 따라 움직이게 입힌다.</summary>
    static SkinnedMeshRenderer Wear(Transform body, string costume)
    {
        SkinnedMeshRenderer source = AssetDatabase.LoadAssetAtPath<GameObject>(CostumeDir + costume + ".fbx").GetComponentInChildren<SkinnedMeshRenderer>();
        SkinnedMeshRenderer skin = body.GetComponentInChildren<SkinnedMeshRenderer>();
        Dictionary<string, Matrix4x4> rest = skin.bones.Select((bone, i) => (bone.name, skin.sharedMesh.bindposes[i])).ToDictionary(pair => pair.name, pair => pair.Item2);
        for (int i = 0; i < source.bones.Length; i++)
        {
            Matrix4x4 worn = source.sharedMesh.bindposes[i], bare = rest[source.bones[i].name];
            float gap = Enumerable.Range(0, 16).Max(k => Mathf.Abs(worn[k] - bare[k]));
            if (gap > 0.005f) Debug.LogError($"[마을] {costume}과 몸의 뼈 {source.bones[i].name}이 어긋난다: {gap}");
        }

        SkinnedMeshRenderer clothes = new GameObject(costume).AddComponent<SkinnedMeshRenderer>();
        clothes.transform.SetParent(body, false);
        (clothes.sharedMesh, clothes.sharedMaterial) = (source.sharedMesh, CostumePaint(costume));
        clothes.bones = source.bones.Select(bone => Bone(body, bone.name)).ToArray();
        clothes.rootBone = Bone(body, source.rootBone.name);
        clothes.localBounds = source.localBounds;
        return clothes;
    }

    /// <summary>트리 옷 겉면에 전구를 고르게 단다. 전구마다 바로 아래 옷감과 같은 뼈를 따라가서, 몸이 움직여도 옷에서 떨어지지 않는다.</summary>
    static void HangLights(SkinnedMeshRenderer clothes)
    {
        const float GoldenAngle = 137.508f; // 이 각도씩 돌리면 한쪽에 몰리지 않는다. (도)
        const float LiftOff = 0.03f; // 옷감에서 띄우는 거리 (미터)
        Mesh cloth = clothes.sharedMesh;
        Matrix4x4 worn = clothes.bones[0].localToWorldMatrix * cloth.bindposes[0];
        GameObject probe = new("Probe");
        probe.transform.SetPositionAndRotation(worn.GetPosition(), worn.rotation);
        probe.transform.localScale = worn.lossyScale;
        MeshCollider surface = probe.AddComponent<MeshCollider>();
        surface.sharedMesh = cloth;
        Physics.SyncTransforms();
        // 옷자락 밑의 다리와 맨 위의 별에는 달지 않는다.
        float bottom = Mathf.Lerp(surface.bounds.min.y, surface.bounds.max.y, 0.24f), top = Mathf.Lerp(surface.bounds.min.y, surface.bounds.max.y, 0.9f);

        int[] corners = cloth.triangles;
        BoneWeight[] weights = cloth.boneWeights;
        List<Vector3> places = new();
        List<Vector2> edges = new(), rhythms = new();
        List<Color> colors = new();
        List<BoneWeight> pulls = new();
        List<int> triangles = new();
        System.Random random = new(7);
        for (int i = 0; i < TreeLightCount; i++)
        {
            // 아래로 갈수록 둘레가 길어지는 만큼 더 많이 단다.
            float height = Mathf.Lerp(top, bottom, Mathf.Sqrt((i + 1f) / TreeLightCount));
            Vector3 outward = Quaternion.Euler(0f, i * GoldenAngle, 0f) * Vector3.forward;
            if (!surface.Raycast(new Ray(Vector3.up * height + outward * 3f, -outward), out RaycastHit hit, 3f)) continue;

            Dictionary<int, float> pull = new();
            for (int k = 0; k < 3; k++)
            {
                BoneWeight w = weights[corners[hit.triangleIndex * 3 + k]];
                foreach ((int bone, float weight) in new[] { (w.boneIndex0, w.weight0), (w.boneIndex1, w.weight1), (w.boneIndex2, w.weight2), (w.boneIndex3, w.weight3) })
                    pull[bone] = pull.GetValueOrDefault(bone) + weight * hit.barycentricCoordinate[k];
            }
            KeyValuePair<int, float>[] strongest = pull.OrderByDescending(pair => pair.Value).Concat(new KeyValuePair<int, float>[4]).Take(4).ToArray();
            float all = strongest.Sum(pair => pair.Value);
            BoneWeight blended = new()
            {
                boneIndex0 = strongest[0].Key, weight0 = strongest[0].Value / all, boneIndex1 = strongest[1].Key, weight1 = strongest[1].Value / all,
                boneIndex2 = strongest[2].Key, weight2 = strongest[2].Value / all, boneIndex3 = strongest[3].Key, weight3 = strongest[3].Value / all,
            };

            int first = places.Count;
            Vector3 place = worn.inverse.MultiplyPoint3x4(hit.point + hit.normal * LiftOff);
            Vector2 rhythm = new((float)random.NextDouble() * Mathf.PI * 2f, Mathf.Lerp(1.4f, 2.6f, (float)random.NextDouble()));
            foreach (Vector2 edge in new[] { new Vector2(-1, -1), new Vector2(-1, 1), new Vector2(1, 1), new Vector2(1, -1) })
            {
                places.Add(place);
                edges.Add(edge);
                rhythms.Add(rhythm);
                colors.Add(Hex(BulbColors[i % BulbColors.Length]).linear);
                pulls.Add(blended);
            }
            triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }
        Object.DestroyImmediate(probe);

        string path = CostumeDir + "TreeLights.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null) AssetDatabase.CreateAsset(mesh = new Mesh(), path);
        mesh.Clear();
        mesh.SetVertices(places);
        mesh.SetUVs(0, edges);
        mesh.SetUVs(1, rhythms);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);
        (mesh.boneWeights, mesh.bindposes, mesh.bounds) = (pulls.ToArray(), cloth.bindposes, cloth.bounds);
        EditorUtility.SetDirty(mesh);
        Debug.Log($"[마을] 트리 전구 {places.Count / 4}개");

        SkinnedMeshRenderer lights = new GameObject("TreeLights").AddComponent<SkinnedMeshRenderer>();
        lights.transform.SetParent(clothes.transform.parent, false);
        (lights.sharedMesh, lights.sharedMaterial) = (mesh, Paint("TreeLights", "FFFFFF", "Christmas Village/Twinkle"));
        (lights.bones, lights.rootBone, lights.localBounds) = (clothes.bones, clothes.rootBone, clothes.localBounds);
        (lights.shadowCastingMode, lights.receiveShadows) = (UnityEngine.Rendering.ShadowCastingMode.Off, false);
    }

    static Material CostumePaint(string costume) => AssetDatabase.LoadAssetAtPath<Material>(CostumeDir + costume + ".mat");

    static void MakeCart(GameObject root)
    {
        root.layer = SeeThroughLayer;
        Shape(Model(root), "GiftCart");
        BoxCollider box = root.AddComponent<BoxCollider>();
        (box.center, box.size) = (new Vector3(0, 0.6f, 0), new Vector3(1f, 1.2f, 1.1f));
        Kinematic(root);
    }

    static void MakeHouse(GameObject root, string shape)
    {
        MeshCollider body = root.AddComponent<MeshCollider>();
        Renderer[] looks = NearAndFar(root, shape);
        body.sharedMesh = looks[0].GetComponent<MeshFilter>().sharedMesh;
        body.convex = true;
        BlocksSight(root, looks);
    }

    /// <summary>성냥 장면에서 트리를 가리면 숨길 수 있게 한다. 모양을 감싼 충돌체는 시선을 살필 때만 쓰고 사람은 지나간다.</summary>
    static void BlocksSight(GameObject root, Renderer[] looks)
    {
        GameObject hull = new("Sight") { layer = SeeThroughLayer };
        hull.transform.SetParent(looks[0].transform, false);
        MeshCollider body = hull.AddComponent<MeshCollider>();
        body.sharedMesh = looks[0].GetComponent<MeshFilter>().sharedMesh;
        (body.convex, body.isTrigger) = (true, true);
        Set(hull.AddComponent<SightBlocker>(), ("looks", looks));
    }

    static void MakeLamp(GameObject root)
    {
        Shape(Model(root), "StreetLamp");
        Light glow = new GameObject("Glow").AddComponent<Light>();
        glow.transform.SetParent(root.transform);
        glow.transform.localPosition = new Vector3(0, 2.6f, 0);
        (glow.color, glow.range, glow.intensity) = (Hex("FFC070"), 9f, 12f);
        Capsule(root, 0.15f, 3f);
    }

    static void MakeGift(GameObject root, string shape)
    {
        Shape(Model(root), shape);
        BoxCollider box = root.AddComponent<BoxCollider>();
        (box.center, box.size) = (new Vector3(0, 0.25f, 0), Vector3.one * 0.55f);
    }

    /// <summary>광장 위에서 천천히 내리는 눈.</summary>
    static void MakeSnowfall(Transform parent)
    {
        ParticleSystem snow = new GameObject("Snowfall").AddComponent<ParticleSystem>();
        snow.transform.SetParent(parent);
        snow.transform.SetPositionAndRotation(Vector3.up * 9f, Quaternion.Euler(90f, 0f, 0f));
        ParticleSystem.MainModule main = snow.main;
        (main.loop, main.prewarm, main.maxParticles) = (true, true, 700);
        (main.startLifetime, main.startSpeed) = (10f, new ParticleSystem.MinMaxCurve(0.7f, 1.2f));
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
        ParticleSystem.EmissionModule emission = snow.emission;
        emission.rateOverTime = 65f;
        ParticleSystem.ShapeModule area = snow.shape;
        (area.shapeType, area.scale) = (ParticleSystemShapeType.Box, new Vector3(32f, 32f, 0.1f));
        ParticleSystem.NoiseModule sway = snow.noise;
        (sway.enabled, sway.strength, sway.frequency) = (true, 0.25f, 0.3f);
        snow.GetComponent<ParticleSystemRenderer>().sharedMaterial = ParticlePaint("Snowflake");
    }

    static ParticleSystem MakeLights(Transform parent, string name, string picture, int order)
    {
        ParticleSystem sparks = new GameObject(name).AddComponent<ParticleSystem>();
        sparks.transform.SetParent(parent);
        ParticleSystem.MainModule main = sparks.main;
        (main.playOnAwake, main.loop, main.simulationSpace) = (false, false, ParticleSystemSimulationSpace.World);
        ParticleSystem.EmissionModule emission = sparks.emission;
        emission.enabled = false; // 자리는 GreetingLights가 직접 정한다.

        ParticleSystemRenderer look = sparks.GetComponent<ParticleSystemRenderer>();
        (look.sharedMaterial, look.sortingOrder) = (ParticlePaint(picture), order);
        return sparks;
    }

    /// <summary>Tools/draw_dots.py가 그린 그림을 찍는 투명한 입자 재질.</summary>
    static Material ParticlePaint(string name)
    {
        string path = EffectDir + name + ".png";
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (!importer.alphaIsTransparency)
        {
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }
        Material material = Paint(name, "FFFFFF", "Universal Render Pipeline/Particles/Unlit");
        material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.SetOverrideTag("RenderType", "Transparent");
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        return material;
    }

    // ---- 화면 UI ----

    static (DialogueWindow, InventoryWindow, Button, GameObject, QuitWindow, BackKey, OpeningCover) MakeUi(Inventory inventory, FollowCamera follow)
    {
        InputActionAsset input = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputPath);
        InputActionReference[] actions = AssetDatabase.LoadAllAssetsAtPath(InputPath).OfType<InputActionReference>().ToArray();
        GameObject events = new("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        InputSystemUIInputModule module = events.GetComponent<InputSystemUIInputModule>();
        module.actionsAsset = input;
        (module.point, module.leftClick, module.scrollWheel) = (Action(actions, "UI/Point"), Action(actions, "UI/Click"), Action(actions, "UI/ScrollWheel"));
        (module.move, module.submit, module.cancel) = (Action(actions, "UI/Navigate"), Action(actions, "UI/Submit"), Action(actions, "UI/Cancel"));
        (module.rightClick, module.middleClick, module.trackedDevicePosition, module.trackedDeviceOrientation) = (null, null, null, null);

        GameObject canvasObject = new("UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        (scaler.uiScaleMode, scaler.referenceResolution, scaler.matchWidthOrHeight) = (CanvasScaler.ScaleMode.ScaleWithScreenSize, new Vector2(1920, 1080), 0.5f);
        Transform canvas = canvasObject.transform;

        Set(Area(canvas, "LookArea").gameObject.AddComponent<LookArea>(), ("followCamera", follow));

        Image controlsArea = Area(canvas, "Controls");
        controlsArea.raycastTarget = false;
        controlsArea.gameObject.AddComponent<SafeArea>();
        Transform controls = controlsArea.transform;
        Image stickBase = Picture(controls, "StickBase", "StickBase", Vector2.zero, new Vector2(270, 250), new Vector2(300, 300));
        Image stick = Picture(stickBase.transform, "Stick", "StickCandy", Vector2.one / 2, Vector2.zero, new Vector2(150, 150));
        stick.raycastTarget = true;
        OnScreenStick onScreen = stick.gameObject.AddComponent<OnScreenStick>();
        onScreen.controlPath = "<Gamepad>/leftStick";
        onScreen.movementRange = 90f;

        Button talk = MakeButton(Safe(canvas, "TalkArea"), "TalkButton", "ButtonRed", "말 걸기", new Vector2(1, 0), new Vector2(-250, 200), new Vector2(350, 145));
        Picture(talk.transform, "Icon", "TalkIcon", new Vector2(0, 0.5f), new Vector2(85, 4), new Vector2(60, 60));
        talk.GetComponentInChildren<Text>().rectTransform.anchoredPosition += Vector2.right * 38f;

        Image bagImage = Picture(controls, "BagButton", "BagButton", Vector2.one, new Vector2(-130, -120), new Vector2(190, 190));
        bagImage.raycastTarget = true;
        Button bagButton = bagImage.gameObject.AddComponent<Button>();
        Label(bagButton.transform, "Label", "가방", 32, Vector2.one / 2, new Vector2(0, -44), new Vector2(120, 40), TextAnchor.MiddleCenter);

        // 아이템 알림. 가방 버튼과 같은 묶음에 두어 버튼이 숨으면 함께 숨는다.
        Image notice = Picture(controls, "ItemNotice", "Paper", Vector2.one, new Vector2(-590, -115), new Vector2(480, 125), PaperBorder);
        Image noticeIcon = Picture(notice.transform, "Icon", "MatchIcon", new Vector2(0, 0.5f), new Vector2(82, 3), new Vector2(84, 84));
        Text noticeText = Label(notice.transform, "Message", "", 44, Vector2.one / 2, new Vector2(40, 3), new Vector2(330, 90), TextAnchor.MiddleCenter);
        Image arrow = Picture(notice.transform, "Arrow", "Arrow", new Vector2(1, 0.5f), new Vector2(50, 0), new Vector2(80, 80));
        Set(canvasObject.AddComponent<ItemNotice>(), ("inventory", inventory), ("notice", notice.gameObject), ("icon", noticeIcon), ("message", noticeText), ("arrow", arrow.rectTransform), ("bagButton", bagButton.GetComponent<RectTransform>()));

        // 가방
        Image bagPanel = Picture(Holder(canvas, "BagHolder", TextAnchor.MiddleCenter), "BagPanel", "Paper", Vector2.zero, Vector2.zero, Vector2.zero, PaperBorder);
        AtMost(bagPanel, 1120, 440);
        bagPanel.raycastTarget = true;
        Snow(bagPanel.transform, left: true);
        Ribbon(bagPanel.transform, "Title", "가방", new Vector2(0.5f, 1), 0f);
        Button closeBag = MakeButton(bagPanel.transform, "CloseButton", "ButtonGreen", "닫기", Vector2.one, new Vector2(-135, -90), new Vector2(190, 110));
        Text empty = Label(bagPanel.transform, "Empty", "비어 있어요", 42, Vector2.one / 2, new Vector2(0, -40), new Vector2(600, 80), TextAnchor.MiddleCenter);
        RectTransform rows = new GameObject("Rows", typeof(RectTransform), typeof(VerticalLayoutGroup)).GetComponent<RectTransform>();
        rows.SetParent(bagPanel.transform, false);
        (rows.anchorMin, rows.anchorMax, rows.offsetMin, rows.offsetMax) = (Vector2.zero, Vector2.one, new Vector2(50, 50), new Vector2(-50, -160));
        VerticalLayoutGroup layout = rows.GetComponent<VerticalLayoutGroup>();
        (layout.childControlWidth, layout.childControlHeight, layout.childForceExpandHeight, layout.spacing) = (true, false, false, 20);
        Image row = Picture(rows, "RowTemplate", "Row", Vector2.zero, Vector2.zero, new Vector2(0, 160), RowBorder);
        Image rowIcon = Picture(row.transform, "Icon", "MatchIcon", new Vector2(0, 0.5f), new Vector2(90, 0), new Vector2(120, 120));
        Text rowName = Label(row.transform, "Name", "", 46, Vector2.zero, Vector2.zero, Vector2.zero, TextAnchor.MiddleLeft);
        Stretch(rowName, 170, 76, 300, 24);
        Text rowDescription = Label(row.transform, "Description", "", 34, Vector2.zero, Vector2.zero, Vector2.zero, TextAnchor.MiddleLeft);
        Stretch(rowDescription, 170, 25, 300, 85);
        Button use = MakeButton(row.transform, "UseButton", "ButtonRed", "사용하기", new Vector2(1, 0.5f), new Vector2(-155, 0), new Vector2(260, 125));
        ItemRow itemRow = row.gameObject.AddComponent<ItemRow>();
        Set(itemRow, ("icon", rowIcon), ("nameText", rowName), ("descriptionText", rowDescription), ("useButton", use));
        InventoryWindow bag = canvasObject.AddComponent<InventoryWindow>();
        Set(bag, ("inventory", inventory), ("panel", bagPanel.gameObject), ("openButton", bagButton), ("closeButton", closeBag), ("emptyMessage", empty.gameObject), ("rowTemplate", itemRow));

        // 대화창
        GameObject talkPanel = Area(canvas, "DialoguePanel").gameObject;
        Button closeTalk = Area(talkPanel.transform, "CloseArea").gameObject.AddComponent<Button>();
        Transform talkArea = Safe(talkPanel.transform, "TalkSafeArea");
        Image bubble = Picture(Holder(talkArea, "BubbleHolder", TextAnchor.LowerCenter, 15), "Bubble", "Paper", Vector2.zero, Vector2.zero, Vector2.zero, PaperBorder);
        AtMost(bubble, 1320, 230);
        Snow(bubble.transform, left: false);
        Text speaker = Ribbon(bubble.transform, "Speaker", "", new Vector2(0, 1), 195f);
        Text line = Label(bubble.transform, "Line", "", 52, Vector2.zero, Vector2.zero, Vector2.zero, TextAnchor.MiddleLeft);
        Stretch(line, 65, 28, 65, 52);
        // 선택 버튼 묶음은 대사 칸보다 넓게 잡아 오른쪽 끝에 붙인다. 좁은 화면에서는 대사 칸과 같은 폭이 된다.
        Image choiceRow = Area(Holder(talkArea, "ChoiceHolder", TextAnchor.LowerCenter, 278), "ChoiceRow");
        choiceRow.raycastTarget = false;
        AtMost(choiceRow, 1640, 135);
        Button[] choices = new[] { "ButtonRed", "ButtonGreen" }.Select((art, i) =>
            MakeButton(choiceRow.transform, "Choice" + (i + 1), art, "", new Vector2(1, 0.5f), new Vector2(-510 + i * 345, 0), new Vector2(330, 135))).ToArray();
        DialogueWindow dialogue = canvasObject.AddComponent<DialogueWindow>();
        Set(dialogue, ("panel", talkPanel), ("speakerText", speaker), ("lineText", line), ("closeButton", closeTalk), ("choiceButtons", choices));

        // 게임을 끝낼지 묻는 창. 투명한 칸이 화면을 덮어 창 밖을 눌러도 아무 일이 없다.
        GameObject quitPanel = Area(canvas, "QuitPanel").gameObject;
        Image quitPaper = Picture(Holder(quitPanel.transform, "QuitHolder", TextAnchor.MiddleCenter), "QuitPaper", "Paper", Vector2.zero, Vector2.zero, Vector2.zero, PaperBorder);
        AtMost(quitPaper, 860, 420);
        Snow(quitPaper.transform, left: true);
        Label(quitPaper.transform, "Question", "게임을 끝낼까요?", 56, Vector2.one / 2, new Vector2(0, 80), new Vector2(760, 100), TextAnchor.MiddleCenter);
        Button yes = MakeButton(quitPaper.transform, "QuitYes", "ButtonRed", "응", Vector2.one / 2, new Vector2(-175, -75), new Vector2(320, 135));
        Button no = MakeButton(quitPaper.transform, "QuitNo", "ButtonGreen", "아니", Vector2.one / 2, new Vector2(175, -75), new Vector2(320, 135));
        QuitWindow quit = canvasObject.AddComponent<QuitWindow>();
        Set(quit, ("panel", quitPanel), ("yesButton", yes), ("noButton", no));

        // 게임을 켤 때 화면을 덮는 단색. 다른 UI보다 위에 그려야 해서 맨 뒤에 만든다.
        Image cover = Area(canvas, "OpeningCover");
        cover.color = Color.white;
        OpeningCover opening = cover.gameObject.AddComponent<OpeningCover>();
        Set(opening, ("cover", cover));

        BackKey back = canvasObject.AddComponent<BackKey>();
        Set(back, ("backAction", Action(actions, "UI/Cancel")), ("dialogue", dialogue), ("inventoryWindow", bag), ("quitWindow", quit), ("opening", opening));
        UiSound sound = canvasObject.AddComponent<UiSound>();
        AudioSource speakerOut = canvasObject.GetComponent<AudioSource>();
        (speakerOut.playOnAwake, speakerOut.spatialBlend, speakerOut.volume) = (false, 0f, UiVolume);
        Set(sound, ("tap", LoadSound(TapPath)), ("open", LoadSound(OpenPath)), ("windows", new[] { bagPanel.gameObject, talkPanel, quitPanel, notice.gameObject }));
        foreach (Button button in canvasObject.GetComponentsInChildren<Button>(true)) Set(button.gameObject.AddComponent<ButtonSound>(), ("sound", sound));
        return (dialogue, bag, talk, controls.gameObject, quit, back, opening);
    }

    /// <summary>화면 전체를 덮는 투명한 칸.</summary>
    static Image Area(Transform parent, string name)
    {
        Image image = new GameObject(name, typeof(Image)).GetComponent<Image>();
        image.rectTransform.SetParent(parent, false);
        (image.rectTransform.anchorMin, image.rectTransform.anchorMax, image.rectTransform.sizeDelta) = (Vector2.zero, Vector2.one, Vector2.zero);
        image.color = Color.clear;
        return image;
    }

    /// <summary>카메라 구멍과 홈 막대를 피한 칸. 화면 가장자리에 붙는 버튼과 창을 여기에 넣는다.</summary>
    static Transform Safe(Transform parent, string name)
    {
        Image area = Area(parent, name);
        area.raycastTarget = false;
        area.gameObject.AddComponent<SafeArea>();
        return area.transform;
    }

    /// <summary>창을 담아 자리를 잡아 주는 칸. 창은 AtMost로 정한 크기로 놓이고, 화면이 그보다 좁으면 여백만 남기고 줄어든다.</summary>
    static Transform Holder(Transform parent, string name, TextAnchor place, int bottom = WindowMargin)
    {
        RectTransform rect = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        (rect.anchorMin, rect.anchorMax, rect.sizeDelta) = (Vector2.zero, Vector2.one, Vector2.zero);
        HorizontalLayoutGroup layout = rect.GetComponent<HorizontalLayoutGroup>();
        (layout.childAlignment, layout.padding) = (place, new RectOffset(WindowMargin, WindowMargin, WindowMargin, bottom));
        (layout.childControlWidth, layout.childControlHeight, layout.childForceExpandWidth, layout.childForceExpandHeight) = (true, true, false, false);
        return rect;
    }

    static void AtMost(Image window, float width, float height)
    {
        LayoutElement size = window.gameObject.AddComponent<LayoutElement>();
        (size.preferredWidth, size.preferredHeight) = (width, height);
    }

    /// <summary>글자 칸을 부모의 네 변에서 정한 만큼 띄워, 부모와 함께 늘고 줄게 한다.</summary>
    static void Stretch(Text text, float left, float bottom, float right, float top)
    {
        RectTransform rect = text.rectTransform;
        (rect.anchorMin, rect.anchorMax, rect.offsetMin, rect.offsetMax) = (Vector2.zero, Vector2.one, new Vector2(left, bottom), new Vector2(-right, -top));
    }

    /// <summary>UI 그림 한 장. border가 있으면 모서리는 그대로 두고 가운데만 늘인다.</summary>
    static Image Picture(Transform parent, string name, string art, Vector2 anchor, Vector2 position, Vector2 size, int border = 0) =>
        Picture(parent, name, art, anchor, position, size, Vector4.one * border);

    /// <summary>border는 왼쪽, 아래, 오른쪽, 위에서 늘이지 않을 길이.</summary>
    static Image Picture(Transform parent, string name, string art, Vector2 anchor, Vector2 position, Vector2 size, Vector4 border)
    {
        Image image = new GameObject(name, typeof(Image)).GetComponent<Image>();
        RectTransform rect = image.rectTransform;
        rect.SetParent(parent, false);
        (rect.anchorMin, rect.anchorMax, rect.anchoredPosition, rect.sizeDelta) = (anchor, anchor, position, size);
        (image.sprite, image.type, image.raycastTarget) = (LoadSprite(art, border), border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple, false);
        return image;
    }

    /// <summary>border는 화면 기준 길이.</summary>
    static Sprite LoadSprite(string art, Vector4 border = default)
    {
        string path = UiArtDir + art + ".png";
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        Vector4 edges = border * UiArtScale;
        if (importer.textureType != TextureImporterType.Sprite || importer.spriteBorder != edges || importer.spritePixelsPerUnit != 100 * UiArtScale)
        {
            TextureImporterSettings settings = new();
            importer.textureType = TextureImporterType.Sprite;
            importer.ReadTextureSettings(settings);
            (settings.spriteMode, settings.spriteMeshType, settings.spriteBorder, settings.spritePixelsPerUnit) = ((int)SpriteImportMode.Single, SpriteMeshType.FullRect, edges, 100 * UiArtScale);
            (settings.mipmapEnabled, settings.alphaIsTransparency) = (false, true);
            importer.SetTextureSettings(settings);
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    /// <summary>압축하지 않고 원본 그대로 가져오고, 바로 울리도록 미리 읽어 둔다.</summary>
    static AudioClip LoadSound(string path)
    {
        AudioImporter importer = (AudioImporter)AssetImporter.GetAtPath(path);
        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        if (settings.compressionFormat != AudioCompressionFormat.PCM || !settings.preloadAudioData)
        {
            (settings.compressionFormat, settings.preloadAudioData) = (AudioCompressionFormat.PCM, true);
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }

    /// <summary>창 위쪽에 걸친 리본과 그 위의 글자.</summary>
    static Text Ribbon(Transform window, string name, string words, Vector2 anchor, float x)
    {
        Image ribbon = Picture(window, name + "Ribbon", "Ribbon", anchor, new Vector2(x, -4), new Vector2(300, 90), new Vector4(RibbonEnds, 0, RibbonEnds, 0));
        Text text = Label(ribbon.transform, name, words, 42, Vector2.one / 2, new Vector2(0, 5), new Vector2(220, 60), TextAnchor.MiddleCenter);
        text.color = Hex(LightText);
        return text;
    }

    /// <summary>창 위쪽 모서리에 쌓인 눈.</summary>
    static void Snow(Transform window, bool left)
    {
        Image snow = Picture(window, "Snow", "Snow", new Vector2(left ? 0 : 1, 1), new Vector2(left ? 104 : -104, -18), new Vector2(230, 100));
        if (left) snow.rectTransform.localScale = new Vector3(-1, 1, 1);
    }

    static Text Label(Transform parent, string name, string words, int size, Vector2 anchor, Vector2 position, Vector2 area, TextAnchor align)
    {
        Text text = new GameObject(name, typeof(Text)).GetComponent<Text>();
        text.rectTransform.SetParent(parent, false);
        (text.rectTransform.anchorMin, text.rectTransform.anchorMax, text.rectTransform.anchoredPosition, text.rectTransform.sizeDelta) = (anchor, anchor, position, area);
        (text.font, text.text, text.fontSize, text.alignment, text.color, text.raycastTarget) = (font, words, size, align, Hex("4A3A32"), false);
        return text;
    }

    static Button MakeButton(Transform parent, string name, string art, string words, Vector2 anchor, Vector2 position, Vector2 size)
    {
        Image image = Picture(parent, name, art, anchor, position, size, ButtonBorder);
        image.raycastTarget = true;
        Label(image.transform, "Label", words, 46, Vector2.one / 2, new Vector2(0, 5), size, TextAnchor.MiddleCenter).color = Hex(LightText);
        return image.gameObject.AddComponent<Button>();
    }

    // ---- 도구 ----

    static GameObject Prefab(string name, System.Action<GameObject> make)
    {
        GameObject root = new(name);
        make(root);
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + name + ".prefab");
        Object.DestroyImmediate(root);
        return prefab;
    }

    static GameObject Place(GameObject prefab, GameObject parent, float x, float z, float turn)
    {
        GameObject copy = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        if (parent != null) copy.transform.SetParent(parent.transform);
        copy.transform.SetPositionAndRotation(new Vector3(x, 0, z), Quaternion.Euler(0, turn, 0));
        return copy;
    }

    /// <summary>눈에 보이는 부분만 담는 자식. 나중에 진짜 모델로 이것만 갈아 끼운다.</summary>
    static Transform Model(GameObject root)
    {
        Transform model = new GameObject("Model").transform;
        model.SetParent(root.transform);
        return model;
    }

    /// <summary>Tools/build_village.py가 만든 모델을 놓는다. 색은 모델의 꼭짓점에 들어 있어 모두 같은 재질을 쓴다.</summary>
    static Transform Shape(Transform parent, string name, Material material = null)
    {
        string path = ShapeDir + name + ".fbx";
        ModelImporter importer = (ModelImporter)AssetImporter.GetAtPath(path);
        bool unwrap = name is not ("Ground" or "PathTiles"); // 이 둘은 구운 그림자를 입힐 자리를 모델이 이미 갖고 있다.
        if (importer.materialImportMode != ModelImporterMaterialImportMode.None || importer.generateSecondaryUV != unwrap)
        {
            importer.generateSecondaryUV = unwrap;
            (importer.materialImportMode, importer.animationType) = (ModelImporterMaterialImportMode.None, ModelImporterAnimationType.None);
            importer.SaveAndReimport();
        }
        GameObject shape = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), parent);
        shape.GetComponent<Renderer>().sharedMaterial = material != null ? material : Paint("Village", "FFFFFF", StorybookShader);
        return shape.transform;
    }

    /// <summary>모양 그대로 밟고 다닐 수 있게 한다.</summary>
    static void Walkable(Transform shape) => shape.gameObject.AddComponent<MeshCollider>().sharedMesh = shape.GetComponent<MeshFilter>().sharedMesh;

    static Transform Part(Transform parent, PrimitiveType shape, string name, Vector3 position, Vector3 size, string material, string color, bool glows = false)
    {
        GameObject part = GameObject.CreatePrimitive(shape);
        part.name = name;
        part.transform.SetParent(parent, false);
        (part.transform.localPosition, part.transform.localScale) = (position, size);
        part.GetComponent<Renderer>().sharedMaterial = Paint(material, color, glows ? GlowShader : StorybookShader);
        if (name != "Ground") Object.DestroyImmediate(part.GetComponent<Collider>());
        return part.transform;
    }

    static Material Paint(string name, string color, string shader)
    {
        string path = MaterialDir + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null) AssetDatabase.CreateAsset(material = new Material(Shader.Find(shader)), path);
        // 다시 만들 때마다 셰이더의 기본값에서 시작한다.
        material.shader = Shader.Find(shader);
        material.CopyPropertiesFromMaterial(new Material(material.shader));
        material.SetColor("_BaseColor", Hex(color));
        return material;
    }

    static void Capsule(GameObject root, float radius, float height)
    {
        CapsuleCollider body = root.AddComponent<CapsuleCollider>();
        (body.radius, body.height, body.center) = (radius, height, Vector3.up * height / 2f);
    }

    static void Kinematic(GameObject root) => root.AddComponent<Rigidbody>().isKinematic = true;

    static T Data<T>(string name) where T : ScriptableObject
    {
        string path = DataDir + name + ".asset";
        T data = AssetDatabase.LoadAssetAtPath<T>(path);
        if (data == null) AssetDatabase.CreateAsset(data = ScriptableObject.CreateInstance<T>(), path);
        return data;
    }

    static InputActionReference Action(InputActionReference[] actions, string name) => actions.First(a => a.action.actionMap.name + "/" + a.action.name == name);

    static Color Hex(string color) => ColorUtility.TryParseHtmlString("#" + color, out Color parsed) ? parsed : throw new System.ArgumentException(color);

    static void Set(Object target, params (string field, object value)[] fields)
    {
        SerializedObject data = new(target);
        foreach ((string field, object value) in fields)
        {
            SerializedProperty property = data.FindProperty(field);
            if (value is string words) property.stringValue = words;
            else if (value is LayerMask mask) property.intValue = mask.value;
            else if (value is float number) property.floatValue = number;
            else if (value is Object[] many)
            {
                property.arraySize = many.Length;
                for (int i = 0; i < many.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = many[i];
            }
            else if (value is Vector2[] places)
            {
                property.arraySize = places.Length;
                for (int i = 0; i < places.Length; i++) property.GetArrayElementAtIndex(i).vector2Value = places[i];
            }
            else property.objectReferenceValue = (Object)value;
        }
        data.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(target);
    }

    static void SetChoices(DialogueData dialogue, params (string label, ItemData gift, string[] replies)[] choices)
    {
        SerializedObject data = new(dialogue);
        SerializedProperty list = data.FindProperty("choices");
        list.arraySize = choices.Length;
        for (int i = 0; i < choices.Length; i++)
        {
            SerializedProperty choice = list.GetArrayElementAtIndex(i), replies = choice.FindPropertyRelative("replies");
            choice.FindPropertyRelative("label").stringValue = choices[i].label;
            choice.FindPropertyRelative("gift").objectReferenceValue = choices[i].gift;
            replies.arraySize = choices[i].replies.Length;
            for (int n = 0; n < choices[i].replies.Length; n++) replies.GetArrayElementAtIndex(n).stringValue = choices[i].replies[n];
        }
        data.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(dialogue);
    }
}
