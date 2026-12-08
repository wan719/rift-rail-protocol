using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class RunnerEndlessTests
{
    private const string CharacterKey = "RiftRail.Character";
    private string formerCharacter;
    private const string BestKey = "RiftRail.Endless.BestDistance";
    private Keyboard keyboard;
    private Rigidbody runner;
    private Transform segments;
    private float formerTimeScale;
    private InputSettings.BackgroundBehavior formerBackground;
    private InputSettings.EditorInputBehaviorInPlayMode formerEditorInput;
    private bool hadBest;
    private int formerBest;
    private float openingBossDistance;
    private int openingBossCount;

    [UnitySetUp]
    public IEnumerator LoadEndlessScene()
    {
        formerTimeScale = Time.timeScale;
        formerCharacter = PlayerPrefs.GetString(CharacterKey, string.Empty);
        PlayerPrefs.SetString(CharacterKey, "lin");
        Assert.That(Application.CanStreamedLevelBeLoaded("Arena"), Is.True,
            "Add Arena to the build scene list.");
        hadBest = PlayerPrefs.HasKey(BestKey);
        formerBest = PlayerPrefs.GetInt(BestKey);
        PlayerPrefs.DeleteKey(BestKey);
        formerBackground = InputSystem.settings.backgroundBehavior;
        formerEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode =
            InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        keyboard = InputSystem.AddDevice<Keyboard>();
        yield return SceneManager.LoadSceneAsync("Arena");
        FindSceneObjects();
        Component boss = GetBoss();
        openingBossDistance = CombatValue<float>(boss, "NextBossX") - runner.position.x;
        openingBossCount = CombatValue<int>(boss, "BossCount");
        // 老测试都按「一局一个 Boss」写，这里统一压成 1；序列测试再自己调回 3。
        SetBossCount(boss, 1);
        boss.GetType().GetField("bossInterval", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(boss, 168f);
        SetMaxHealth(runner.GetComponent("RunnerController"), 1);
        yield return WaitFor(() => segments.childCount > 0);
        Time.timeScale = 2f;
    }

    [UnityTearDown]
    public IEnumerator RestoreSettings()
    {
        Time.timeScale = formerTimeScale;
        if (formerCharacter.Length == 0)
            PlayerPrefs.DeleteKey(CharacterKey);
        else
            PlayerPrefs.SetString(CharacterKey, formerCharacter);
        if (keyboard != null)
        {
            InputSystem.RemoveDevice(keyboard);
            keyboard = null;
            InputSystem.settings.backgroundBehavior = formerBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = formerEditorInput;
            if (hadBest)
                PlayerPrefs.SetInt(BestKey, formerBest);
            else
                PlayerPrefs.DeleteKey(BestKey);
            PlayerPrefs.Save();
        }
        yield return null;
    }

    [UnityTest]
    public IEnumerator GroundOpeningFollowsRavensNestLayout()
    {
        yield return AssertReady();
        Component track = segments.parent.GetComponent("EndlessTrack");
        Assert.That(track, Is.Not.Null);
        SetSeed(track, 42);
        yield return Tap(Key.R);
        yield return Tap(Key.Enter);

        string[] expected = { "Start", "HangingSpikes", "Gap", "Rope", "Pickups", "Combo", "Straight" };
        for (int index = 0; index < expected.Length; index++)
        {
            float start = index * 24f;
            yield return Reach(start + 1f);
            Transform segment = SegmentAt(start);
            Assert.That(segment, Is.Not.Null, $"Segment missing at {start} m.");
            Assert.That(segment.name, Is.EqualTo(expected[index]), $"Unexpected segment at {start} m.");
            Assert.That(segment.Find("Ground deck"), Is.Not.Null, "The rail needs a ground deck.");
            if (index >= 1)
                yield return PassSegment(segment.name, start);
        }

        Assert.That(runner.isKinematic, Is.False);
    }

    [UnityTest]
    public IEnumerator GapMustBeJumped()
    {
        // 断轨在 48–72 米段（缺口 58–60.5），先越过 24–48 米的悬刺段再测。
        yield return StartAt(48f);
        yield return Reach(56.6f);
        yield return WaitFor(() => runner.isKinematic);
        Assert.That(FailureOfRunner(), Is.EqualTo("掉下轨道"));

        yield return Tap(Key.R);
        yield return StartAt(48f);
        yield return JumpOver(59.25f);
        yield return Reach(63.5f);
        Assert.That(runner.isKinematic, Is.False);
    }

    [UnityTest]
    public IEnumerator SpikesMustBeJumped()
    {
        yield return StartAt(120f);
        yield return JumpOver(127f);
        yield return Reach(131f);
        Assert.That(runner.isKinematic, Is.False);

        yield return Tap(Key.R);
        yield return StartAt(120f);
        yield return WaitFor(() => runner.isKinematic);
        Assert.That(FailureOfRunner(), Is.EqualTo("撞上地刺"));
    }

    [UnityTest]
    public IEnumerator DoubleJumpRaisesApexAboveSingleJump()
    {
        Component controller = runner.GetComponent("RunnerController");
        yield return StartAt(2f);
        yield return Reach(8f);
        yield return Tap(Key.Space);

        float sampleUntil = Time.time + 1.2f;
        float apex = runner.position.y;
        while (Time.time < sampleUntil)
        {
            apex = Mathf.Max(apex, runner.position.y);
            yield return new WaitForFixedUpdate();
        }
        Assert.That(apex, Is.LessThan(2.8f), $"A single jump should not reach the coin height: {apex}");

        yield return Tap(Key.R);
        yield return StartAt(2f);
        yield return Reach(8f);
        yield return Tap(Key.Space);
        yield return WaitFor(() => runner.position.y > 2.1f);
        yield return Tap(Key.Space);
        yield return WaitFor(() => runner.position.y > 3.2f);
        Assert.That(CombatValue<int>(controller, "AirJumpsRemaining"), Is.EqualTo(0));
    }

    [UnityTest]
    public IEnumerator JumpAndRopeKeepTheSkinnedFeetAttachedToTheShins()
    {
        Component view = runner.GetComponent("ModelRunnerView");
        Assert.That(view, Is.Not.Null);
        var debugState = view.GetType().GetField("DebugState");
        float previousScale = Time.timeScale;
        try
        {
            Time.timeScale = 0f;
            debugState.SetValue(view, "idle");
            yield return null;
            yield return null;
            Transform[] bones = runner.transform.Find("Model Pivot/Model").GetComponentsInChildren<Transform>();
            foreach (string side in new[] { "L", "R" })
            {
                Transform shin = Array.Find(bones, bone => bone.name == $"LowerLeg.{side}");
                Transform foot = Array.Find(bones, bone => bone.name == $"Foot.{side}");
                Assert.That(shin, Is.Not.Null);
                Assert.That(foot, Is.Not.Null);
                debugState.SetValue(view, "idle");
                yield return null;
                Vector3 neutralOffset = shin.InverseTransformPoint(foot.position);

                foreach (string pose in new[] { "jump", "jump_fall", "rope_flip", "rope_under" })
                {
                    debugState.SetValue(view, pose);
                    yield return null;
                    float separation = Vector3.Distance(shin.TransformPoint(neutralOffset), foot.position);
                    Assert.That(separation, Is.LessThan(0.015f), $"{pose}, foot {side}");
                }
            }
        }
        finally
        {
            debugState.SetValue(view, null);
            Time.timeScale = previousScale;
        }
    }

    [UnityTest]
    public IEnumerator AllCharactersSomersaultInTheRunningPlane()
    {
        const string characterKey = "RiftRail.Character";
        bool hadCharacter = PlayerPrefs.HasKey(characterKey);
        string original = PlayerPrefs.GetString(characterKey);
        Component view = runner.GetComponent("ModelRunnerView");
        Assert.That(view, Is.Not.Null);
        var debugState = view.GetType().GetField("DebugState");
        var currentCharacter = view.GetType().GetField("characterId", BindingFlags.Instance | BindingFlags.NonPublic);
        var debugProgress = view.GetType().GetField("DebugFlipProgress");
        try
        {
            foreach (string id in new[] { "lin", "ying", "lan" })
            {
                PlayerPrefs.SetString(characterKey, id);
                debugState.SetValue(view, "flip");
                debugProgress.SetValue(view, 0f);
                yield return null;
                yield return null;

                Assert.That(currentCharacter.GetValue(view), Is.EqualTo(id));
                Transform pivot = runner.transform.Find("Model Pivot");
                Transform body = Array.Find(pivot.GetComponentsInChildren<Transform>(), bone => bone.name == "Body");
                Assert.That(body, Is.Not.Null, id);
                Quaternion start = body.localRotation;
                Quaternion last = start;
                float totalRotation = 0f;
                float furthestRotation = 0f;
                for (int frame = 1; frame <= 16; frame++)
                {
                    debugProgress.SetValue(view, frame * (0.999f / 16f));
                    yield return null;
                    Quaternion rotation = body.localRotation;
                    totalRotation += Quaternion.Angle(last, rotation);
                    furthestRotation = Mathf.Max(furthestRotation, Quaternion.Angle(start, rotation));
                    last = rotation;
                }
                Assert.That(totalRotation, Is.GreaterThan(300f), id);
                Assert.That(furthestRotation, Is.GreaterThan(145f), id);
                Assert.That(Quaternion.Angle(start, last), Is.LessThan(20f), id);

                debugState.SetValue(view, "rope_under");
                yield return null;
                Vector3 alongRope = pivot.localRotation * Vector3.right;
                Assert.That(Vector3.Dot(alongRope, Vector3.right), Is.GreaterThan(0.99f), id);
                Assert.That((pivot.localRotation * Vector3.up).y, Is.LessThan(-0.99f), id);
            }
        }
        finally
        {
            debugState.SetValue(view, null);
            debugProgress.SetValue(view, 0.5f);
            if (hadCharacter)
                PlayerPrefs.SetString(characterKey, original);
            else
                PlayerPrefs.DeleteKey(characterKey);
        }
    }

    [UnityTest]
    public IEnumerator GroundedSPlaysACompleteRollForEveryCharacter()
    {
        const string characterKey = "RiftRail.Character";
        bool hadCharacter = PlayerPrefs.HasKey(characterKey);
        string original = PlayerPrefs.GetString(characterKey);
        Component controller = runner.GetComponent("RunnerController");
        var capsule = runner.GetComponent<CapsuleCollider>();
        float standingHeight = capsule.height;
        Time.timeScale = 1f;
        try
        {
            foreach (string id in new[] { "lin", "ying", "lan" })
            {
                PlayerPrefs.SetString(characterKey, id);
                yield return StartAt(3f);
                yield return WaitFor(() => CombatValue<bool>(controller, "IsGrounded"));
                yield return null;
                Transform pivot = runner.transform.Find("Model Pivot");
                Transform body = Array.Find(pivot.GetComponentsInChildren<Transform>(), bone => bone.name == "Body");
                Assert.That(body, Is.Not.Null, id);
                Quaternion start = body.localRotation;
                Quaternion last = start;
                float totalRotation = 0f;
                float furthestRotation = 0f;

                yield return Tap(Key.S);
                Assert.That(CombatValue<bool>(controller, "IsSliding"), Is.True, id);
                Assert.That(capsule.height, Is.LessThan(standingHeight), id);
                float timeout = Time.time + 1f;
                while (CombatValue<bool>(controller, "IsSliding") && Time.time < timeout)
                {
                    yield return null;
                    Quaternion rotation = body.localRotation;
                    totalRotation += Quaternion.Angle(last, rotation);
                    furthestRotation = Mathf.Max(furthestRotation, Quaternion.Angle(start, rotation));
                    last = rotation;
                }
                Assert.That(totalRotation, Is.GreaterThan(270f), id);
                Assert.That(furthestRotation, Is.GreaterThan(145f), id);
                Assert.That(CombatValue<bool>(controller, "IsSliding"), Is.False, id);
                Assert.That(capsule.height, Is.EqualTo(standingHeight).Within(0.01f), id);
                yield return Tap(Key.R);
            }
        }
        finally
        {
            if (hadCharacter)
                PlayerPrefs.SetString(characterKey, original);
            else
                PlayerPrefs.DeleteKey(characterKey);
        }
    }

    [UnityTest]
    public IEnumerator CoinArcRewardsDoubleJumpAndAddsScore()
    {
        Component boss = GetBoss();
        yield return StartAt(96f);
        yield return Reach(102f);
        yield return Tap(Key.Space);
        yield return Reach(116f);
        int singleScore = CombatValue<int>(boss, "PickupScore");

        yield return Tap(Key.R);
        yield return StartAt(96f);
        yield return Reach(104f);
        yield return Tap(Key.Space);
        yield return WaitFor(() => runner.position.y > 2.1f);
        yield return Tap(Key.Space);
        yield return Reach(116f);
        int doubleScore = CombatValue<int>(boss, "PickupScore");

        Assert.That(doubleScore, Is.GreaterThan(singleScore),
            $"The double jump should collect more coins: single={singleScore} double={doubleScore}");
        Assert.That(doubleScore, Is.GreaterThanOrEqualTo(50),
            $"The double jump should collect at least five coins: double={doubleScore}");
    }

    [UnityTest]
    public IEnumerator RopeJoinsBothRailEndsWithoutPosts()
    {
        yield return StartAt(70f);
        Transform segment = SegmentAt(72f);
        Assert.That(segment, Is.Not.Null);
        var rails = Array.FindAll(segment.GetComponentsInChildren<BoxCollider>(), collider => collider.name == "Rail");
        Array.Sort(rails, (left, right) => left.bounds.center.x.CompareTo(right.bounds.center.x));
        Assert.That(rails, Has.Length.EqualTo(2));
        Transform rope = segment.Find("Rope span");
        Assert.That(rope, Is.Not.Null);
        LineRenderer line = rope.GetComponent<LineRenderer>();
        Assert.That(line, Is.Not.Null);
        Vector3 entry = rope.TransformPoint(line.GetPosition(0));
        Vector3 exit = rope.TransformPoint(line.GetPosition(1));
        Assert.That(entry.x, Is.EqualTo(rails[0].bounds.max.x).Within(0.005f));
        Assert.That(entry.y, Is.EqualTo(rails[0].bounds.max.y).Within(0.005f));
        Assert.That(exit.x, Is.EqualTo(rails[1].bounds.min.x).Within(0.005f));
        Assert.That(exit.y, Is.EqualTo(rails[1].bounds.max.y).Within(0.005f));
        Assert.That(rope.Find("Rope post"), Is.Null);

        Component controller = runner.GetComponent("RunnerController");
        yield return Reach(entry.x + 0.6f);
        Assert.That(CombatValue<bool>(controller, "IsOnRope"), Is.True, "跑到轨端应直接接上绳索。");
    }

    [UnityTest]
    public IEnumerator RopeFlipsToTheUnderSideAndBack()
    {
        Component controller = runner.GetComponent("RunnerController");
        yield return StartAt(70f);
        yield return Reach(75.2f);
        yield return Tap(Key.Space);

        // 从上方落到绳面：自动挂到绳上侧。
        yield return WaitFor(() => CombatValue<bool>(controller, "IsOnRope") || runner.isKinematic);
        Assert.That(runner.isKinematic, Is.False, "跳上绳索不应该中断跑动。");
        Assert.That(CombatValue<bool>(controller, "IsOnRope"), Is.True,
            "从上方落到绳面应自动挂到绳上侧。");

        // 绳上障碍在 83 米，接上绳后先按 S 翻到绳下侧。
        yield return Reach(81f);
        yield return Tap(Key.S);
        yield return WaitFor(() => CombatValue<bool>(controller, "IsUnderRope"));
        Assert.That(CombatValue<bool>(controller, "IsOnRope"), Is.True);

        // 绳下障碍在 88 米，按 W 翻回绳上侧。
        yield return Reach(85.2f);
        yield return Tap(Key.W);
        yield return WaitFor(() => !CombatValue<bool>(controller, "IsUnderRope"));

        // 绳端 93 米接回箱梁。
        yield return Reach(95.2f);
        Assert.That(runner.isKinematic, Is.False, "绳端脱离后应落到箱梁上。");
        Assert.That(CombatValue<bool>(controller, "IsOnRope"), Is.False);
    }

    [UnityTest]
    public IEnumerator AllCharactersKeepFootContactThroughBothRopeSides()
    {
        const string characterKey = "RiftRail.Character";
        bool hadCharacter = PlayerPrefs.HasKey(characterKey);
        string original = PlayerPrefs.GetString(characterKey);
        Component controller = runner.GetComponent("RunnerController");
        Time.timeScale = 1f;
        try
        {
            foreach (string id in new[] { "lin", "ying", "lan" })
            {
                PlayerPrefs.SetString(characterKey, id);
                yield return StartAt(70f);
                yield return Reach(75.2f);
                yield return Tap(Key.Space);
                yield return WaitFor(() => CombatValue<bool>(controller, "IsOnRope"));
                yield return Reach(80.6f);

                Transform pivot = runner.transform.Find("Model Pivot");
                Transform[] bones = pivot.GetComponentsInChildren<Transform>();
                Transform left = Array.Find(bones, bone => bone.name == "Foot.L");
                Transform right = Array.Find(bones, bone => bone.name == "Foot.R");
                Assert.That(left, Is.Not.Null, id);
                Assert.That(right, Is.Not.Null, id);
                float surface = CombatValue<float>(controller, "RopeSurfaceY");
                for (int frame = 0; frame < 4; frame++)
                {
                    yield return null;
                    float supportY = Mathf.Min(left.position.y, right.position.y);
                    Assert.That(supportY, Is.EqualTo(surface).Within(0.015f), $"{id}, top");
                }

                yield return Tap(Key.S);
                yield return WaitFor(() => CombatValue<bool>(controller, "IsUnderRope"));
                yield return Reach(82.4f);
                Assert.That((left.position.y + right.position.y) * 0.5f,
                    Is.EqualTo(surface).Within(0.04f), $"{id}, under");
                Assert.That((pivot.rotation * Vector3.up).y, Is.LessThan(-0.94f), $"{id}, inverted");

                yield return Reach(85.2f);
                yield return Tap(Key.W);
                yield return WaitFor(() => !CombatValue<bool>(controller, "IsUnderRope"));
                yield return Reach(95.2f);
                Assert.That(CombatValue<bool>(controller, "IsOnRope"), Is.False, id);
                Assert.That(runner.isKinematic, Is.False, id);
                yield return Tap(Key.R);
            }
        }
        finally
        {
            if (hadCharacter)
                PlayerPrefs.SetString(characterKey, original);
            else
                PlayerPrefs.DeleteKey(characterKey);
        }
    }

    [UnityTest]
    public IEnumerator MenuStartButtonStartsTheRunAndResultScreenShowsTheScore()
    {
        yield return AssertReady();
        Component controller = runner.GetComponent("RunnerController");
        Assert.That(controller, Is.Not.Null);

        System.Type titleType = System.Type.GetType("RiftRail.TitleScreen, Assembly-CSharp");
        Assert.That(titleType, Is.Not.Null, "应该存在运行时的开始界面类型。");
        UnityEngine.Object title = UnityEngine.Object.FindFirstObjectByType(titleType, FindObjectsInactive.Include);
        Assert.That(title, Is.Not.Null, "开始界面应该由 HUD 在运行时创建。");

        Transform titleLayout = ((Component)title).transform.Find("Layout");
        Assert.That(titleLayout.Find("Card/Skill 0/Key/Letter").GetComponent<Text>().text, Is.EqualTo("J"));
        Assert.That(titleLayout.Find("Card/Skill 1/Key/Letter").GetComponent<Text>().text, Is.EqualTo("K"));
        Transform slot = titleLayout.Find("Slot lan");
        slot.GetComponent<Button>().onClick.Invoke();
        Assert.That(PlayerPrefs.GetString(CharacterKey), Is.EqualTo("lan"));
        Assert.That(titleLayout.Find("Card/Skill 1/Name").GetComponent<Text>().text, Is.EqualTo("护风"));
        Button start = titleLayout.Find("Start").GetComponent<Button>();
        Assert.That(start, Is.Not.Null);
        start.onClick.Invoke();
        yield return WaitFor(() => PhaseOf(controller) == "Running");
        Assert.That(PhaseOf(controller), Is.EqualTo("Running"), "点「开始奔跑」后应该进入跑图。");

        const string bestScoreKey = "RiftRail.Best.Score";
        int previousBest = PlayerPrefs.GetInt(bestScoreKey, -1);
        PlayerPrefs.SetInt(bestScoreKey, 0);
        try
        {
            yield return Reach(18f);
            MethodInfo end = controller.GetType().GetMethod("EndRun", BindingFlags.Instance | BindingFlags.NonPublic);
            end?.Invoke(controller, new object[] { System.Enum.Parse(end.GetParameters()[0].ParameterType, "Failed"), "撞上地刺" });
            yield return null;
            yield return null;

            GameObject result = GameObject.Find("Result Screen");
            Assert.That(result, Is.Not.Null, "失败后应该显示结束界面。");
            Transform summary = result.transform.Find("Layout/Summary");
            string Label(string path) => summary.Find(path).GetComponent<Text>().text;
            long score = CombatValue<long>(GetBoss(), "Score");
            Assert.That(Label("Outcome"), Is.EqualTo("撞上地刺"));
            Assert.That(Label("Score"), Is.EqualTo(score.ToString("N0")));
            Assert.That(Label("Best Score/Value"), Is.EqualTo(score.ToString("N0")));
            Assert.That(summary.Find("Record Badge").gameObject.activeSelf, Is.True);
            long breakdown = long.Parse(Label("Distance Points"), System.Globalization.NumberStyles.Number)
                + long.Parse(Label("Pickup Points"), System.Globalization.NumberStyles.Number)
                + long.Parse(Label("Guardian Points"), System.Globalization.NumberStyles.Number);
            Assert.That(breakdown, Is.EqualTo(score));

            Assert.That(Label("Progress"), Does.StartWith("守卫进度 0/"));
            string chosen = PlayerPrefs.GetString(CharacterKey);
            yield return new WaitForSecondsRealtime(0.68f);
            summary.Find("Retry").GetComponent<Button>().onClick.Invoke();
            yield return WaitFor(() => PhaseOf(controller) == "Running" && !result.activeSelf);
            Assert.That(CombatValue<int>(controller, "Distance"), Is.LessThan(5));
            Assert.That(PlayerPrefs.GetString(CharacterKey), Is.EqualTo(chosen));

            yield return new WaitForSecondsRealtime(0.68f);
            end.Invoke(controller, new object[] { System.Enum.Parse(end.GetParameters()[0].ParameterType, "Failed"), "撞上地刺" });
            yield return WaitFor(() => result.activeSelf);
            summary.Find("Restart").GetComponent<Button>().onClick.Invoke();
            yield return WaitFor(() => PhaseOf(controller) == "Ready" && !result.activeSelf);
        }
        finally
        {
            if (previousBest < 0)
                PlayerPrefs.DeleteKey(bestScoreKey);
            else
                PlayerPrefs.SetInt(bestScoreKey, previousBest);
            PlayerPrefs.Save();
        }
    }

    [UnityTest]
    public IEnumerator DartsDamageTheRunnerAndCostOneHeart()
    {
        Component controller = runner.GetComponent("RunnerController");
        SetMaxHealth(controller, 3);
        yield return Tap(Key.R);
        yield return Tap(Key.Enter);
        yield return Reach(10f);

        Component spawner = Camera.main.GetComponent("DartSpawner");
        Assert.That(spawner, Is.Not.Null, "The camera should own a dart spawner.");
        MethodInfo spawnAt = spawner.GetType().GetMethod("SpawnAt");
        Assert.That(spawnAt, Is.Not.Null);
        spawnAt.Invoke(spawner, new object[] { runner.position.y });

        yield return WaitFor(() => CombatValue<int>(controller, "Health") < 3 || runner.isKinematic);
        Assert.That(runner.isKinematic, Is.False);
        Assert.That(CombatValue<int>(controller, "Health"), Is.EqualTo(2));
    }

    [UnityTest]
    public IEnumerator BladeKillsAMobAndAddsMobScore()
    {
        Component boss = GetBoss();
        yield return StartAt(96f);
        yield return Reach(98.5f);
        yield return Tap(Key.J);
        yield return WaitFor(() => CombatValue<int>(boss, "MobScore") > 0 || runner.isKinematic);
        Assert.That(runner.isKinematic, Is.False, "The mob should not stop the run.");
        Assert.That(CombatValue<int>(boss, "MobScore"), Is.GreaterThanOrEqualTo(200));
    }

    [UnityTest]
    public IEnumerator HangingSpikesMustBeSlidUnder()
    {
        Component controller = runner.GetComponent("RunnerController");
        var capsule = runner.GetComponent<CapsuleCollider>();
        yield return StartAt(24f);
        yield return Reach(29f);
        Assert.That(GameObject.Find("Hint"), Is.Null, "Normal obstacle sections should have no floating operation hints.");
        Assert.That(GameObject.Find("Open Control Guide"), Is.Not.Null, "The optional F1 guide remains available.");
        Assert.That(GameObject.Find("Blade Card").transform.Find("Key"), Is.Null);
        Assert.That(GameObject.Find("Pulse Card").transform.Find("Key"), Is.Null);
        yield return Reach(33.6f);
        yield return Tap(Key.S);
        Assert.That(CombatValue<bool>(controller, "IsSliding"), Is.True);
        Assert.That(capsule.height, Is.LessThan(1f));
        yield return Reach(38.5f);
        Assert.That(runner.isKinematic, Is.False);
        Assert.That(CombatValue<bool>(controller, "IsSliding"), Is.False);
        Assert.That(capsule.height, Is.EqualTo(1.6f).Within(0.01f));

        yield return Tap(Key.R);
        yield return StartAt(24f);
        yield return Reach(34.4f);
        yield return WaitFor(() => runner.isKinematic);
        Assert.That(FailureOfRunner(), Is.EqualTo("撞上悬刺"));
    }

    [UnityTest]
    public IEnumerator BossAnnouncesLowSweepThenJumpClearsIt()
    {
        Component boss = GetBoss();
        yield return StartBossAt(162f);
        yield return null;
        Assert.That(CombatValue<bool>(boss, "Incoming"), Is.True);
        Text hint = GameObject.Find("Encounter Hint").GetComponent<Text>();
        Assert.That(hint.text, Does.Contain("前方"));

        yield return WaitFor(() => BossState(boss) == "Boss" || runner.isKinematic);
        Assert.That(runner.isKinematic, Is.False, $"Stopped at {runner.position} before the boss.");
        Assert.That(CombatValue<bool>(boss, "IntroActive"), Is.True);
        yield return null;
        Assert.That(hint.text, Does.Contain("低扫"));
        Assert.That(hint.text, Does.Contain("空格"));

        yield return WaitFor(() => !CombatValue<bool>(boss, "IntroActive"));
        Assert.That(CombatValue<float>(boss, "WarningRemaining"), Is.GreaterThan(1.2f));
        Assert.That(hint.text, Does.Contain("低扫"));
        Assert.That(hint.text, Does.Contain("空格"));
        Transform warning = GameObject.Find("Sweep warning").transform;
        Assert.That(warning.gameObject.activeSelf, Is.True);
        Assert.That(warning.position.x, Is.GreaterThan(runner.position.x + 1f));

        yield return WaitFor(() => CombatValue<float>(boss, "WarningRemaining") <= 0.25f);
        yield return Tap(Key.Space);
        var sweep = GameObject.Find("Sweep edge").GetComponent<LineRenderer>();
        yield return WaitFor(() => sweep.enabled && CombatValue<float>(boss, "WarningRemaining") <= 0f
            && sweep.GetPosition(0).x < runner.position.x && sweep.GetPosition(sweep.positionCount - 1).x > runner.position.x);
        Assert.That(sweep.GetPosition(0).y, Is.EqualTo(0.5f).Within(0.01f));
        yield return WaitFor(() => CombatValue<bool>(boss, "WeakPointOpen") || runner.isKinematic);
        Assert.That(runner.isKinematic, Is.False, "A timely jump should clear the low sweep.");
        Assert.That(BossState(boss), Is.EqualTo("Boss"));
        yield return null;
        Assert.That(hint.text, Does.Contain("弱点开启"));
        Transform shutter = GameObject.Find("Upper Core Shutter").transform;
        yield return WaitFor(() => shutter.localPosition.y > 0.18f);
        Assert.That(GameObject.Find("Core Crystal"), Is.Not.Null);
    }

    [UnityTest]
    public IEnumerator BossHighSweepRequiresSlide()
    {
        Component boss = GetBoss();
        yield return StartBossAt(162f);
        yield return WaitFor(() => BossState(boss) == "Boss");
        yield return DodgeSweep(boss, 0);
        yield return WaitFor(() => CombatValue<int>(boss, "Round") == 1);
        yield return WaitFor(() => CombatValue<float>(boss, "WarningRemaining") <= 0.20f);
        yield return Tap(Key.S);
        var sweep = GameObject.Find("Sweep edge").GetComponent<LineRenderer>();
        yield return WaitFor(() => sweep.enabled && CombatValue<float>(boss, "WarningRemaining") <= 0f
            && sweep.GetPosition(0).x < runner.position.x && sweep.GetPosition(sweep.positionCount - 1).x > runner.position.x);
        Assert.That(sweep.GetPosition(0).y, Is.EqualTo(1.72f).Within(0.01f));
        yield return WaitFor(() => CombatValue<bool>(boss, "WeakPointOpen") || runner.isKinematic);
        Assert.That(runner.isKinematic, Is.False, "A timely slide should clear the high sweep.");
        Assert.That(BossState(boss), Is.EqualTo("Boss"));
    }

    [UnityTest]
    public IEnumerator StandingThroughFirstLowSweepFailsTheRun()
    {
        Component boss = GetBoss();
        Component controller = runner.GetComponent("RunnerController");
        yield return Tap(Key.R);
        yield return StartAt(169f);
        yield return WaitFor(() => BossState(boss) == "Boss");
        int frozenDistance = CombatValue<int>(controller, "Distance");
        float worldX = runner.position.x;
        yield return WaitFor(() => runner.isKinematic);
        Assert.That(FailureOfRunner(), Is.EqualTo("被轨道守卫击中"));
        Assert.That(BossState(boss), Is.EqualTo("Resumed"));
        Assert.That(runner.position.x, Is.GreaterThan(worldX + 5f));
        Assert.That(CombatValue<int>(controller, "Distance"), Is.EqualTo(frozenDistance));
        Assert.That(PlayerPrefs.GetInt(BestKey), Is.EqualTo(frozenDistance));
        yield return Tap(Key.R);
        Assert.That(CombatValue<int>(controller, "Distance"), Is.Zero);
    }

    [UnityTest]
    public IEnumerator BladeWinsThreeWeakWindowsAndFlightTargetsCanBeCollected()
    {
        Component boss = GetBoss();
        yield return StartBossAt(162f);
        yield return WaitFor(() => BossState(boss) == "Boss");
        for (int round = 0; round < 3; round++)
        {
            yield return DodgeSweep(boss, round);
            yield return WaitFor(() => CombatValue<bool>(boss, "WeakPointOpen"));
            yield return Tap(Key.J);
            int damage = (round + 1) * 800;
            yield return WaitFor(() => CombatValue<int>(boss, "DamageScore") >= damage || runner.isKinematic);
            Assert.That(runner.isKinematic && BossState(boss) != "Flight", Is.False,
                $"Round {round}: damage={CombatValue<int>(boss, "DamageScore")} state={BossState(boss)} " +
                $"weak={CombatValue<bool>(boss, "WeakPointOpen")} pos={runner.position} failure={FailureOfRunner()}");
        }

        Assert.That(BossState(boss), Is.EqualTo("Flight"));
        Assert.That(CombatValue<int>(boss, "DamageScore"), Is.EqualTo(2400));
        Assert.That(CombatValue<int>(boss, "HealthScore"), Is.EqualTo(720));
        Assert.That(CombatValue<int>(boss, "KillScore"), Is.EqualTo(480));
        Assert.That(CombatValue<int>(boss, "TimeScore"), Is.InRange(40000, 47000));
        yield return WaitFor(() => GameObject.Find("Fight Countdown") == null);
        Text flightLabel = GameObject.Find("Encounter Hint").GetComponent<Text>();
        Assert.That(flightLabel.text, Is.EqualTo("奖励飞行   0/6"));
        float start = FlightOrigin();
        for (int i = 0; i < 6; i++)
        {
            var input = i % 2 == 0 ? new KeyboardState() : new KeyboardState(Key.Space);
            InputSystem.QueueStateEvent(keyboard, input);
            float pickupX = start + 6f + 5f * i;
            yield return WaitFor(() => runner.position.x > pickupX + 0.65f);
            Assert.That(CombatValue<int>(boss, "FlightScore"), Is.EqualTo(30 * (i + 1)));
        }
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return WaitFor(() => BossState(boss) == "Resumed");
        Assert.That(runner.isKinematic, Is.False);
        yield return RunPast300();
    }

    [UnityTest]
    public IEnumerator ChargedPulseShortensBossFightAndRestartClearsFlight()
    {
        Component boss = GetBoss();
        Component combat = GetCombat();
        yield return StartBossAt(96f);
        yield return Reach(112f);
        Assert.That(CombatValue<int>(combat, "Energy"), Is.EqualTo(6));

        runner.position = new Vector3(CombatValue<float>(boss, "NextBossX") - 1f, 1.02f, 0f);
        yield return WaitFor(() => BossState(boss) == "Boss");
        yield return DodgeSweep(boss, 0);
        yield return WaitFor(() => CombatValue<bool>(boss, "WeakPointOpen"));
        yield return Tap(Key.K);
        Assert.That(CombatValue<int>(boss, "DamageScore"), Is.EqualTo(1600));
        yield return Tap(Key.J);
        yield return WaitFor(() => BossState(boss) == "Flight");
        Assert.That(CombatValue<int>(boss, "TimeScore"), Is.GreaterThan(1000));

        yield return Tap(Key.R);
        yield return AssertReady();
        Assert.That(BossState(boss), Is.EqualTo("Waiting"));
        Assert.That(CombatValue<long>(boss, "Score"), Is.Zero);
        Assert.That(GameObject.Find("Flight Pickup"), Is.Null);
    }

    [UnityTest]
    public IEnumerator ShadowStrikeResetsTheBladeAndOpensASecondHit()
    {
        PlayerPrefs.SetString(CharacterKey, "ying");
        Component boss = GetBoss();
        Component combat = GetCombat();
        yield return StartBossAt(96f);
        yield return Reach(112f);
        Assert.That(CombatValue<string>(combat, "BurstName"), Is.EqualTo("影袭"));
        Assert.That(GameObject.Find("Pulse Card").transform.Find("Title").GetComponent<Text>().text, Is.EqualTo("影袭"));
        Assert.That(CombatValue<int>(combat, "Energy"), Is.EqualTo(6));

        runner.position = new Vector3(CombatValue<float>(boss, "NextBossX") - 1f, 1.02f, 0f);
        yield return WaitFor(() => BossState(boss) == "Boss");
        yield return DodgeSweep(boss, 0);
        yield return WaitFor(() => CombatValue<bool>(boss, "WeakPointOpen"));
        SetFloat(combat, "weaponReadyAt", Time.time + 4f);
        yield return Tap(Key.K);
        Assert.That(CombatValue<int>(boss, "BossHealth"), Is.EqualTo(1));
        Assert.That(CombatValue<float>(combat, "WeaponCooldown"), Is.Zero);
        yield return Tap(Key.J);
        yield return WaitFor(() => BossState(boss) == "Flight");
    }

    [UnityTest]
    public IEnumerator WindGuardDamagesTheWeakPointAndAbsorbsOneHit()
    {
        PlayerPrefs.SetString(CharacterKey, "lan");
        Component boss = GetBoss();
        Component combat = GetCombat();
        Component controller = runner.GetComponent("RunnerController");
        yield return StartBossAt(96f);
        yield return Reach(112f);
        Assert.That(CombatValue<string>(combat, "BurstName"), Is.EqualTo("护风"));
        Assert.That(GameObject.Find("Pulse Card").transform.Find("Title").GetComponent<Text>().text, Is.EqualTo("护风"));
        Assert.That(CombatValue<int>(combat, "Energy"), Is.EqualTo(6));

        runner.position = new Vector3(CombatValue<float>(boss, "NextBossX") - 1f, 1.02f, 0f);
        yield return WaitFor(() => BossState(boss) == "Boss");
        yield return DodgeSweep(boss, 0);
        yield return WaitFor(() => CombatValue<bool>(boss, "WeakPointOpen"));
        yield return Tap(Key.K);
        Assert.That(CombatValue<int>(boss, "BossHealth"), Is.EqualTo(2));
        Assert.That(CombatValue<int>(combat, "Energy"), Is.Zero);
        Assert.That(CombatValue<bool>(combat, "WindGuardActive"), Is.True);

        int health = CombatValue<int>(controller, "Health");
        Hit(controller);
        Assert.That(CombatValue<int>(controller, "Health"), Is.EqualTo(health));
        Assert.That(CombatValue<bool>(combat, "WindGuardActive"), Is.False);
        SetFloat(controller, "invulnerableUntil", 0f);
        Hit(controller);
        Assert.That(CombatValue<int>(controller, "Health"), Is.EqualTo(health - 1));
        yield return Tap(Key.R);
        Assert.That(CombatValue<bool>(combat, "WindGuardActive"), Is.False);
    }

    [UnityTest]
    public IEnumerator LinPulseClearsAnIncomingDartBeyondBladeRange()
    {
        Component combat = GetCombat();
        yield return StartAt(96f);
        yield return Reach(112f);
        Assert.That(CombatValue<string>(combat, "BurstName"), Is.EqualTo("脉冲"));
        Assert.That(GameObject.Find("Pulse Card").transform.Find("Title").GetComponent<Text>().text, Is.EqualTo("脉冲"));
        Component spawner = Camera.main.GetComponent("DartSpawner");
        spawner.GetType().GetMethod("SpawnAt").Invoke(spawner, new object[] { 1.1f });
        GameObject dart = GameObject.Find("Dart");
        Assert.That(dart, Is.Not.Null);
        yield return WaitFor(() => dart != null && dart.transform.position.x - runner.position.x < 12f);
        Assert.That(dart.transform.position.x - runner.position.x, Is.GreaterThan(8f));
        yield return Tap(Key.K);
        Assert.That(dart == null || !dart.activeSelf, Is.True);
        Assert.That(CombatValue<int>(combat, "Energy"), Is.Zero);
    }

    [UnityTest]
    public IEnumerator ControlGuidePausesBossAndBlocksGameplayUntilClosed()
    {
        Component boss = GetBoss();
        Component combat = GetCombat();
        yield return StartBossAt(162f);
        yield return WaitFor(() => BossState(boss) == "Boss" && CombatValue<float>(boss, "Remaining") < 59.8f);

        float originalScale = Time.timeScale;
        bool originalAudioPause = AudioListener.pause;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F1));
        InputSystem.Update();
        yield return null;
        var guide = GameObject.Find("Control Guide");
        Assert.That(guide, Is.Not.Null);
        Assert.That(Time.timeScale, Is.Zero);
        Assert.That(AudioListener.pause, Is.True);
        float remaining = CombatValue<float>(boss, "Remaining");
        Vector3 position = runner.position;

        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.J, Key.R, Key.Space));
        InputSystem.Update();
        yield return new WaitForSecondsRealtime(0.18f);
        Assert.That(runner.position, Is.EqualTo(position));
        Assert.That(CombatValue<float>(boss, "Remaining"), Is.EqualTo(remaining));
        Assert.That(BossState(boss), Is.EqualTo("Boss"));
        Assert.That(CombatValue<bool>(combat, "BladeActive"), Is.False);

        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
        InputSystem.Update();
        yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        InputSystem.Update();
        Assert.That(guide.activeInHierarchy, Is.False);
        Assert.That(Time.timeScale, Is.EqualTo(originalScale));
        Assert.That(AudioListener.pause, Is.EqualTo(originalAudioPause));
        yield return WaitFor(() => CombatValue<float>(boss, "Remaining") < remaining - 0.10f);
    }

    [UnityTest]
    public IEnumerator BossTimeoutKeepsNoKillScoreAndFlightStillResumes()
    {
        Component boss = GetBoss();
        yield return StartBossAt(162f);
        yield return WaitFor(() => BossState(boss) == "Boss");
        float appearedAt = Time.time;
        Assert.That(CombatValue<float>(boss, "Remaining"), Is.EqualTo(60f).Within(0.05f));
        yield return WaitFor(() => GameObject.Find("Fight Countdown")?.GetComponent<Text>().text == "01:00");
        Text countdown = GameObject.Find("Fight Countdown").GetComponent<Text>();
        Color initialColor = countdown.color;
        for (int round = 0; round < 10; round++)
            yield return DodgeSweep(boss, round);

        yield return WaitFor(() => countdown.text == "00:01");
        Assert.That(countdown.color, Is.Not.EqualTo(initialColor));
        yield return WaitFor(() => BossState(boss) == "Flight");
        Assert.That(Time.time - appearedAt, Is.EqualTo(61.4f).Within(0.15f));
        yield return WaitFor(() => !countdown.gameObject.activeInHierarchy);
        Assert.That(CombatValue<int>(boss, "DamageScore"), Is.Zero);
        Assert.That(CombatValue<int>(boss, "KillScore"), Is.Zero);
        Assert.That(CombatValue<int>(boss, "TimeScore"), Is.Zero);

        Transform shuttle = GameObject.Find("Flight Shuttle").transform;
        float startRelativeX = runner.position.x - shuttle.position.x;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D, Key.Space));
        yield return new WaitForSeconds(0.5f);
        float frontRelativeX = runner.position.x - shuttle.position.x;
        Assert.That(frontRelativeX - startRelativeX, Is.InRange(0.6f, 1.35f));
        Assert.That(runner.position.y, Is.GreaterThan(3.5f));
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.LeftArrow));
        yield return new WaitForSeconds(1f);
        float rearRelativeX = runner.position.x - shuttle.position.x;
        Assert.That(startRelativeX - rearRelativeX, Is.InRange(0.6f, 1.35f));
        Assert.That(runner.position.y, Is.LessThan(2.2f));
        yield return WaitFor(() => BossState(boss) == "Resumed");
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        Assert.That(runner.isKinematic, Is.False);
    }

    [UnityTest]
    public IEnumerator FailurePersistsBestAndRestartRebuildsOpening()
    {
        yield return null;
        yield return null;
        yield return AssertReady();
        yield return Tap(Key.Enter);
        yield return Reach(56.6f);
        yield return WaitFor(() => runner.isKinematic);
        int distance = Mathf.FloorToInt(runner.position.x - 2f);
        Assert.That(distance, Is.GreaterThan(0));
        Assert.That(PlayerPrefs.GetInt(BestKey), Is.EqualTo(distance));

        yield return Tap(Key.R);
        yield return null;
        yield return null;
        yield return AssertReady();
        yield return SceneManager.LoadSceneAsync("Arena");
        FindSceneObjects();
        yield return WaitFor(() => segments.childCount > 0);
        yield return AssertReady();
        Assert.That(PlayerPrefs.GetInt(BestKey), Is.EqualTo(distance));
    }

    [UnityTest]
    public IEnumerator RunsBeyond300MetresAndReusesGroundSegments()
    {
        Component track = segments.parent.GetComponent("EndlessTrack");
        SetSeed(track, 42);
        yield return Tap(Key.R);
        yield return Tap(Key.Enter);

        var placements = new Dictionary<int, float>();
        bool reused = false;
        for (int index = 0; index <= 6; index++)
        {
            float start = index * 24f;
            yield return Reach(start + 1f);
            Transform segment = SegmentAt(start);
            Assert.That(segment, Is.Not.Null);
            int active = 0;
            foreach (Transform instance in segments)
            {
                if (!instance.gameObject.activeSelf)
                    continue;
                active++;
                int id = instance.gameObject.GetInstanceID();
                if (placements.TryGetValue(id, out float oldX) && Mathf.Abs(instance.position.x - oldX) > 0.1f)
                    reused = true;
                placements[id] = instance.position.x;
            }
            Assert.That(active, Is.LessThanOrEqualTo(5));
            yield return PassSegment(segment.name, start);
        }

        Component boss = GetBoss();
        yield return WaitFor(() => BossState(boss) == "Boss");
        for (int round = 0; round < 10; round++)
            yield return DodgeSweep(boss, round);
        yield return WaitFor(() => BossState(boss) == "Flight");
        yield return WaitFor(() => BossState(boss) == "Resumed");
        yield return RunPast300();
        foreach (Transform instance in segments)
        {
            if (!instance.gameObject.activeSelf)
                continue;
            int id = instance.gameObject.GetInstanceID();
            if (placements.TryGetValue(id, out float oldX) && Mathf.Abs(instance.position.x - oldX) > 0.1f)
                reused = true;
            placements[id] = instance.position.x;
        }

        Assert.That(runner.linearVelocity.x, Is.EqualTo(6.5f).Within(0.1f));
        Assert.That(reused, Is.True, "The pool never reused a discarded segment.");
        Assert.That(PlayerPrefs.HasKey(BestKey), Is.False);
    }

    [UnityTest]
    public IEnumerator ThreeHitsEndTheRunAndInvulnerabilityBlocksRapidHits()
    {
        Component controller = runner.GetComponent("RunnerController");
        SetMaxHealth(controller, 3);
        yield return Tap(Key.R);
        yield return Tap(Key.Enter);
        yield return Reach(5f);

        Hit(controller);
        Assert.That(CombatValue<int>(controller, "Health"), Is.EqualTo(2));
        Hit(controller);
        Assert.That(CombatValue<int>(controller, "Health"), Is.EqualTo(2), "The hit inside the window should be ignored.");
        Assert.That(runner.isKinematic, Is.False);

        yield return WaitFor(() => !CombatValue<bool>(controller, "IsInvulnerable"));
        Hit(controller);
        Assert.That(CombatValue<int>(controller, "Health"), Is.EqualTo(1));

        yield return WaitFor(() => !CombatValue<bool>(controller, "IsInvulnerable"));
        Hit(controller);
        Assert.That(CombatValue<int>(controller, "Health"), Is.Zero);
        Assert.That(runner.isKinematic, Is.True);
    }

    [UnityTest]
    public IEnumerator PulseGateRetractsBeforeApproachAndHitsAnUnpreparedRunner()
    {
        Component track = segments.parent.GetComponent("EndlessTrack");
        SetSeed(track, 42);
        SetFloat(GetBoss(), "bossInterval", 1000f);
        yield return Tap(Key.R);
        var pick = track.GetType().GetMethod("PickKind", BindingFlags.Instance | BindingFlags.NonPublic);
        int index = 7;
        while (index < 37 && pick.Invoke(track, new object[] { index }).ToString() != "PulseGates")
            index++;
        Assert.That(index, Is.LessThan(37));
        float start = index * 24f;
        yield return StartAt(start + 1f);
        Transform section = SegmentAt(start);
        BoxCollider gate = section.Find("Spikes").GetComponent<BoxCollider>();
        Assert.That(gate.enabled, Is.False, "The gate should be retracted at first.");
        yield return WaitFor(() => gate.enabled);
        Assert.That(runner.position.x, Is.LessThan(start + 7f));
        yield return WaitFor(() => runner.isKinematic);
        Assert.That(FailureOfRunner(), Is.EqualTo("撞上升起的脉冲闸"));
    }

    [UnityTest]
    public IEnumerator BossMarathonUsesExactMilestonesAndKeepsRunningAfterNine()
    {
        Assert.That(openingBossDistance, Is.EqualTo(600f).Within(0.01f));
        Assert.That(openingBossCount, Is.EqualTo(9));
        Component boss = GetBoss();
        Component controller = runner.GetComponent("RunnerController");
        Component track = segments.parent.GetComponent("EndlessTrack");
        SetSeed(track, 42);
        SetBossCount(boss, 9);
        SetFloat(boss, "bossInterval", 600f);
        yield return Tap(Key.R);
        var pick = track.GetType().GetMethod("PickKind", BindingFlags.Instance | BindingFlags.NonPublic);
        string SegmentKind(int index) => pick.Invoke(track, new object[] { index }).ToString();
        Assert.That(SegmentKind(7), Is.EqualTo("Supplies"));
        for (int index = 8; index <= 12; index++)
            Assert.That(SegmentKind(index), Is.Not.EqualTo("Straight").And.Not.EqualTo("Supplies"));
        float origin = runner.position.x;
        float speed = CombatValue<float>(controller, "RunSpeed");
        var weakPoint = (Collider)boss.GetType().GetField("weakPoint", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(boss);
        var hit = boss.GetType().GetMethod("TryHit");
        yield return Tap(Key.Enter);

        var authoredCourses = new[]
        {
            ("索道接轨", new[] { "Rope", "DoubleHanging", "Rope", "PulseGates", "Rope" }),
            ("断轨追镖", new[] { "WideGap", "DartBattery", "DoubleHanging", "GapPickup", "DartBatteryReward" }),
            ("刃闸交替", new[] { "BladeSlalom", "PulseGates", "DoubleHanging", "SpikeSlalom", "Combo" }),
            ("飞镖索道", new[] { "DartBatteryEarly", "RopeSwitchback", "DartBattery", "WideGap", "Rope" }),
            ("脉冲断桥", new[] { "PulseGates", "GapPickup", "SpikeSlalom", "RopeSwitchback", "DoubleHanging" }),
            ("终段连环", new[] { "RopeSwitchback", "WideGap", "DartBatteryReward", "BladeSlalom", "PulseGates" }),
        };
        var corridorEnd = boss.GetType().GetProperty("PostBossClearEnd", BindingFlags.Instance | BindingFlags.NonPublic);
        var bossNames = new HashSet<string>();
        for (int cleared = 0; cleared < 9; cleared++)
        {
            Assert.That(bossNames.Add(CombatValue<string>(boss, "BossName")), Is.True);
            float gate = CombatValue<float>(boss, "NextBossX");
            float countedOrigin = CombatValue<float>(controller, "DistanceTrackOrigin");
            Assert.That(gate - countedOrigin, Is.EqualTo((cleared + 1) * 600f).Within(0.01f));
            Assert.That(CombatValue<float>(controller, "RunSpeed"), Is.EqualTo(speed + cleared * 0.5f).Within(0.01f));
            int approach = Mathf.FloorToInt((gate - 18f) / 24f);
            Assert.That(SegmentKind(approach), Is.EqualTo("Straight"));
            Assert.That(SegmentKind(approach + 2), Is.EqualTo("Straight"));
            runner.position = new Vector3(gate - 2f, 1f, 0f);
            yield return new WaitForFixedUpdate();
            Assert.That(BossState(boss), Is.EqualTo("Waiting"), $"Boss {cleared + 1} started too early");
            runner.position = new Vector3(gate, 1f, 0f);
            yield return WaitFor(() => BossState(boss) == "Boss");
            int frozenDistance = CombatValue<int>(controller, "Distance");
            long frozenScore = CombatValue<long>(boss, "DistanceScore");
            Assert.That(frozenDistance, Is.EqualTo((cleared + 1) * 600));
            runner.position += Vector3.right * 8f;
            yield return new WaitForFixedUpdate();
            Assert.That(CombatValue<int>(controller, "Distance"), Is.EqualTo(frozenDistance));
            Assert.That(CombatValue<long>(boss, "DistanceScore"), Is.EqualTo(frozenScore));
            SetFloat(boss, "introElapsed", 1.4f);
            SetFloat(boss, "elapsed", 2.2f);
            yield return WaitFor(() => CombatValue<bool>(boss, "WeakPointOpen"));
            Assert.That(hit.Invoke(boss, new object[] { weakPoint, 100 }), Is.EqualTo(true));
            Assert.That(BossState(boss), Is.EqualTo("Flight"));
            SetFloat(controller, "flightRemaining", 0.01f);
            yield return WaitFor(() => BossState(boss) != "Flight");
            Assert.That(CombatValue<int>(controller, "Distance"), Is.GreaterThan(frozenDistance));

            if (cleared >= 2 && cleared <= 7)
            {
                var (name, pieces) = authoredCourses[cleared - 2];
                int first = Mathf.CeilToInt((float)corridorEnd.GetValue(boss) / 24f) + 1;
                float entrance = first * 24f;
                float runSpeed = CombatValue<float>(controller, "RunSpeed");
                Assert.That(SegmentKind(first - 1), Is.EqualTo("Supplies"));
                runner.position = new Vector3(entrance - 1.7f * runSpeed, 1.02f, 0f);
                runner.linearVelocity = Vector3.right * runSpeed;
                yield return null;
                Assert.That(GameObject.Find("Hint"), Is.Null, "Course entrances should have no floating operation hints.");
                for (int j = 0; j < pieces.Length; j++)
                {
                    float start = entrance + j * 24f;
                    yield return Reach(start + 1f);
                    Assert.That(SegmentAt(start).name, Is.EqualTo(pieces[j]), name);
                    Assert.That(GameObject.Find("Hint"), Is.Null, name);
                    yield return PassSegment(pieces[j], start);
                }

                yield return Reach(entrance + pieces.Length * 24f);
            }

            if (cleared == 1)
            {
                // 在新障碍刚解锁的速度档位验证可通过性，并检查飞镖可用跳跃躲过。
                var remaining = new HashSet<string> { "WideGap", "DoubleHanging", "DartBattery" };
                int first = Mathf.CeilToInt((runner.position.x + 4f) / 24f);
                int end = Mathf.FloorToInt((CombatValue<float>(boss, "NextBossX") - 27f) / 24f);
                for (int index = first; index < end && remaining.Count > 0; index++)
                {
                    string kind = SegmentKind(index);
                    if (!remaining.Remove(kind))
                        continue;

                    float start = index * 24f;
                    runner.position = new Vector3(start + 1f, 1.02f, 0f);
                    runner.linearVelocity = Vector3.right * CombatValue<float>(controller, "RunSpeed");
                    yield return new WaitForFixedUpdate();
                    if (kind == "DoubleHanging")
                    {
                        yield return Reach(start + 2.5f);
                        yield return null;
                        Assert.That(GameObject.Find("Hint"), Is.Null, "Obstacles should have no floating operation hints.");
                    }
                    yield return PassSegment(kind, start, jumpPastDart: true);
                    yield return Reach(start + 23.5f);
                    Assert.That(runner.isKinematic, Is.False, $"{kind} was not traversable at unlock speed.");
                }
            }
        }

        Assert.That(BossState(boss), Is.EqualTo("Resumed"));
        Assert.That(CombatValue<bool>(boss, "HasNextBoss"), Is.False);
        Assert.That(CombatValue<float>(controller, "RunSpeed"), Is.EqualTo(speed + 4.5f).Within(0.01f));

        var challenges = new Dictionary<string, int>();
        var trapCounts = new Dictionary<string, int>();
        for (int course = 100; course < 114; course++)
        {
            int supply = 7 + course * 6;
            Assert.That(SegmentKind(supply), Is.EqualTo("Supplies"));
            for (int slot = 1; slot <= 5; slot++)
            {
                int index = supply + slot;
                string kind = SegmentKind(index);
                Assert.That(kind, Is.Not.EqualTo("Straight").And.Not.EqualTo("Supplies"));
                if (!challenges.ContainsKey(kind))
                    challenges.Add(kind, index);
            }
        }
        Assert.That(challenges.Count, Is.EqualTo(12));

        runner.position = new Vector3(origin + 9400f, 1f, 0f);
        yield return new WaitForFixedUpdate();
        Assert.That(BossState(boss), Is.EqualTo("Resumed"));
        Assert.That(runner.isKinematic, Is.False);
        var challengeSections = new List<int>(challenges.Values);
        challengeSections.Sort();
        foreach (int index in challengeSections)
        {
            float start = index * 24f;
            runner.position = new Vector3(start + 1f, 1.02f, 0f);
            runner.linearVelocity = Vector3.right * CombatValue<float>(controller, "RunSpeed");
            yield return new WaitForFixedUpdate();
            string kind = SegmentKind(index);
            if (kind == "WideGap")
            {
                BoxCollider[] rails = Array.FindAll(SegmentAt(start).GetComponentsInChildren<BoxCollider>(), box => box.name == "Rail");
                Array.Sort(rails, (a, b) => a.bounds.center.x.CompareTo(b.bounds.center.x));
                Assert.That(rails[1].bounds.min.x - rails[0].bounds.max.x, Is.EqualTo(4.2f).Within(0.01f));
            }
            Transform segment = SegmentAt(start);
            Assert.That(segment.Find("Approach marker"), Is.Not.Null);
            int trapCount;
            if (kind == "Rope" || kind == "RopeSwitchback")
            {
                Component rope = null;
                foreach (Transform child in segment.GetComponentsInChildren<Transform>())
                {
                    rope = child.GetComponent("RopeSpan");
                    if (rope != null)
                        break;
                }
                Assert.That(rope, Is.Not.Null);
                var blockers = (System.Collections.ICollection)rope.GetType()
                    .GetField("blockers", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(rope);
                trapCount = blockers.Count;
            }
            else
            {
                trapCount = Array.FindAll(segment.GetComponentsInChildren<MonoBehaviour>(),
                    behaviour => behaviour.GetType().Name is "GroundTrap" or "DartSpawner").Length;
                if (kind == "GapPickup" || kind == "WideGap")
                    trapCount++;
            }
            trapCounts.Add(kind, trapCount);
            yield return PassSegment(kind, start, jumpPastDart: kind.StartsWith("DartBattery", StringComparison.Ordinal));
            yield return Reach(start + 23.5f);
            Assert.That(runner.isKinematic, Is.False, $"{kind} was not traversable at top speed.");
        }

        for (int course = 100; course < 114; course++)
        {
            int firstChallenge = 8 + course * 6;
            int count = 0;
            for (int slot = 0; slot < 5; slot++)
                count += trapCounts[SegmentKind(firstChallenge + slot)];
            Assert.That(count, Is.InRange(10, 12), $"Course {course} had {count} obstacles");
        }

        int chainStart = 8 + 114 * 6;
        while (chainStart < 8 + 126 * 6 && SegmentKind(chainStart) != "DartBattery")
            chainStart += 6;

        Assert.That(SegmentKind(chainStart), Is.EqualTo("DartBattery"));
        runner.position = new Vector3(chainStart * 24f + 1f, 1.02f, 0f);
        yield return new WaitForFixedUpdate();
        for (int index = chainStart; index < chainStart + 5; index++)
        {
            float start = index * 24f;
            yield return Reach(start + 1f);
            yield return PassSegment(SegmentKind(index), start);
        }
        yield return Reach((chainStart + 5) * 24f);
        Assert.That(runner.isKinematic, Is.False, "A full 120 m challenge chain must be playable without a reset.");

        Hit(controller);
        Assert.That(PhaseOf(controller), Is.EqualTo("Failed"));
        yield return Tap(Key.R);
        Assert.That(CombatValue<float>(controller, "RunSpeed"), Is.EqualTo(speed).Within(0.01f));
    }

    [UnityTest]
    public IEnumerator BossSequenceQueuesASecondBossAfterTheFlight()
    {
        Component boss = GetBoss();
        SetBossCount(boss, 3);
        yield return Tap(Key.R);
        yield return StartAt(162f);
        yield return WaitFor(() => BossState(boss) == "Boss");
        Assert.That(CombatValue<int>(boss, "BossHealth"), Is.EqualTo(3));

        for (int round = 0; round < 3; round++)
        {
            yield return DodgeSweep(boss, round);
            yield return WaitFor(() => CombatValue<bool>(boss, "WeakPointOpen"));
            yield return Tap(Key.J);
            yield return WaitFor(() => CombatValue<int>(boss, "DamageScore") > 0 || runner.isKinematic);
        }

        yield return WaitFor(() => BossState(boss) == "Flight");
        int scoreAfterFirst = CombatValue<int>(boss, "DamageScore");
        yield return WaitFor(() => BossState(boss) == "Waiting");
        Assert.That(CombatValue<int>(boss, "BossIndex"), Is.EqualTo(1));
        Assert.That(CombatValue<bool>(boss, "HasNextBoss"), Is.True);

        // 把下一场的触发点挪到脚边，避免测试为了跑 90 米踩到路中间的陷阱。
        SetFloat(boss, "nextBossX", runner.position.x + 2f);
        yield return WaitFor(() => BossState(boss) == "Boss");
        Assert.That(CombatValue<int>(boss, "BossHealth"), Is.EqualTo(4));
        Assert.That(CombatValue<int>(boss, "DamageScore"), Is.EqualTo(scoreAfterFirst));
        Assert.That(CombatValue<int>(boss, "BossIndex"), Is.EqualTo(1));
    }

    [UnityTest]
    public IEnumerator BossCombosTelegraphEachBeatAndExposeWeakPointAfterBoth()
    {
        foreach (var combo in new[]
        {
            (index: 2, round: 2, start: 12.1f, name: "挑空连扫", firstLow: true, secondLow: false),
            (index: 3, round: 1, start: 6.1f, name: "坠刃连扫", firstLow: false, secondLow: true),
            (index: 4, round: 1, start: 6.1f, name: "双重震轨", firstLow: true, secondLow: true)
        })
        {
            Component boss = GetBoss();
            yield return StartBossAt(162f);
            yield return WaitFor(() => BossState(boss) == "Boss");
            boss.GetType().GetField("bossIndex", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(boss, combo.index);
            SetFloat(boss, "introElapsed", 1.4f);
            SetFloat(boss, "elapsed", combo.start);
            yield return WaitFor(() => CombatValue<int>(boss, "Round") == combo.round);
            Assert.That(CombatValue<string>(boss, "AttackName"), Is.EqualTo(combo.name));
            Assert.That(CombatValue<bool>(boss, "AttacksLow"), Is.EqualTo(combo.firstLow));

            yield return DodgeBossBeat(boss);
            yield return WaitFor(() => CombatValue<int>(boss, "AttackBeat") == 1 || runner.isKinematic);
            Assert.That(runner.isKinematic, Is.False);
            Assert.That(CombatValue<bool>(boss, "WeakPointOpen"), Is.False);
            Assert.That(CombatValue<float>(boss, "WarningRemaining"), Is.GreaterThan(0.5f));
            Assert.That(CombatValue<bool>(boss, "AttacksLow"), Is.EqualTo(combo.secondLow));
            yield return DodgeBossBeat(boss);
            yield return WaitFor(() => CombatValue<bool>(boss, "WeakPointOpen") || runner.isKinematic);
            Assert.That(runner.isKinematic, Is.False, $"{combo.name} could not be dodged.");
            Assert.That(CombatValue<bool>(boss, "WeakPointOpen"), Is.True);
        }
    }

    [UnityTest]
    public IEnumerator IgnoringTheSecondBossStrikeStillDealsDamage()
    {
        Component boss = GetBoss();
        yield return StartBossAt(162f);
        yield return WaitFor(() => BossState(boss) == "Boss");
        boss.GetType().GetField("bossIndex", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(boss, 2);
        SetFloat(boss, "introElapsed", 1.4f);
        SetFloat(boss, "elapsed", 12.1f);
        yield return WaitFor(() => CombatValue<int>(boss, "Round") == 2);
        yield return DodgeBossBeat(boss);
        yield return WaitFor(() => CombatValue<int>(boss, "AttackBeat") == 1 || runner.isKinematic);
        Assert.That(runner.isKinematic, Is.False);
        yield return WaitFor(() => runner.isKinematic);
        Assert.That(FailureOfRunner(), Is.EqualTo("被轨道守卫击中"));
        Assert.That(CombatValue<string>(boss, "FailureContext"), Does.Contain("挑空连扫 · 第 2 击"));
    }

    [UnityTest]
    [Timeout(420000)]
    [Category("Balance")]
    public IEnumerator Seed42CharacterBalanceRunRecordsEnergyAndDamage()
    {
        Component controller = runner.GetComponent("RunnerController");
        Component combat = GetCombat();
        Component boss = GetBoss();
        Component track = segments.parent.GetComponent("EndlessTrack");
        SetMaxHealth(controller, 3);
        SetBossCount(boss, 9);
        SetFloat(boss, "bossInterval", 600f);
        SetSeed(track, 42);
        Time.timeScale = 3f;

        foreach (string id in new[] { "lin", "ying", "lan" })
        {
            PlayerPrefs.SetString(CharacterKey, id);
            yield return Tap(Key.R);
            yield return Tap(Key.Enter);
            int traversed = 0;
            while (CombatValue<int>(controller, "Distance") < 1500 && !runner.isKinematic)
            {
                int nextIndex = Mathf.FloorToInt(runner.position.x / 24f);
                float start = nextIndex * 24f;
                Transform segment = SegmentAt(start);
                Assert.That(segment, Is.Not.Null);
                int priorEnergy = CombatValue<int>(combat, "Energy");
                int priorHealth = CombatValue<int>(controller, "Health");
                if (BossState(boss) == "Boss")
                {
                    for (int round = 0; round < 10; round++)
                    {
                        yield return DodgeSweep(boss, round);
                        if (round == 0 && CombatValue<int>(combat, "Energy") == 6)
                        {
                            int before = CombatValue<int>(boss, "BossHealth");
                            yield return Tap(Key.K);
                            Debug.Log($"Balance {id}: K 守卫 {CombatValue<int>(boss, "BossIndex") + 1}, 距离 {CombatValue<int>(controller, "Distance")}, 扣格 {before - CombatValue<int>(boss, "BossHealth")}");
                        }
                    }
                    yield return WaitFor(() => BossState(boss) == "Flight");
                    yield return WaitFor(() => BossState(boss) != "Flight");
                    continue;
                }

                if (runner.position.x <= start + 1.5f)
                {
                    yield return Reach(start + 1f);
                    if (segment.name.StartsWith("DartBattery", StringComparison.Ordinal) && priorEnergy == 6)
                    {
                        // 中点释放，三种技能都能触及弹体。护风额外用于下一道悬刺。
                        yield return Reach(start + 9f);
                        yield return Tap(Key.K);
                        float blade = segment.name == "DartBatteryReward" ? 21.5f : 20f;
                        if (id != "lan")
                        {
                            yield return Reach(start + blade - 2.2f);
                            yield return Tap(Key.S);
                        }
                        yield return Reach(start + blade + 2f);
                        Debug.Log($"Balance {id}: K {segment.name}, 起点 {start}, 伤害 {priorHealth - CombatValue<int>(controller, "Health")}");
                    }
                    else
                    {
                        yield return PassSegment(segment.name, start);
                    }
                    traversed++;
                }

                yield return WaitFor(() => runner.position.x >= start + 24f || BossState(boss) == "Boss" || runner.isKinematic);
                int health = CombatValue<int>(controller, "Health");
                int energy = CombatValue<int>(combat, "Energy");
                if (health < priorHealth || (priorEnergy < 6 && energy == 6))
                    Debug.Log($"Balance {id}: {segment.name} {start}, 生命 {priorHealth}→{health}, 电芯 {priorEnergy}→{energy}");
            }

            Debug.Log($"Balance {id}: 距离 {CombatValue<int>(controller, "Distance")}, 生命 {CombatValue<int>(controller, "Health")}, 余电芯 {CombatValue<int>(combat, "Energy")}, 完成小段 {traversed}");
            Assert.That(CombatValue<int>(controller, "Distance"), Is.GreaterThanOrEqualTo(1500), FailureOfRunner());
        }
    }


    [UnityTest]
    public IEnumerator Seed42DartSectionSupportsDistinctCharacterSkillUses()
    {
        Component controller = runner.GetComponent("RunnerController");
        Component combat = GetCombat();
        Component boss = GetBoss();
        Component track = segments.parent.GetComponent("EndlessTrack");
        SetMaxHealth(controller, 3);
        SetFloat(boss, "bossInterval", 10000f);
        SetSeed(track, 42);
        var pick = track.GetType().GetMethod("PickKind", BindingFlags.Instance | BindingFlags.NonPublic);
        var advance = controller.GetType().GetMethod("AdvanceSpeedTier", BindingFlags.Instance | BindingFlags.NonPublic);

        foreach (string id in new[] { "lin", "ying", "lan" })
        {
            PlayerPrefs.SetString(CharacterKey, id);
            yield return Tap(Key.R);
            yield return StartAt(96f);
            yield return Reach(112f);
            Assert.That(CombatValue<int>(combat, "Energy"), Is.EqualTo(6));
            advance.Invoke(controller, null);
            advance.Invoke(controller, null);
            if (id == "ying")
            {
                yield return Tap(Key.J);
                yield return WaitFor(() => !CombatValue<bool>(combat, "BladeActive"));
            }

            int index = 50;
            while (index < 140 && pick.Invoke(track, new object[] { index }).ToString() != "DartBattery")
                index++;
            Assert.That(index, Is.LessThan(140));
            float start = index * 24f;
            runner.position = new Vector3(start + 1f, 1.02f, 0f);
            yield return new WaitForFixedUpdate();
            yield return Reach(start + (id == "lin" ? 6.6f : 9.4f));
            Transform dart = SegmentAt(start).Find("Track dart launcher/Dart");
            Assert.That(dart, Is.Not.Null);
            if (id == "lin")
                Assert.That(dart.position.x - runner.position.x, Is.GreaterThan(8f));
            else if (id == "ying")
                Assert.That(CombatValue<float>(combat, "WeaponCooldown"), Is.Positive);

            int health = CombatValue<int>(controller, "Health");
            float castAt = runner.position.x - start;
            yield return Tap(Key.K);
            Assert.That(dart == null, Is.True);
            Assert.That(CombatValue<int>(combat, "Energy"), Is.Zero);
            if (id == "ying")
            {
                Assert.That(CombatValue<float>(combat, "WeaponCooldown"), Is.Zero);
                yield return Tap(Key.J);
            }

            yield return Reach(start + 17.8f);
            if (id != "lan")
                yield return Tap(Key.S);
            yield return Reach(start + 22.3f);
            Assert.That(CombatValue<int>(controller, "Health"), Is.EqualTo(health));
            if (id == "lan")
                Assert.That(CombatValue<bool>(combat, "WindGuardActive"), Is.False);
            Debug.Log($"Balance dart {id}: 小段 {start}, K 段内 {castAt:F1} 米, 生命 {health}→{CombatValue<int>(controller, "Health")}");
        }
    }

    [UnityTest]
    public IEnumerator FinalBossCanBeDefeatedByAllCharactersUsingPerfectDodges()
    {
        foreach (string id in new[] { "lin", "ying", "lan" })
        {
            PlayerPrefs.SetString(CharacterKey, id);
            Component boss = GetBoss();
            Component combat = GetCombat();
            yield return StartBossAt(162f);
            boss.GetType().GetField("bossIndex", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(boss, 8);
            Component controller = runner.GetComponent("RunnerController");
            var advanceSpeed = controller.GetType().GetMethod("AdvanceSpeedTier", BindingFlags.Instance | BindingFlags.NonPublic);
            for (int tier = 0; tier < 8; tier++)
                advanceSpeed.Invoke(controller, null);
            Assert.That(CombatValue<float>(controller, "RunSpeed"), Is.EqualTo(10f).Within(0.01f));
            yield return WaitFor(() => BossState(boss) == "Boss");
            Assert.That(CombatValue<int>(boss, "BossHealth"), Is.EqualTo(8));
            Assert.That(CombatValue<int>(combat, "Energy"), Is.Zero);

            for (int round = 0; round < 3; round++)
            {
                yield return DodgeSweep(boss, round);
                Assert.That(CombatValue<bool>(boss, "CounterAvailable"), Is.True, id);
                int health = CombatValue<int>(boss, "BossHealth");
                yield return WaitFor(() => CombatValue<float>(combat, "WeaponCooldown") <= 0f);
                yield return Tap(Key.J);
                yield return WaitFor(() => CombatValue<int>(boss, "BossHealth") < health);
                int after = Mathf.Max(0, health - 3);
                int bonus = Mathf.Min(2, health - 1);
                Assert.That(CombatValue<int>(boss, "BossHealth"), Is.EqualTo(after));
                Assert.That(CombatValue<bool>(boss, "CounterAvailable"), Is.False);
                yield return WaitFor(() => GameObject.Find("Counter Label") != null);
                Assert.That(GameObject.Find("Counter Label").GetComponent<Text>().text, Is.EqualTo($"反击 −{bonus}"));
                var counterFill = (RectTransform)GameObject.Find("Counter Damage").transform;
                Assert.That(counterFill.anchorMin.x, Is.EqualTo(after / 8f).Within(0.001f));
                Assert.That(counterFill.anchorMax.x, Is.EqualTo((after + bonus) / 8f).Within(0.001f));
            }

            Assert.That(BossState(boss), Is.EqualTo("Flight"));
            Assert.That(CombatValue<int>(boss, "PassedBosses"), Is.EqualTo(9));
            Assert.That(CombatValue<int>(boss, "KillScore"), Is.Positive);
        }
    }

    private IEnumerator DodgeBossBeat(Component boss)
    {
        bool low = CombatValue<bool>(boss, "AttacksLow");
        yield return WaitFor(() => CombatValue<float>(boss, "WarningRemaining") <= (low ? 0.25f : 0.18f));
        yield return Tap(low ? Key.Space : Key.S);
    }

    private IEnumerator DodgeSweep(Component boss, int round)
    {
        yield return WaitFor(() => CombatValue<int>(boss, "Round") == round);
        yield return DodgeBossBeat(boss);
        if (CombatValue<bool>(boss, "HasFollowUp"))
        {
            yield return WaitFor(() => CombatValue<int>(boss, "AttackBeat") == 1 || runner.isKinematic);
            Assert.That(runner.isKinematic, Is.False, $"Failed to dodge the first strike in round {round}.");
            yield return DodgeBossBeat(boss);
        }
        yield return WaitFor(() => CombatValue<bool>(boss, "WeakPointOpen") || runner.isKinematic);
        Assert.That(runner.isKinematic, Is.False, $"Failed to dodge round {round}.");
    }

    private IEnumerator JumpOver(float triggerX, float lead = 2.2f)
    {
        // 保持从按键到抵达障碍的反应时间，跑速越高越早起跳。
        lead *= CombatValue<float>(runner.GetComponent("RunnerController"), "RunSpeed") / 6f;
        if (runner.position.x < triggerX - lead)
            yield return Reach(triggerX - lead);
        yield return Tap(Key.Space);
        yield return WaitFor(() => runner.position.x > triggerX + 1.4f || runner.isKinematic);
        Assert.That(runner.isKinematic, Is.False,
            $"Trap at {triggerX} m was not cleared: pos={runner.position} failure={FailureOfRunner()}");
    }

    private IEnumerator PassSegment(string kind, float start, bool jumpPastDart = false)
    {
        Component controller = runner.GetComponent("RunnerController");
        switch (kind)
        {
            case "Gap":
                yield return JumpOver(start + 11.25f);
                break;
            case "GapPickup":
            case "WideGap":
                yield return JumpOver(start + 11.25f);
                yield return Reach(start + 17.8f);
                yield return Tap(Key.S);
                yield return Reach(start + 22.2f);
                break;
            case "DoubleHanging":
                yield return Reach(start + 5.1f);
                yield return Tap(Key.S);
                yield return Reach(start + 15.1f);
                yield return Tap(Key.S);
                yield return Reach(start + 21f);
                break;
            case "PulseGates":
                yield return JumpOver(start + 8f);
                yield return Reach(start + 15.6f);
                yield return Tap(Key.S);
                yield return Reach(start + 21f);
                break;
            case "DartBattery":
            case "DartBatteryEarly":
            case "DartBatteryReward":
                float launchDistance = kind == "DartBatteryEarly" ? 18f : kind == "DartBatteryReward" ? 11f : 14f;
                float bladeX = kind == "DartBatteryReward" ? 21.5f : 20f;
                yield return Reach(start + Mathf.Max(7f, 20f - launchDistance));
                Assert.That(SegmentAt(start).Find("Track dart launcher/Dart"), Is.Not.Null, "The track launcher must fire.");
                if (jumpPastDart || CombatValue<float>(GetCombat(), "WeaponCooldown") > 0f)
                {
                    float speed = CombatValue<float>(controller, "RunSpeed");
                    float intercept = 19f - launchDistance * 9f / (speed + 9f);
                    yield return JumpOver(start + intercept);
                }
                else
                {
                    yield return Tap(Key.J);
                    yield return Reach(start + 16f);
                    Assert.That(SegmentAt(start).Find("Track dart launcher/Dart"), Is.Null, "The blade should stop the dart.");
                }
                yield return Reach(start + bladeX - 2.2f);
                yield return Tap(Key.S);
                yield return Reach(start + bladeX + 2.2f);
                break;
            case "RopeSwitchback":
                yield return WaitFor(() => CombatValue<bool>(controller, "IsOnRope") || runner.isKinematic);
                yield return Reach(start + 8.35f);
                yield return Tap(Key.S);
                yield return Reach(start + 12.3f);
                yield return Tap(Key.W);
                yield return Reach(start + 15.8f);
                yield return Tap(Key.S);
                yield return Reach(start + 19.05f);
                yield return Tap(Key.W);
                yield return Reach(start + 23.4f);
                break;
            case "SpikeSlalom":
                yield return JumpOver(start + 4.5f);
                yield return Reach(start + 10.3f);
                yield return Tap(Key.S);
                yield return WaitFor(() => !CombatValue<bool>(controller, "IsSliding"));
                yield return JumpOver(start + 21f, 1.9f);
                break;
            case "BladeSlalom":
                yield return Reach(start + 2.3f);
                yield return Tap(Key.S);
                yield return WaitFor(() => !CombatValue<bool>(controller, "IsSliding"));
                yield return JumpOver(start + 13f);
                yield return Reach(start + 18.8f);
                yield return Tap(Key.S);
                yield return Reach(start + 23.2f);
                break;
            case "Combo":
                yield return JumpOver(start + 7f);
                if (runner.position.x < start + 15.4f)
                {
                    yield return Reach(start + 14.6f);
                    yield return Tap(Key.S);
                }
                yield return Reach(start + 21f);
                break;
            case "HangingSpikes":
                if (runner.position.x < start + 9.9f)
                {
                    yield return Reach(start + 9.6f);
                    yield return Tap(Key.S);
                }
                yield return Reach(start + 16f);
                break;
            case "Rope":
                yield return WaitFor(() => CombatValue<bool>(controller, "IsOnRope") || runner.isKinematic);
                yield return Reach(start + 8.35f);
                yield return Tap(Key.S);
                yield return Reach(start + 13.2f);
                yield return Tap(Key.W);
                yield return Reach(start + 23.4f);
                break;
        }
    }

    private IEnumerator RunPast300()
    {
        int index = Mathf.FloorToInt(runner.position.x / 24f);
        for (; runner.position.x < 303f; index++)
        {
            float start = index * 24f;
            yield return Reach(start + 1f);
            Transform segment = SegmentAt(start);
            Assert.That(segment, Is.Not.Null);
            yield return PassSegment(segment.name, start);
        }
    }

    private IEnumerator StartAt(float x)
    {
        yield return Tap(Key.Enter);
        yield return Reach(5f);
        runner.position = new Vector3(x, runner.position.y, 0f);
        yield return new WaitForFixedUpdate();
    }

    private IEnumerator StartBossAt(float x)
    {
        Component track = segments.parent.GetComponent("EndlessTrack");
        SetSeed(track, 42);
        yield return Tap(Key.R);
        yield return StartAt(x);
    }

    private static string PhaseOf(Component controller)
    {
        var property = controller.GetType().GetProperty("Phase");
        return property != null ? property.GetValue(controller).ToString() : string.Empty;
    }

    private static void SetMaxHealth(Component controller, int health)
    {
        FieldInfo field = controller.GetType().GetField("maxHealth", BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.That(field, Is.Not.Null);
        field.SetValue(controller, health);
    }

    private static void Hit(Component controller)
    {
        MethodInfo method = controller.GetType().GetMethod("TakeHit");
        Assert.That(method, Is.Not.Null);
        method.Invoke(controller, new object[] { "测试受击" });
    }

    private static void SetFloat(Component component, string fieldName, float value)
    {
        FieldInfo field = component.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.That(field, Is.Not.Null, $"Missing field {fieldName}");
        field.SetValue(component, value);
    }

    private static void SetBossCount(Component boss, int count)
    {
        FieldInfo field = boss.GetType().GetField("bossCount", BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.That(field, Is.Not.Null);
        field.SetValue(boss, count);
    }

    private static void SetSeed(Component track, int seed)
    {
        FieldInfo field = track.GetType().GetField("seed", BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.That(field, Is.Not.Null);
        field.SetValue(track, seed);
    }

    private Transform SegmentAt(float start)
    {
        foreach (Transform instance in segments)
            if (instance.gameObject.activeSelf && Mathf.Abs(instance.position.x - start) < 0.01f)
                return instance;
        return null;
    }

    private float FlightOrigin()
    {
        Transform targets = GameObject.Find("Flight Targets").transform;
        Assert.That(targets.childCount, Is.EqualTo(6));
        float firstX = float.PositiveInfinity;
        foreach (Transform target in targets)
            firstX = Mathf.Min(firstX, target.position.x);
        return firstX - 6f;
    }

    private Component GetBoss() => GameObject.Find("Boss Encounter").GetComponent("RailBossEncounter");

    private Component GetCombat()
    {
        Component combat = runner.GetComponent("RunnerCombat");
        Assert.That(combat, Is.Not.Null);
        return combat;
    }

    private string BossState(Component boss) => CombatValue<object>(boss, "State").ToString();

    private string FailureOfRunner() => CombatValue<string>(runner.GetComponent("RunnerController"), "Failure");

    private static T CombatValue<T>(Component component, string property) =>
        (T)component.GetType().GetProperty(property).GetValue(component);

    private void FindSceneObjects()
    {
        runner = GameObject.Find("Runner").GetComponent<Rigidbody>();
        segments = GameObject.Find("Endless Track").transform.Find("Segments");
    }

    private IEnumerator AssertReady()
    {
        // 相机回位是带阻尼的，先等它落回开始界面的取景再断言，避免因编辑器帧率抖动误报。
        Camera settleView = Camera.main;
        float waited = 0f;
        while (settleView != null && waited < 2f)
        {
            float settleReach = -settleView.transform.position.z / Mathf.Max(0.01f, settleView.transform.forward.z);
            Vector3 settlePoint = settleView.transform.position + settleView.transform.forward * settleReach;
            if (settlePoint.x <= 0f)
                break;
            waited += Time.unscaledDeltaTime;
            yield return null;
        }

        Assert.That(runner.isKinematic, Is.True);
        Assert.That(runner.position.x, Is.EqualTo(2f).Within(0.01f));
        Assert.That(runner.position.y, Is.GreaterThan(0.95f));
        Camera view = Camera.main;
        float reach = -view.transform.position.z / Mathf.Max(0.01f, view.transform.forward.z);
        Vector3 lookAt = view.transform.position + view.transform.forward * reach;
        Assert.That(lookAt.x, Is.EqualTo(-1f).Within(0.2f));
        Assert.That(lookAt.z, Is.EqualTo(0f).Within(0.05f));
        var opening = new Dictionary<int, string>();
        foreach (Transform item in segments)
            if (item.gameObject.activeSelf)
                opening[Mathf.RoundToInt(item.position.x)] = item.name;
        Assert.That(opening.Count, Is.EqualTo(3));
        Assert.That(opening[0], Is.EqualTo("Start"));
        Assert.That(opening[24], Is.EqualTo("HangingSpikes"));
        Assert.That(opening[48], Is.EqualTo("Gap"));
    }

    private IEnumerator Reach(float x)
    {
        yield return WaitFor(() => runner.position.x >= x || runner.isKinematic);
        Assert.That(runner.isKinematic, Is.False, $"Stopped at {runner.position} before {x} m.");
    }

    private IEnumerator TapDownThenUp()
    {
        // Queue S first, then W, without a physics step in between. That arms
        // the fast-fall and requests the catch before the next FixedUpdate can
        // drop the runner through the rope.
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S));
        InputSystem.Update();
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S, Key.W));
        InputSystem.Update();
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        InputSystem.Update();
        yield return new WaitForFixedUpdate();
        yield return null;
    }

    private IEnumerator Tap(Key key)
    {
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
        InputSystem.Update();
        yield return null;
        yield return new WaitForFixedUpdate();
        yield return null;
        Assert.That(keyboard[key].isPressed, Is.True);
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        InputSystem.Update();
        yield return null;
        yield return null;
    }

    private static IEnumerator WaitFor(Func<bool> condition,
        [System.Runtime.CompilerServices.CallerMemberName] string caller = "",
        [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
    {
        float timeout = Time.realtimeSinceStartup + 10f;
        while (!condition())
        {
            Assert.That(Time.realtimeSinceStartup, Is.LessThan(timeout),
                $"Run stopped progressing in {caller} at line {line}.");
            yield return new WaitForFixedUpdate();
        }
    }
}
