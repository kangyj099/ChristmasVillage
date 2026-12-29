using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

/// <summary>손가락 터치를 흉내 내어 시작부터 성냥을 쓰는 장면까지 플레이한다. 실행 인자 -shotDir을 주면 화면을 찍어 둔다.</summary>
public class PlaythroughTest
{
    const float FrameTime = 1f / 30f;
    const float BiggestHead = 0.33f; // 앞으로 커질 머리와 머리카락까지 넉넉히 잡은 반지름 (미터)
    static readonly string[] YesReplies = { "네가 있어서 올해가 따듯했던 거구나", "네 덕분에 세상이 조금 따듯해졌어", "내년에도 잘 부탁해", "그렇구나, 고마워" };
    static readonly string[] NoReplies = { "그럼 한 바퀴 돌고 올게. 다시 생각해 봐.", "솔직하네. 내년엔 착하게 살자!", "괜찮아, 올해 아직 남았어." };

    Touchscreen touch;
    Keyboard keyboard;
    Gamepad pad;
    Transform player;
    Inventory inventory;
    EndingSequence ending;
    int gameFrameRate; // 시험이 손대기 전에 게임이 정해 둔 값

    [UnitySetUp]
    public IEnumerator Open()
    {
        AudioListener.volume = 0f; // 시험하는 동안 스피커로 소리가 나지 않게 한다. 재생 시각과 AudioSource의 크기는 그대로다.
        Application.runInBackground = true;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        Time.captureDeltaTime = FrameTime;
        (gameFrameRate, Application.targetFrameRate) = (Application.targetFrameRate, -1); // 시험은 기다리지 않고 빨리 돌린다.
        touch = InputSystem.AddDevice<Touchscreen>();
        keyboard = InputSystem.AddDevice<Keyboard>();
        yield return SceneManager.LoadSceneAsync("Village");
        yield return null;
        player = UnityEngine.Object.FindFirstObjectByType<PlayerController>().transform;
        inventory = player.GetComponent<Inventory>();
        ending = UnityEngine.Object.FindFirstObjectByType<EndingSequence>();
        Camera.main.aspect = ShotWidth / (float)ShotHeight; // 시험 창은 휴대폰보다 좁다.

        Assert.IsNotNull(Find("OpeningCover"), "처음에는 단색이 화면을 덮어야 한다");
        yield return GoBack();
        Assert.IsNotNull(Find("OpeningCover"));
        Assert.IsNull(Find("QuitPanel"), "시작 화면에서는 뒤로 가기를 무시해야 한다");
        yield return Until(() => Find("OpeningCover") == null, 3f, "덮은 색이 사라져야 한다");
    }

    [TearDown]
    public void Close()
    {
        InputSystem.RemoveDevice(touch);
        InputSystem.RemoveDevice(keyboard);
        if (pad != null) InputSystem.RemoveDevice(pad);
        pad = null;
        Time.captureDeltaTime = 0f;
        Application.targetFrameRate = gameFrameRate;
        AudioListener.volume = 1f;
    }

    /// <summary>정해 두지 않으면 휴대폰에서는 30장으로 돈다.</summary>
    [Test]
    public void GameAsksForSixtyFrames() => Assert.AreEqual(60, gameFrameRate);

    [UnityTest, Timeout(100000)]
    public IEnumerator TouchFromStartToMatch()
    {
        yield return Wait(0.5f);
        yield return Shot("01_start");

        yield return WalkTo("Npc_Cardigan");
        yield return Tap("TalkButton");
        Assert.AreEqual("메리 크리스마스야", Line());
        yield return Wait(1f);
        AssertSpeakerSeen("Npc_Cardigan");
        yield return Shot("02_cardigan");
        yield return Tap("CloseArea");
        Assert.IsNull(Find("DialoguePanel"), "대화창이 닫혀야 한다");

        yield return WalkTo("Npc_Tree");
        yield return Tap("TalkButton");
        Assert.AreEqual("크리스마스에는 축복을", Line());
        yield return Wait(1.2f);
        Transform tree = GameObject.Find("Npc_Tree").transform;
        Assert.Less(Vector3.Angle(tree.forward, Flat(player.position - tree.position)), 5f, "트리가 플레이어를 돌아봐야 한다");
        AssertSpeakerSeen("Npc_Tree");
        yield return Shot("03_tree");
        yield return Tap("CloseArea");
        yield return Wait(1.2f);
        Assert.Less(Vector3.Angle(tree.forward, Vector3.forward), 5f, "대화가 끝나면 다시 등을 보여야 한다");

        HashSet<string> heard = new();
        for (int i = 0; i < 12; i++)
        {
            yield return AskRudolph();
            if (i == 0)
            {
                Vector3 before = GameObject.Find("Npc_Rudolph").transform.position;
                yield return Wait(1f);
                Assert.AreEqual(before, GameObject.Find("Npc_Rudolph").transform.position, "대화 중에는 멈춰야 한다");
                yield return Shot("04_rudolph");
            }
            yield return Tap("Choice2");
            CollectionAssert.Contains(NoReplies, Line());
            heard.Add(Line());
            yield return Tap("CloseArea");
        }
        Assert.Greater(heard.Count, 1, "\"아니\"의 대답이 섞여 나와야 한다");
        Assert.AreEqual(0, inventory.Items.Count);

        heard.Clear();
        for (int i = 0; i < 12; i++)
        {
            yield return AskRudolph();
            yield return Tap("Choice1");
            CollectionAssert.Contains(YesReplies, Line());
            heard.Add(Line());
            if (i == 0) yield return Shot("05_yes");
            yield return Tap("CloseArea");
            Assert.AreEqual(1, inventory.Items.Count, "성냥은 갖고 있지 않을 때만 준다");
            if (i > 0)
            {
                Assert.IsNull(Find("ItemNotice"), "받지 않았으면 알림도 없다");
                continue;
            }
            yield return Wait(0.3f);
            Assert.AreEqual("성냥을 받았다", Find("Message").GetComponent<Text>().text);
            yield return Shot("05b_notice");
            yield return Wait(5f);
            Assert.IsNull(Find("ItemNotice"), "알림은 잠깐만 떠야 한다");
            Assert.AreEqual(Vector3.one, Find("BagButton").localScale);
        }
        Assert.Greater(heard.Count, 1, "\"응\"의 대답이 섞여 나와야 한다");

        yield return UseMatch(true);
        yield return AskRudolph();
        yield return Tap("Choice1");
        yield return Tap("CloseArea");
        Assert.AreEqual(1, inventory.Items.Count, "쓴 뒤에는 다시 받을 수 있다");
        yield return null;
        Assert.IsNotNull(Find("ItemNotice"), "다시 받으면 다시 알린다");
        yield return UseMatch(false);
        Assert.IsNull(Find("ItemNotice"), "가방을 열면 안내가 끝난다");
        Assert.AreEqual(Vector3.one, Find("BagButton").localScale);
    }

    [UnityTest, Timeout(40000)]
    public IEnumerator DragTurnsCameraAndKeyboardWorks()
    {
        Transform view = Camera.main.transform;
        float yaw = view.eulerAngles.y;
        Vector2 at = new(Screen.width * 0.6f, Screen.height * 0.6f);
        Touch(UnityEngine.InputSystem.TouchPhase.Began, at);
        yield return null;
        for (int i = 0; i < 10; i++)
        {
            at.x += Screen.width * 0.02f;
            Touch(UnityEngine.InputSystem.TouchPhase.Moved, at);
            yield return null;
        }
        Touch(UnityEngine.InputSystem.TouchPhase.Ended, at);
        yield return Wait(0.2f);
        Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(yaw, view.eulerAngles.y)), 20f, "끌면 카메라가 돌아야 한다");

        Vector3 start = player.position;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
        yield return Wait(1f);
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;
        Assert.Greater(Vector3.Distance(start, player.position), 0.7f, "W로 걸어야 한다");

        yield return WalkTo("Npc_Rudolph");
        yield return Press(Key.E);
        Assert.AreEqual("올 한해 착하게 살았니?", Line());
        yield return Press(Key.E);
        Assert.IsNotNull(Find("DialoguePanel"), "고르기 전에는 닫히지 않아야 한다");
        yield return Press(Key.Enter);
        CollectionAssert.Contains(YesReplies, Line());
        yield return Press(Key.E);
        Assert.IsNull(Find("DialoguePanel"));
        Assert.AreEqual(1, inventory.Items.Count);
    }

    /// <summary>세로와 가로의 여러 화면 비율에서 창과 버튼을 하나씩 띄워, 화면 밖으로 나가거나 글자가 잘리는 것이 없는지 본다.</summary>
    [UnityTest, Timeout(60000)]
    public IEnumerator UiFitsInside([Values("1080x2520", "1170x2532", "750x1334", "1536x2048", "2048x1536", "1334x750", "2532x1170")] string size)
    {
        int[] sides = size.Split('x').Select(int.Parse).ToArray();
        Canvas canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
        DialogueWindow dialogue = canvas.GetComponent<DialogueWindow>();
        InventoryWindow bag = canvas.GetComponent<InventoryWindow>();
        QuitWindow quit = canvas.GetComponent<QuitWindow>();
        DialogueData asks = Resources.FindObjectsOfTypeAll<DialogueData>().First(data => data.Choices.Length == 2);
        ItemData match = asks.Choices.Select(choice => choice.Gift).First(gift => gift != null);
        string longest = YesReplies.Concat(NoReplies).OrderBy(reply => reply.Length).Last();

        yield return WalkTo("Npc_Rudolph"); // 말 걸기 버튼까지 띄워 둔다.
        RenderTexture image = new(sides[0], sides[1], 24);
        Camera.main.targetTexture = image;
        (canvas.renderMode, canvas.worldCamera, canvas.planeDistance) = (RenderMode.ScreenSpaceCamera, Camera.main, 0.5f);

        inventory.Add(match);
        yield return null;
        yield return AssertUiInside("TalkButton", "BagButton", "StickBase", "ItemNotice");
        Find("BagButton").GetComponent<Button>().onClick.Invoke();
        yield return AssertUiInside("BagPanel", "UseButton", "CloseButton");
        bag.Close();
        quit.Open();
        yield return AssertUiInside("QuitPaper", "QuitYes", "QuitNo");
        quit.Close();
        dialogue.Show(asks, _ => { }, () => { });
        yield return AssertUiInside("Bubble", "Choice1", "Choice2");
        Find("Line").GetComponent<Text>().text = longest;
        yield return AssertUiInside("Bubble");

        dialogue.Cancel();
        Camera.main.targetTexture = null;
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        yield return null;
        image.Release();
    }

    /// <summary>창이 열릴 때와 버튼을 누를 때 소리가 나는지 본다. 코드로 새로 만든 "사용하기" 버튼도 본다.</summary>
    [UnityTest, Timeout(40000)]
    public IEnumerator ButtonsAndWindowsMakeSound()
    {
        AudioSource sound = UnityEngine.Object.FindFirstObjectByType<UiSound>().GetComponent<AudioSource>();
        Assert.IsFalse(sound.isPlaying, "아무것도 누르지 않으면 조용해야 한다");
        inventory.Add(Resources.FindObjectsOfTypeAll<DialogueData>().SelectMany(data => data.Choices).Select(choice => choice.Gift).First(gift => gift != null));
        foreach (string button in new[] { "BagButton", "CloseButton", "BagButton", "UseButton" })
        {
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.IsFalse(sound.isPlaying, "소리가 짧게 끝나야 한다");
            yield return Tap(button);
            Assert.IsTrue(sound.isPlaying, button + "을 누르면 소리가 나야 한다");
        }
        yield return Until(() => !ending.IsPlaying, 60f, "성냥 장면이 끝나야 한다"); // 장면 도중에 시험을 끝내면 다음 시험이 오류를 본다.
    }

    /// <summary>이름을 준 것이 떠 있는지 보고, 보이는 그림과 글자가 모두 화면 안에 있는지 본다.</summary>
    static IEnumerator AssertUiInside(params string[] shown)
    {
        yield return null;
        yield return null;
        foreach (string name in shown) Assert.IsNotNull(Find(name), name + "이 떠 있어야 한다");
        Canvas canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
        Rect screen = ((RectTransform)canvas.transform).rect;
        foreach (Graphic part in canvas.GetComponentsInChildren<Graphic>().Where(part => part.color.a > 0f))
        {
            RectTransform rect = part.rectTransform;
            foreach (Vector2 corner in new[] { rect.rect.min, rect.rect.max })
            {
                Vector2 at = canvas.transform.InverseTransformPoint(rect.TransformPoint(corner));
                Assert.IsTrue(at.x > screen.xMin - 1f && at.x < screen.xMax + 1f && at.y > screen.yMin - 1f && at.y < screen.yMax + 1f, $"{part.name}이 화면 밖으로 나간다: {at}, 화면 {screen}");
            }
            if (part is Text text && text.text != "")
                Assert.AreEqual(text.text.Length, text.cachedTextGenerator.characterCountVisible, $"{part.name}의 글자가 잘린다: {text.text}");
        }
    }

    /// <summary>안드로이드의 뒤로 가기는 Esc 키로 들어온다. 끝낼지 묻고, "응"을 골라야만 끝나는지 본다.</summary>
    [UnityTest, Timeout(40000)]
    public IEnumerator BackKeyAsksBeforeQuitting()
    {
        int quits = 0;
        UnityEngine.Object.FindFirstObjectByType<QuitWindow>().Quit = () => quits++;
        yield return WalkTo("Npc_Cardigan");
        Assert.IsNotNull(Find("TalkButton"));

        yield return GoBack();
        Assert.IsNotNull(Find("QuitPanel"), "끝낼지 물어야 한다");
        Assert.Less(Vector2.Distance(Center(Find("QuitPaper")), new Vector2(Screen.width, Screen.height) / 2f), 2f, "화면 가운데에 떠야 한다");
        Assert.IsNull(Find("TalkButton"), "묻는 동안에는 말을 걸 수 없어야 한다");
        Assert.IsNull(Find("BagButton"), "묻는 동안에는 가방을 열 수 없어야 한다");
        yield return Shot("quit_window");
        Vector3 stoodAt = player.position;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S));
        yield return Wait(0.5f);
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;
        Assert.Less(Flat(player.position - stoodAt).magnitude, 0.02f, "묻는 동안에는 걷지 않아야 한다");
        yield return Press(Key.E);
        Assert.IsNotNull(Find("QuitPanel"), "말 걸기 키로는 닫히지 않아야 한다");
        Assert.IsNull(Find("DialoguePanel"), "묻는 동안에는 말을 걸 수 없어야 한다");

        yield return GoBack();
        Assert.IsNull(Find("QuitPanel"), "한 번 더 누르면 닫혀야 한다");
        Assert.IsNotNull(Find("BagButton"), "다시 돌아다닐 수 있어야 한다");
        yield return GoBack();
        yield return Tap("QuitNo");
        Assert.IsNull(Find("QuitPanel"), "아니를 고르면 닫혀야 한다");
        Assert.AreEqual(0, quits, "응을 고르기 전에는 끝나지 않아야 한다");

        yield return Tap("TalkButton");
        Assert.AreEqual("메리 크리스마스야", Line());
        yield return GoBack();
        Assert.IsNull(Find("DialoguePanel"), "대화 중이면 대화만 닫혀야 한다");
        Assert.IsNull(Find("QuitPanel"));
        yield return Tap("BagButton");
        yield return GoBack();
        Assert.IsNull(Find("BagPanel"), "가방이 열려 있으면 가방만 닫혀야 한다");
        Assert.IsNull(Find("QuitPanel"));

        yield return GoBack();
        yield return Tap("QuitYes");
        Assert.AreEqual(1, quits, "응을 고르면 끝나야 한다");
    }

    /// <summary>고르는 도중에 뒤로 가기로 대화를 닫아도 루돌프가 다시 걷고, 성냥은 받지 않는지 본다.</summary>
    [UnityTest, Timeout(60000)]
    public IEnumerator RudolphWalksOnAfterBackKey()
    {
        yield return AskRudolph();
        Transform rudolph = GameObject.Find("Npc_Rudolph").transform;
        yield return GoBack();
        Assert.IsNull(Find("DialoguePanel"), "고르기 전에도 닫혀야 한다");
        Assert.AreEqual(0, inventory.Items.Count);

        // 플레이어가 앞을 막아서 멈춘 것과 구별되도록 비켜선다.
        MovePlayer(new Vector2(0f, -11f));
        Vector3 before = rudolph.position;
        yield return Wait(2f);
        Assert.Greater(Vector3.Distance(before, rudolph.position), 1f, "다시 걸어야 한다");
        Assert.Less(Vector3.Angle(rudolph.forward, rudolph.GetComponent<Npc>().RestFacing * Vector3.forward), 5f, "가던 쪽을 봐야 한다");

        yield return AskRudolph();
        yield return Tap("Choice1");
        yield return GoBack();
        Assert.IsNull(Find("DialoguePanel"), "대답을 듣는 중에도 닫혀야 한다");
        Assert.AreEqual(1, inventory.Items.Count, "이미 받은 성냥은 그대로 있어야 한다");
    }

    /// <summary>걷는 동안 땅을 디딘 발이 제자리에 머무는지, 멈추면 서기로 돌아오는지 본다.</summary>
    [UnityTest, Timeout(40000)]
    public IEnumerator FeetStayWherePlanted([Values("Player", "Npc_Rudolph", "Npc_Cardigan")] string who)
    {
        Transform walker = GameObject.Find(who).transform;
        Animator body = walker.GetComponentInChildren<Animator>();
        Transform[] feet = body.GetComponentsInChildren<Transform>().Where(bone => bone.name.EndsWith("_Foot")).ToArray();
        Assert.AreEqual(2, feet.Length);
        body.cullingMode = AnimatorCullingMode.AlwaysAnimate; // 시험은 화면을 그리지 않아, 보이지 않는 캐릭터로 여겨져 동작이 멈춘다.
        if (who == "Player") InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
        yield return Wait(1f);
        yield return Shot("walk_" + who);

        float slid = 0f, walked = 0f;
        for (int i = 0; i < 30; i++)
        {
            Vector3 before = walker.position;
            Vector3[] planted = feet.Select(foot => foot.position).ToArray();
            yield return null;
            walked += Vector3.Distance(before, walker.position);
            // 두 발 가운데 덜 움직인 발이 땅을 디딘 발이다.
            slid += feet.Select((foot, k) => Flat(foot.position - planted[k]).magnitude).Min();
        }
        Debug.Log($"[걷기] {who} 나아간 거리 {walked:F2} 디딘 발이 움직인 거리 {slid:F2}");
        Assert.Greater(walked, 0.5f);
        Assert.Less(slid, walked * 0.35f, "디딘 발이 미끄러진다");
        if (who != "Player") yield break;

        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return Wait(0.5f);
        Assert.IsTrue(body.GetCurrentAnimatorStateInfo(0).IsName("Idle"), "멈추면 서 있어야 한다");
    }

    /// <summary>가디건이 마을을 한 바퀴 도는 동안 아무것에도 겹치지 않고, 눈 둔덕을 밟거나 멈춰 서지 않는지 본다.</summary>
    [UnityTest, Timeout(60000)]
    public IEnumerator CardiganStrollsAroundVillage()
    {
        Transform cardigan = GameObject.Find("Npc_Cardigan").transform;
        Vector3 start = cardigan.position, before = start, checkedAt = start;
        Assert.Less(Vector3.Distance(start, new Vector3(3.4f, 0f, -7f)), 1.5f, "처음에는 시작 자리에서 보이는 곳에 있어야 한다");
        AssertOnScreen(start + Vector3.up, "가디건");
        MovePlayer(new Vector2(0f, -12.5f));
        string[] floors = { "Ground", "PathTiles", "Boundary" };
        float farthest = 0f, walked = 0f, fastest = 0f, highest = 0f, lap = 0f;
        bool isBack = false;
        HashSet<int> sides = new();
        for (int i = 1; !isBack; i++)
        {
            Assert.Less(i * FrameTime, 150f, "한 바퀴를 돌아와야 한다");
            yield return null;
            Vector3 at = cardigan.position;
            Collider[] touching = Physics.OverlapCapsule(at + Vector3.up * 0.5f, at + Vector3.up * 1.35f, 0.3f, ~0, QueryTriggerInteraction.Collide);
            foreach (Collider other in touching) Assert.IsTrue(other.transform == cardigan || floors.Contains(other.name), $"{at}에서 {other.name}에 겹친다");
            foreach (RaycastHit hit in Physics.RaycastAll(at + Vector3.up, Vector3.down, 2f))
                if (floors.Contains(hit.collider.name)) highest = Mathf.Max(highest, hit.point.y);
            float step = Vector3.Distance(before, at);
            (walked, fastest, before) = (walked + step, Mathf.Max(fastest, step / FrameTime), at);
            farthest = Mathf.Max(farthest, Vector3.Distance(start, at));
            sides.Add(Mathf.FloorToInt(Mathf.Atan2(at.x, at.z) / (Mathf.PI / 2f)));
            if (i % 90 == 0)
            {
                Assert.Greater(Vector3.Distance(checkedAt, at), 0.5f, $"{at}에서 멈춰 있다");
                checkedAt = at;
            }
            (isBack, lap) = (farthest > 10f && Vector3.Distance(start, at) < 0.6f, i * FrameTime);
        }
        Debug.Log($"[가디건] 한 바퀴 {walked:F1}m {lap:F0}초, 가장 빠를 때 {fastest:F2}m/s, 밟은 눈의 가장 높은 곳 {highest:F3}m");
        Assert.AreEqual(4, sides.Count, "트리의 네 쪽을 모두 지나야 한다");
        Assert.Less(fastest, 0.95f, "플레이어가 따라잡을 수 있어야 한다");
        Assert.Less(highest, 0.05f, "눈 둔덕을 밟지 않아야 한다");
    }

    /// <summary>길 곳곳에서 말을 걸어, 가디건이 멈춰서 플레이어를 보고 끝나면 이어서 걷는지 본다. 앞을 막으면 비킬 때까지 기다린다.</summary>
    [UnityTest, Timeout(100000)]
    public IEnumerator CardiganStopsToTalk()
    {
        Transform cardigan = GameObject.Find("Npc_Cardigan").transform;
        Npc npc = cardigan.GetComponent<Npc>();
        for (int i = 0; i < 9; i++)
        {
            MovePlayer(new Vector2(0f, -12.5f));
            yield return Wait(9f);
            Vector3 behind = cardigan.position - cardigan.forward * 1.1f;
            MovePlayer(new Vector2(behind.x, behind.z));
            yield return Wait(0.2f);
            yield return Tap("TalkButton");
            Assert.AreEqual("메리 크리스마스야", Line());
            Vector3 stoppedAt = cardigan.position;
            yield return Wait(1.2f);
            Assert.Less(Vector3.Distance(stoppedAt, cardigan.position), 0.01f, "말하는 동안 멈춰야 한다");
            Assert.Less(Vector3.Angle(cardigan.forward, Flat(player.position - cardigan.position)), 5f, "플레이어를 봐야 한다");
            yield return Shot("talk_cardigan_" + i);
            AssertSpeakerSeen("Npc_Cardigan");
            yield return Tap("CloseArea");
            yield return Wait(3f);
            Assert.Greater(Vector3.Distance(stoppedAt, cardigan.position), 0.8f, $"{stoppedAt}에서 이어서 걸어야 한다");
        }

        Vector3 ahead = cardigan.position + npc.RestFacing * Vector3.forward * 1.8f;
        MovePlayer(new Vector2(ahead.x, ahead.z));
        yield return Wait(5f);
        Vector3 blockedAt = cardigan.position, playerAt = player.position;
        yield return Wait(5f);
        Assert.Less(Vector3.Distance(blockedAt, cardigan.position), 0.01f, "앞이 막히면 기다려야 한다");
        Assert.Less(Vector3.Distance(playerAt, player.position), 0.01f, "플레이어를 밀지 않아야 한다");
        Assert.Greater(Flat(player.position - cardigan.position).magnitude, 0.7f, "플레이어와 겹치지 않아야 한다");
        MovePlayer(new Vector2(0f, -12.5f));
        yield return Wait(4f);
        Assert.Greater(Vector3.Distance(blockedAt, cardigan.position), 1f, "비켜 주면 다시 걸어야 한다");
    }

    /// <summary>나무와 집, 마을 끝을 화면을 돌리며 걷는 동안, 캐릭터가 늘 화면 안에 있고 카메라가 한 장 사이에 튀지 않는지 본다.</summary>
    [UnityTest, Timeout(100000)]
    public IEnumerator CameraKeepsPlayerInView([Values("pine", "betweenPines", "behindHouse", "houseCorner", "edge", "treeNpc")] string place, [Values(-60f, 0f, 60f)] float turn)
    {
        // 걷기 시작하는 자리와 걷는 방향
        (Vector2 at, float way) = place switch
        {
            "pine" => (new Vector2(-12.3f, -2.5f), 90f),
            "betweenPines" => (new Vector2(-3.9f, 10.4f), 90f),
            "behindHouse" => (new Vector2(-12.9f, -2f), 0f),
            "houseCorner" => (new Vector2(8.6f, 2.6f), 90f),
            "edge" => (new Vector2(-3.3f, -13f), 90f),
            _ => (new Vector2(-3f, 2f), 90f),
        };
        pad = InputSystem.AddDevice<Gamepad>();
        MovePlayer(at);
        Animator body = player.GetComponentInChildren<Animator>();
        body.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        Transform head = body.GetComponentsInChildren<Transform>().First(bone => bone.name == "J_Bip_C_Head"), hips = body.GetComponentsInChildren<Transform>().First(bone => bone.name == "J_Bip_C_Hips");
        yield return Wait(2f);

        Transform view = Camera.main.transform;
        LayerMask walls = ~(1 << LayerMask.NameToLayer("Ignore Raycast"));
        Pose before = CameraPose();
        Vector3 stoodAt = player.position;
        Vector2 finger = new(Screen.width * 0.6f, Screen.height * 0.6f);
        float farthestStep = 0f, widestTurn = 0f, hiddenFor = 0f, longestHidden = 0f, steepest = 0f;
        List<float> turnedAt = new(); // 오르다가 내리거나 내리다가 오르기 시작한 때
        bool wasRising = false;
        Touch(UnityEngine.InputSystem.TouchPhase.Began, finger);
        for (float t = 0f; t < 12f; t += FrameTime)
        {
            finger.x += turn / 180f * Screen.width * FrameTime; // 화면 너비만큼 끌면 반 바퀴 돈다.
            Touch(UnityEngine.InputSystem.TouchPhase.Moved, finger);
            // 카메라가 돌아도 정한 방향으로 걷는다. 뒤의 절반은 왔던 길로 돌아간다.
            float heading = (way + (t < 6f ? 0f : 180f) - view.eulerAngles.y) * Mathf.Deg2Rad;
            InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = new Vector2(Mathf.Sin(heading), Mathf.Cos(heading)) });
            yield return null;

            Pose now = CameraPose();
            AssertOnScreen(head.position + Vector3.up * 0.2f, "머리");
            AssertOnScreen(head.position, "머리");
            AssertOnScreen(hips.position, "몸통");
            AssertHeadNotCut();
            farthestStep = Mathf.Max(farthestStep, Vector3.Distance(now.position - before.position, player.position - stoodAt));
            widestTurn = Mathf.Max(widestTurn, Quaternion.Angle(before.rotation, now.rotation));
            steepest = Mathf.Max(steepest, view.eulerAngles.x > 180f ? 0f : view.eulerAngles.x);
            float rose = Mathf.DeltaAngle(before.rotation.eulerAngles.x, now.rotation.eulerAngles.x);
            if (Mathf.Abs(rose) > 0.05f && rose > 0f != wasRising)
            {
                wasRising = rose > 0f;
                turnedAt.Add(t);
            }
            hiddenFor = Physics.Linecast(head.position, now.position, walls, QueryTriggerInteraction.Ignore) ? hiddenFor + FrameTime : 0f;
            longestHidden = Mathf.Max(longestHidden, hiddenFor);
            (before, stoodAt) = (now, player.position);
        }
        Touch(UnityEngine.InputSystem.TouchPhase.Ended, finger);
        InputSystem.QueueStateEvent(pad, new GamepadState());
        Debug.Log($"[카메라] {place} {turn} 한 장에 옮긴 거리 {farthestStep:F2} 돈 각도 {widestTurn:F1} 가장 가파른 각도 {steepest:F0} 가장 오래 가린 시간 {longestHidden:F2} 오르내림이 바뀐 때 {string.Join(" ", turnedAt.Select(at => at.ToString("F1")))}");
        Assert.Less(farthestStep, 0.6f, "카메라가 튄다");
        Assert.Less(widestTurn, 8f, "카메라 각도가 튄다");
        Assert.Less(longestHidden, 1.5f, "가린 채로 두면 안 된다");
        for (int i = 2; i < turnedAt.Count; i++) Assert.Greater(turnedAt[i] - turnedAt[i - 2], 1f, "오르내리며 떨리면 안 된다");
    }

    /// <summary>한자리에 서 있어도 루돌프와 수레에 끼이거나 밀려 올라가지 않는지 본다.</summary>
    [UnityTest, Timeout(40000)]
    public IEnumerator StandingInRudolphsWayIsSafe()
    {
        Transform rudolph = GameObject.Find("Npc_Rudolph").transform;
        MovePlayer(new Vector2(0f, -4.5f));
        yield return Wait(20f);
        Vector3 blockedAt = rudolph.position;
        yield return Wait(1f);
        Assert.AreEqual(blockedAt, rudolph.position, "앞이 막히면 기다려야 한다");

        Vector3 behind = rudolph.position - rudolph.forward * 0.8f;
        MovePlayer(new Vector2(behind.x, behind.z));
        for (float t = 0f; t < 30f; t += Time.deltaTime)
        {
            Assert.Less(player.position.y, 0.4f, "수레 위로 올라가면 안 된다");
            yield return null;
        }
        Assert.Greater(Vector3.Distance(blockedAt, rudolph.position), 1f, "비켜 주면 다시 걸어야 한다");
    }

    /// <summary>여러 자리에서 성냥을 써 보고, 트리를 배경으로 글자와 성냥불이 온전히 보이는지 본다.</summary>
    [UnityTest, Timeout(60000)]
    public IEnumerator MatchWorksAnywhere([Values("front", "back", "side", "touching", "faceFar", "edge", "corner", "rudolph", "behindHouse", "behindPine")] string place)
    {
        Vector2 at = place switch
        {
            "front" => new(0f, -2.6f),
            "back" => new(0f, 2.6f),
            "side" => new(-3f, 0f),
            "touching" => new(0f, -1.2f),
            "faceFar" => new(0f, 9.5f),
            "edge" => new(0f, -13.1f),
            "corner" => new(12.3f, -11f),
            "rudolph" => new(3.9f, -4.7f), // 글자가 떠 있는 동안 루돌프와 수레가 앞을 지나간다.
            "behindHouse" => new(-12.9f, 1f),
            _ => new(-7.9f, 1.9f),
        };
        MovePlayer(at);
        yield return Wait(3f); // 카메라가 가린 것을 넘겨다보려고 올라가는 것을 기다린다.
        Choice yes = GameObject.Find("Npc_Rudolph").GetComponent<Npc>().Dialogue.Choices[0];
        inventory.Add(yes.Gift);
        Pose cameraBefore = CameraPose();
        inventory.Use(yes.Gift);
        yield return WatchEffect(place, cameraBefore, place.StartsWith("behind"), place != "touching");
    }

    /// <summary>성냥을 쓴 뒤 끝날 때까지 지켜본다.</summary>
    IEnumerator WatchEffect(string shots, Pose cameraBefore, bool hides = false, bool roomInFront = true)
    {
        Transform eye = Camera.main.transform;
        FollowCamera follow = eye.GetComponent<FollowCamera>();
        Npc tree = GameObject.Find("Npc_Tree").GetComponent<Npc>();
        Vector3 playerAt = player.position;

        for (float t = 0f; !follow.IsAtEyes; t += Time.deltaTime)
        {
            Assert.Less(t, 5f, "눈앞까지 다가가야 한다");
            AssertHeadNotCut();
            yield return null;
        }
        Assert.Less(Vector3.Angle(player.forward, Flat(tree.transform.position - player.position)), 1f, "트리를 바라봐야 한다");
        if (shots != null) yield return Shot(shots + "_1eyes");
        Collider[] walkers = new[] { "Npc_Rudolph", "Npc_Cardigan", "GiftCart" }.Select(name => GameObject.Find(name).GetComponentInParent<Collider>()).ToArray();
        yield return Wait(1f);
        if (shots != null) yield return Shot(shots + "_2bloom");
        for (float t = 0f; t < 2.3f; t += Time.deltaTime)
        {
            AssertNotInside(walkers);
            yield return null;
        }
        AssertTextReadable(roomInFront, walkers);
        AssertOnScreen(GameObject.Find("MatchFlame/Fire").transform.position, "성냥불");
        foreach (float part in roomInFront ? new[] { 0.5f, 0.75f } : new[] { 0.5f }) // 바짝 붙으면 가운데만 보인다.
        {
            Vector3 point = tree.transform.position + Vector3.up * tree.Height * part;
            AssertOnScreen(point, "트리");
            foreach (RaycastHit hit in Physics.RaycastAll(eye.position, point - eye.position, Vector3.Distance(eye.position, point), ~WalkerLayer))
                Assert.IsTrue(hit.collider.gameObject == tree.gameObject || Hidden().Contains(hit.collider.GetComponentInChildren<SightBlocker>()), $"{hit.collider.name}이 트리를 가린다");
        }
        Assert.AreEqual(hides, Hidden().Any(), "트리를 가리는 집과 나무만 숨겨야 한다");
        if (shots != null) yield return Shot(shots + "_3text");
        for (float t = 0f; t < ending.GetComponent<AudioSource>().clip.length / 2f; t += Time.deltaTime)
        {
            AssertNotInside(walkers);
            yield return null;
        }
        AssertTextReadable(roomInFront, walkers);
        if (shots != null) yield return Shot(shots + "_3textNext");

        for (float t = 0f; ending.IsPlaying; t += Time.deltaTime)
        {
            Assert.Less(t, 15f, "장면이 끝나야 한다");
            AssertHeadNotCut();
            yield return null;
        }
        yield return null;
        Assert.Less(Vector3.Distance(cameraBefore.position, eye.position), 0.02f, "카메라가 원래 자리로 돌아와야 한다");
        Assert.Less(Quaternion.Angle(cameraBefore.rotation, eye.rotation), 0.1f, "카메라가 원래 방향으로 돌아와야 한다");
        Assert.Less(Flat(playerAt - player.position).magnitude, 0.02f, "장면 중에는 걷지 않아야 한다");
        Assert.IsNotNull(Find("BagButton"), "다시 돌아다닐 수 있어야 한다");
        Assert.IsNull(GameObject.Find("MatchFlame"), "성냥을 치워야 한다");
        AssertVillageBack();
        if (shots != null) yield return Shot(shots + "_4after");
    }

    static int WalkerLayer => 1 << LayerMask.NameToLayer("Ignore Raycast");

    static ParticleSystem.Particle[] Lights()
    {
        ParticleSystem bulbs = GameObject.Find("Bulbs").GetComponent<ParticleSystem>();
        ParticleSystem.Particle[] lights = new ParticleSystem.Particle[bulbs.particleCount];
        bulbs.GetParticles(lights);
        return lights;
    }

    /// <summary>켜진 불빛이 돌아다니는 것의 몸속에 박혀 있지 않은지 본다.</summary>
    static void AssertNotInside(Collider[] walkers)
    {
        foreach (ParticleSystem.Particle light in Lights().Where(light => light.startSize > 0f && light.startColor.a > 64))
            foreach (Collider walker in walkers)
                Assert.Greater(Vector3.Distance(walker.ClosestPoint(light.position), light.position), 0f, $"불빛이 {walker.name} 몸속에 있다");
    }

    /// <summary>불빛이 화면 안에 다 켜져 있고, 성냥불과 겹치거나 집과 나무에 가리지 않는지, 거리가 저마다 다른지 본다.</summary>
    static void AssertTextReadable(bool roomInFront, Collider[] walkers)
    {
        Vector3 eye = Camera.main.transform.position;
        ParticleSystem.Particle[] lights = Lights();
        Assert.Greater(lights.Length, 150);
        Vector3 flame = Camera.main.WorldToViewportPoint(GameObject.Find("MatchFlame/Fire").transform.position);
        foreach (ParticleSystem.Particle light in lights)
        {
            bool nearWalker = walkers.Any(walker => Vector3.Distance(walker.ClosestPoint(light.position), light.position) < 1f); // 막 지나간 것도 있다.
            if (!nearWalker) Assert.AreEqual(255, light.startColor.a, "불빛이 다 켜져 있어야 한다");
            Assert.Greater(light.startSize, 0f, "불빛이 다 켜져 있어야 한다");
            AssertOnScreen(light.position, "불빛");
            Vector3 place = Camera.main.WorldToViewportPoint(light.position);
            Assert.IsTrue(place.x < flame.x - 0.03f || place.y > flame.y + 0.15f, $"글자가 성냥불과 겹친다. 글자 {place} 성냥불 {flame}");
            if (roomInFront)
                foreach (RaycastHit hit in Physics.RaycastAll(eye, light.position - eye, Vector3.Distance(eye, light.position), ~WalkerLayer, QueryTriggerInteraction.Ignore))
                    Assert.IsTrue(Hidden().Contains(hit.collider.GetComponentInChildren<SightBlocker>()), $"불빛을 {hit.collider.name}이 가린다");
        }
        Vector3[] seen = lights.Select(light => Camera.main.transform.InverseTransformPoint(light.position)).ToArray();
        float[] across = seen.Select(at => at.x / at.z).ToArray(), up = seen.Select(at => at.y / at.z).ToArray();
        Debug.Log($"[글자] 폭 {across.Max() - across.Min():F3} 가운데 높이 {(up.Max() + up.Min()) / 2f:F3} 시야각 {Camera.main.fieldOfView:F1} 화면 비율 {Camera.main.aspect:F2}");
        Assert.AreEqual(0.836f, across.Max() - across.Min(), 0.03f, "화면 모양이나 트리와의 거리가 달라도 글자 크기는 같아야 한다");
        Assert.AreEqual(0.14f, (up.Max() + up.Min()) / 2f, 0.03f, "어디서 쓰든 글자가 같은 높이에 떠야 한다");
        float[] depths = seen.Select(at => at.z).ToArray();
        Debug.Log($"[글자] 불빛까지 {depths.Min():F2}미터부터 {depths.Max():F2}미터까지");
        // 트리 바로 앞에서는 트리까지가 짧아, 그 사이의 절반 넘게 퍼져 있는지 본다.
        float room = Flat(GameObject.Find("Npc_Tree").transform.position - eye).magnitude - depths.Min();
        if (roomInFront) Assert.Greater(depths.Max() - depths.Min(), Mathf.Min(1.5f, room / 2f), "가까운 불빛과 먼 불빛이 섞여 있어야 한다");
    }

    /// <summary>첫 불빛이 켜질 때 캐롤이 한 번 울리고, 앞 절반에는 첫 인사말만, 뒤 절반에는 다음 인사말만 보이다가 캐롤과 함께 끝나는지, 불빛의 자리가 움직이지 않는지 본다.</summary>
    [UnityTest, Timeout(60000)]
    public IEnumerator TextFollowsCarol()
    {
        Time.captureDeltaTime = 0f; // 소리는 실제 시간으로 흐른다.
        AudioSource carol = ending.GetComponent<AudioSource>();
        ItemData match = GameObject.Find("Npc_Rudolph").GetComponent<Npc>().Dialogue.Choices[0].Gift;
        inventory.Add(match);
        inventory.Use(match);

        float litAt = -1f, rangAt = -1f;
        yield return Until(() =>
        {
            if (litAt < 0f && Lights().Any(light => light.startSize > 0f)) litAt = Time.time;
            if (rangAt < 0f && carol.isPlaying) rangAt = Time.time;
            return litAt >= 0f && rangAt >= 0f;
        }, 8f, "불빛이 켜지고 캐롤이 울려야 한다");
        Assert.AreEqual(litAt, rangAt, 0.1f, "첫 불빛이 켜질 때 울려야 한다");

        float song = carol.clip.length, half = song / 2f, songEnd = -1f, textEnd = -1f;
        List<(float at, float shown)> shownAt = new();
        List<Vector3> places = new(); // 인사말이 바뀔 때마다 첫 불빛의 자리를 적는다.
        yield return Until(() =>
        {
            float at = Time.time - rangAt;
            ParticleSystem.Particle[] lights = Lights();
            if (textEnd < 0f && lights.Length == 0) textEnd = at;
            if (songEnd < 0f && !carol.isPlaying) songEnd = at;
            if (lights.Length == 0) return songEnd >= 0f;
            if (places.Count == 0 || places[^1] != lights[0].position)
            {
                places.Add(lights[0].position);
                if (places.Count == 2) Assert.AreEqual(half, at, 0.1f, "노래의 가운데에서 인사말이 바뀌어야 한다");
            }
            shownAt.Add((at, lights.Average(light => light.startSize > 0f ? light.startColor.a / 255f : 0f)));
            return false;
        }, 15f, "캐롤이 끝나야 한다");
        Debug.Log($"[글자] 캐롤 {songEnd:F2}초, 글자 {textEnd:F2}초");
        Assert.AreEqual(2, places.Count, "불빛의 자리는 인사말이 바뀔 때만 달라져야 한다");
        float ShownAt(float at) => shownAt.OrderBy(moment => Mathf.Abs(moment.at - at)).First().shown;
        Assert.AreEqual(song, songEnd, 0.2f, "캐롤이 끝까지 울려야 한다");
        Assert.AreEqual(songEnd, textEnd, 0.2f, "글자가 캐롤과 함께 끝나야 한다");
        Assert.Less(ShownAt(half), 0.1f, "앞의 불빛이 다 꺼진 뒤에 다음 불빛이 켜져야 한다");
        foreach (float at in new[] { 1.2f, half - 0.5f, half + 1.2f, song - 0.5f }) Assert.That(ShownAt(at), Is.InRange(0.1f, 0.9f), $"{at}초에는 하나씩 켜지거나 꺼지는 중이어야 한다");
        foreach (float at in new[] { 3.5f, half + 3.5f }) Assert.Greater(ShownAt(at), 0.8f, $"{at}초에는 다 보여야 한다"); // 돌아다니는 것에 닿은 불빛은 꺼져 있다.
        yield return Until(() => { Assert.IsFalse(carol.isPlaying, "한 번만 울려야 한다"); return !ending.IsPlaying; }, 5f, "장면이 끝나야 한다");
    }

    /// <summary>발자국 소리가 걷는 동안에만 나는지 본다. 창이 열리거나 장면이 나오는 동안에는 걷기 키를 누르고 있어도 나지 않아야 한다.</summary>
    [UnityTest, Timeout(60000)]
    public IEnumerator FootstepsOnlyWhileWalking()
    {
        AudioSource steps = player.GetComponent<AudioSource>();
        float loudest = player.GetComponent<Footsteps>().Volume;
        Assert.AreEqual("Slowsteps-2", steps.clip.name);
        Assert.IsTrue(steps.loop);
        Assert.AreEqual(0f, steps.spatialBlend);
        Assert.Less(loudest, ending.GetComponent<AudioSource>().volume, "캐롤보다 작아야 한다");
        Assert.AreEqual(3, UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length, "플레이어의 발자국과 캐롤, UI에서만 소리가 나야 한다");
        Assert.IsFalse(steps.isPlaying, "서 있으면 나지 않아야 한다");

        yield return WalkTo("Npc_Cardigan");
        yield return Wait(0.3f);
        Assert.IsFalse(steps.isPlaying);
        yield return Hold(Key.S);
        Assert.IsTrue(steps.isPlaying, "걸으면 나야 한다");
        Assert.AreEqual(loudest, steps.volume, 0.001f);
        Assert.AreEqual(1f, steps.pitch, "들은 그대로의 빠르기여야 한다");
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;
        yield return null;
        Assert.IsTrue(steps.isPlaying && steps.volume > 0f && steps.volume < loudest, "멈추면 줄어들며 꺼져야 한다");
        yield return Wait(0.3f);
        Assert.IsFalse(steps.isPlaying, "멈추면 꺼져야 한다");
        int stoppedAt = steps.timeSamples;
        Assert.Greater(stoppedAt, 0);
        yield return Hold(Key.S);
        Assert.IsTrue(steps.isPlaying, "다시 걸으면 다시 나야 한다");
        Assert.GreaterOrEqual(steps.timeSamples, stoppedAt, "멈췄던 자리부터 이어져야 한다");

        // 걷기 키를 누른 채로 창을 열고 닫는다.
        yield return Tap("BagButton");
        yield return Wait(0.3f);
        Assert.IsNotNull(Find("BagPanel"));
        Assert.IsFalse(steps.isPlaying, "가방이 열리면 꺼져야 한다");
        yield return Tap("CloseButton");
        yield return Wait(0.3f);
        Assert.IsTrue(steps.isPlaying, "창을 닫고 계속 걸으면 다시 나야 한다");
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S, Key.Escape));
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S));
        yield return Wait(0.4f);
        Assert.IsNotNull(Find("QuitPanel"));
        Assert.IsFalse(steps.isPlaying, "종료 창이 열리면 꺼져야 한다");
        yield return Tap("QuitNo");
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return WalkTo("Npc_Cardigan");
        yield return Hold(Key.S, 0.2f);
        yield return Tap("TalkButton");
        yield return Wait(0.3f);
        Assert.IsNotNull(Find("DialoguePanel"));
        Assert.IsFalse(steps.isPlaying, "대화 창이 열리면 꺼져야 한다");
        yield return Tap("CloseArea");
        yield return Wait(0.3f);
        Assert.IsTrue(steps.isPlaying);

        ItemData match = GameObject.Find("Npc_Rudolph").GetComponent<Npc>().Dialogue.Choices[0].Gift;
        inventory.Add(match);
        inventory.Use(match);
        yield return Wait(0.3f);
        yield return Until(() => { Assert.IsFalse(steps.isPlaying, "성냥 장면에서는 나지 않아야 한다"); return !ending.IsPlaying; }, 20f, "장면이 끝나야 한다");

        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W)); // 뒤로 걸으면 마을 끝에 막힌다.
        yield return SceneManager.LoadSceneAsync("Village");
        yield return null;
        player = UnityEngine.Object.FindFirstObjectByType<PlayerController>().transform;
        steps = player.GetComponent<AudioSource>();
        Vector3 start = player.position;
        yield return Until(() => { bool covered = Find("OpeningCover") != null; Assert.IsFalse(covered && steps.isPlaying, "시작 화면에서는 나지 않아야 한다"); return !covered; }, 3f, "덮은 색이 사라져야 한다");
        Assert.Greater(Flat(player.position - start).magnitude, 0.3f, "걷기 키를 누르고 있었어야 한다");
        yield return Wait(0.3f);
        Assert.IsTrue(steps.isPlaying, "시작 화면이 사라지면 나야 한다");

        yield return Hold(Key.S, 8f);
        Debug.Log($"[발자국] 뒤로 8초 걸은 자리 {player.position}");
        Vector3 blockedAt = player.position;
        yield return Wait(0.5f);
        Assert.Less(Flat(player.position - blockedAt).magnitude, 0.02f, "마을 끝에 막혀 있어야 한다");
        Assert.IsFalse(steps.isPlaying, "막혀서 나아가지 못하면 나지 않아야 한다");
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
    }

    /// <summary>장면이 중간에 끊겨도 숨긴 집이 돌아오고 다시 돌아다닐 수 있는지 본다.</summary>
    [UnityTest, Timeout(60000)]
    public IEnumerator VillageComesBackWhenInterrupted([Values(false, true)] bool wholeObject)
    {
        MovePlayer(new Vector2(-12.9f, 1f));
        yield return Wait(0.3f);
        ItemData match = GameObject.Find("Npc_Rudolph").GetComponent<Npc>().Dialogue.Choices[0].Gift;
        inventory.Add(match);
        inventory.Use(match);
        yield return Wait(4f);
        Assert.IsTrue(Hidden().Any(), "집을 숨기고 있어야 한다");

        if (wholeObject) ending.gameObject.SetActive(false);
        else ending.enabled = false;
        yield return Wait(4f);
        AssertVillageBack();
        Assert.IsFalse(ending.IsPlaying);
        Assert.IsTrue(Camera.main.GetComponent<FollowCamera>().IsBack, "카메라가 돌아와야 한다");
        Assert.IsNotNull(Find("BagButton"), "다시 돌아다닐 수 있어야 한다");
    }

    static SightBlocker[] Hidden() => UnityEngine.Object.FindObjectsByType<SightBlocker>(FindObjectsSortMode.None)
        .Where(blocker => blocker.Looks.All(look => look.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly)).ToArray();

    static void AssertVillageBack()
    {
        foreach (Renderer look in UnityEngine.Object.FindObjectsByType<SightBlocker>(FindObjectsSortMode.None).SelectMany(blocker => blocker.Looks))
        {
            Assert.AreEqual("Village", look.sharedMaterial.name, "숨긴 것이 돌아와야 한다");
            Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.On, look.shadowCastingMode, "숨긴 것이 돌아와야 한다");
        }
    }

    void MovePlayer(Vector2 at)
    {
        CharacterController body = player.GetComponent<CharacterController>();
        body.enabled = false;
        player.position = new Vector3(at.x, 0.1f, at.y);
        body.enabled = true;
    }

    static Pose CameraPose() => new(Camera.main.transform.position, Camera.main.transform.rotation);

    /// <summary>카메라가 그리기 시작하는 면이 머리 안에 들어가면 머리 안쪽이 보인다.</summary>
    void AssertHeadNotCut()
    {
        Camera view = Camera.main;
        Vector3 head = player.GetComponentsInChildren<Transform>().First(bone => bone.name == "J_Bip_C_Head").position + Vector3.up * 0.1f;
        for (float x = 0f; x <= 1f; x += 0.25f)
            for (float y = 0f; y <= 1f; y += 0.25f)
                Assert.Greater(Vector3.Distance(view.ViewportToWorldPoint(new Vector3(x, y, view.nearClipPlane)), head), BiggestHead, "머리 안쪽이 화면에 비친다");
    }

    static void AssertOnScreen(Vector3 point, string what)
    {
        Vector3 at = Camera.main.WorldToViewportPoint(point);
        Assert.IsTrue(at.z > 0f && at.x > 0f && at.x < 1f && at.y > 0f && at.y < 1f, $"{what}이 화면 밖에 있다: {at}");
    }

    IEnumerator AskRudolph()
    {
        yield return WalkTo("Npc_Rudolph");
        yield return Tap("TalkButton");
        Assert.AreEqual("올 한해 착하게 살았니?", Line());
        yield return Wait(1f);
        AssertSpeakerSeen("Npc_Rudolph");
    }

    /// <summary>말하는 사람의 머리부터 허리까지가 대화창 위에 있고, 집이나 나무에 가리지 않는지 본다.</summary>
    static void AssertSpeakerSeen(string who)
    {
        Npc npc = GameObject.Find(who).GetComponent<Npc>();
        RectTransform bubble = Find("Bubble");
        float bubbleTop = bubble.TransformPoint(bubble.rect.max).y / Screen.height;
        foreach (float part in new[] { 0.55f, 0.95f })
        {
            Vector3 point = npc.transform.position + Vector3.up * npc.Height * part;
            AssertOnScreen(point, who);
            Assert.Greater(Camera.main.WorldToViewportPoint(point).y, bubbleTop, who + "의 상체가 대화창에 가린다");
            bool hidden = Physics.Linecast(Camera.main.transform.position, point, out RaycastHit hit) && hit.collider.gameObject != npc.gameObject;
            Assert.IsFalse(hidden, $"{who}를 {(hidden ? hit.collider.name : "")}이 가린다");
        }
    }

    IEnumerator UseMatch(bool shoot)
    {
        yield return Wait(1f); // 대화 화면에서 돌아온 뒤의 카메라 자리를 기준으로 삼는다.
        if (shoot) yield return Shot("05c_before");
        yield return Tap("BagButton");
        if (shoot) yield return Shot("06_bag");
        Pose cameraBefore = CameraPose();
        yield return Tap("UseButton");
        Assert.IsTrue(ending.IsPlaying);
        Assert.AreEqual(0, inventory.Items.Count);
        if (!shoot) ending.StartCoroutine(Poke(9f));
        yield return WatchEffect(shoot ? "07" : null, cameraBefore);
    }

    /// <summary>장면 중에 화면을 끌고 누르고, 걷기와 말 걸기와 뒤로 가기 키를 누른다. 조작이 돌아오기 전에 손을 뗀다.</summary>
    IEnumerator Poke(float seconds)
    {
        for (int i = 0; i < seconds / FrameTime; i++)
        {
            Vector2 at = new(Screen.width * (0.1f + 0.2f * (i % 5)), Screen.height * (0.2f + 0.15f * (i % 4)));
            Touch(i % 5 == 0 ? UnityEngine.InputSystem.TouchPhase.Began : i % 5 == 4 ? UnityEngine.InputSystem.TouchPhase.Ended : UnityEngine.InputSystem.TouchPhase.Moved, at);
            InputSystem.QueueStateEvent(keyboard, i % 2 == 0 ? new KeyboardState(Key.W, Key.E, Key.Escape) : new KeyboardState());
            yield return null;
        }
        Assert.IsTrue(ending.IsPlaying);
        Assert.IsNull(Find("QuitPanel"), "장면 중에는 뒤로 가기를 무시해야 한다");
        Touch(UnityEngine.InputSystem.TouchPhase.Ended, Vector2.zero);
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
    }

    IEnumerator WalkTo(string who)
    {
        Npc npc = GameObject.Find(who).GetComponent<Npc>();
        RectTransform stick = Find("Stick");
        Vector2 middle = Center(stick);
        float reach = 90f * stick.lossyScale.x;
        Touch(UnityEngine.InputSystem.TouchPhase.Began, middle);
        yield return null;
        for (float t = 0f; npc.DistanceTo(player.position) > 1.2f; t += Time.deltaTime)
        {
            Assert.Less(t, 60f, who + "에게 걸어갈 수 있어야 한다");
            Vector3 way = Quaternion.Euler(0f, -Camera.main.transform.eulerAngles.y, 0f) * Flat(npc.transform.position - player.position).normalized;
            Touch(UnityEngine.InputSystem.TouchPhase.Moved, middle + new Vector2(way.x, way.z) * reach);
            yield return null;
        }
        Touch(UnityEngine.InputSystem.TouchPhase.Ended, middle);
        yield return null;
        yield return null;
    }

    IEnumerator Tap(string name)
    {
        yield return Until(() => Find(name) != null, 5f, name + "이 보여야 한다");
        Vector2 at = Center(Find(name));
        Touch(UnityEngine.InputSystem.TouchPhase.Began, at);
        yield return null;
        yield return null;
        Touch(UnityEngine.InputSystem.TouchPhase.Ended, at);
        yield return null;
        yield return null;
    }

    /// <summary>키를 누른 채로 둔다.</summary>
    IEnumerator Hold(Key key, float seconds = 0.4f)
    {
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
        yield return Wait(seconds);
    }

    IEnumerator Press(Key key)
    {
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
        yield return null;
        yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;
        yield return null;
    }

    /// <summary>안드로이드의 뒤로 가기 동작은 Esc를 누른 신호와 뗀 신호가 한꺼번에 들어온다.</summary>
    IEnumerator GoBack()
    {
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;
        yield return null;
    }

    void Touch(UnityEngine.InputSystem.TouchPhase phase, Vector2 at) =>
        InputSystem.QueueStateEvent(touch, new TouchState { touchId = 1, phase = phase, position = at });

    static IEnumerator Until(Func<bool> done, float limit, string message)
    {
        for (float t = 0f; !done(); t += Time.deltaTime)
        {
            Assert.Less(t, limit, message);
            yield return null;
        }
    }

    static IEnumerator Wait(float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime) yield return null;
    }

    static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

    static RectTransform Find(string name)
    {
        GameObject found = GameObject.Find(name);
        return found == null ? null : (RectTransform)found.transform;
    }

    static Vector2 Center(RectTransform rect) => rect.TransformPoint(rect.rect.center);

    static string Line() => Find("Line").GetComponent<Text>().text;

    static int ShotWidth => Argument("-shotWidth", 1600);
    static int ShotHeight => Argument("-shotHeight", 900);

    static int Argument(string name, int otherwise)
    {
        string[] args = Environment.GetCommandLineArgs();
        int at = Array.IndexOf(args, name);
        return at < 0 ? otherwise : int.Parse(args[at + 1]);
    }

    /// <summary>UI까지 담으려고 캔버스를 잠깐 카메라에 붙여 찍는다.</summary>
    static IEnumerator Shot(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        int at = Array.IndexOf(args, "-shotDir");
        if (at < 0) yield break;

        Camera camera = Camera.main;
        Canvas canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
        RenderTexture image = new(ShotWidth, ShotHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        camera.targetTexture = image;
        (canvas.renderMode, canvas.worldCamera, canvas.planeDistance) = (RenderMode.ScreenSpaceCamera, camera, 0.5f);
        yield return null;
        // 캔버스 배율만 바뀌면 글자는 예전 크기로 남아 흐리게 찍힌다.
        foreach (Text text in canvas.GetComponentsInChildren<Text>()) text.SetAllDirty();
        yield return null;
        camera.Render();
        RenderTexture.active = image;
        Texture2D picture = new(image.width, image.height, TextureFormat.RGB24, false);
        picture.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0);
        File.WriteAllBytes(Path.Combine(args[at + 1], name + ".png"), picture.EncodeToPNG());
        RenderTexture.active = null;
        camera.targetTexture = null;
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        yield return null;
        yield return null;
    }
}
