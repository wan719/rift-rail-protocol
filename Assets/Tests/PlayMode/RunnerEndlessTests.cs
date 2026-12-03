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
    private const string BestKey = "RiftRail.Endless.BestDistance";
    private Keyboard keyboard;
    private Rigidbody runner;
    private Transform segments;
    private float formerTimeScale;
    private InputSettings.BackgroundBehavior formerBackground;
    private InputSettings.EditorInputBehaviorInPlayMode formerEditorInput;
    private bool hadBest;
    private int formerBest;

    [UnitySetUp]
    public IEnumerator LoadEndlessScene()
    {
        formerTimeScale = Time.timeScale;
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
        // 老测试都按「一局一个 Boss」写，这里统一压成 1；序列测试再自己调回 3。
        SetBossCount(GetBoss(), 1);
        SetMaxHealth(runner.GetComponent("RunnerController"), 1);
        yield return WaitFor(() => segments.childCount > 0);
        Time.timeScale = 2f;
    }

    [UnityTearDown]
    public IEnumerator RestoreSettings()
    {
        Time.timeScale = formerTimeScale;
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
    public IEnumerator RopeFlipsToTheUnderSideAndBack()
    {
        Component controller = runner.GetComponent("RunnerController");
        yield return StartAt(70f);
        yield return Reach(72.2f);
        yield return Tap(Key.Space);

        // 从上方落到绳面：自动挂到绳上侧。
        yield return WaitFor(() => CombatValue<bool>(controller, "IsOnRope") || runner.isKinematic);
        Assert.That(runner.isKinematic, Is.False, "跳上绳索不应该中断跑动。");
        Assert.That(CombatValue<bool>(controller, "IsOnRope"), Is.True,
            "从上方落到绳面应自动挂到绳上侧。");

        // 绳上障碍在 82 米，先按 S 翻到绳下侧。
        yield return Reach(78f);
        yield return Tap(Key.S);
        yield return WaitFor(() => CombatValue<bool>(controller, "IsUnderRope"));
        Assert.That(CombatValue<bool>(controller, "IsOnRope"), Is.True);

        // 绳下障碍在 88 米，按 W 翻回绳上侧。
        yield return Reach(85.2f);
        yield return Tap(Key.W);
        yield return WaitFor(() => !CombatValue<bool>(controller, "IsUnderRope"));

        // 绳端 94 米自动脱离，落到 93 米起的箱梁上。
        yield return Reach(95.2f);
        Assert.That(runner.isKinematic, Is.False, "绳端脱离后应落到箱梁上。");
        Assert.That(CombatValue<bool>(controller, "IsOnRope"), Is.False);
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

        MethodInfo begin = titleType.GetMethod("Begin", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.That(begin, Is.Not.Null);
        begin.Invoke(title, null);
        yield return WaitFor(() => PhaseOf(controller) == "Running");
        Assert.That(PhaseOf(controller), Is.EqualTo("Running"), "点「开始奔跑」后应该进入跑图。");

        yield return Reach(18f);
        MethodInfo end = controller.GetType().GetMethod("EndRun", BindingFlags.Instance | BindingFlags.NonPublic);
        end?.Invoke(controller, new object[] { System.Enum.Parse(end.GetParameters()[0].ParameterType, "Failed"), "撞上地刺" });
        yield return null;
        yield return null;

        System.Type resultType = System.Type.GetType("RiftRail.ResultScreen, Assembly-CSharp");
        UnityEngine.Object result = UnityEngine.Object.FindFirstObjectByType(resultType, FindObjectsInactive.Include);
        Assert.That(result, Is.Not.Null, "结束界面应该由 HUD 在运行时创建。");
        var resultBehaviour = result as Behaviour;
        Assert.That(resultBehaviour != null && resultBehaviour.isActiveAndEnabled, Is.True, "失败后应该显示结束界面。");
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
        yield return WaitFor(() => CombatValue<bool>(boss, "WeakPointOpen") || runner.isKinematic);
        Assert.That(runner.isKinematic, Is.False, "A timely jump should clear the low sweep.");
        Assert.That(BossState(boss), Is.EqualTo("Boss"));
        yield return null;
        Assert.That(hint.text, Does.Contain("弱点开启"));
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
        yield return WaitFor(() => CombatValue<bool>(boss, "WeakPointOpen") || runner.isKinematic);
        Assert.That(runner.isKinematic, Is.False, "A timely slide should clear the high sweep.");
        Assert.That(BossState(boss), Is.EqualTo("Boss"));
    }

    [UnityTest]
    public IEnumerator StandingThroughFirstLowSweepFailsTheRun()
    {
        Component boss = GetBoss();
        yield return StartAt(169f);
        yield return WaitFor(() => BossState(boss) == "Boss");
        yield return WaitFor(() => runner.isKinematic);
        Assert.That(FailureOfRunner(), Is.EqualTo("被轨道守卫击中"));
        Assert.That(BossState(boss), Is.EqualTo("Resumed"));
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
        Assert.That(CombatValue<int>(boss, "TimeScore"), Is.InRange(1000, 13000));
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
        yield return StartAt(96f);
        yield return Reach(112f);
        Assert.That(CombatValue<int>(combat, "Energy"), Is.EqualTo(6));

        runner.position = new Vector3(169f, runner.position.y, 0f);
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
    public IEnumerator BossTimeoutKeepsNoKillScoreAndFlightStillResumes()
    {
        Component boss = GetBoss();
        yield return StartBossAt(162f);
        yield return WaitFor(() => BossState(boss) == "Boss");
        for (int round = 0; round < 3; round++)
            yield return DodgeSweep(boss, round);

        yield return WaitFor(() => BossState(boss) == "Flight");
        Assert.That(CombatValue<int>(boss, "DamageScore"), Is.Zero);
        Assert.That(CombatValue<int>(boss, "KillScore"), Is.Zero);
        Assert.That(CombatValue<int>(boss, "TimeScore"), Is.Zero);
        yield return WaitFor(() => BossState(boss) == "Resumed");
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
        for (int round = 0; round < 3; round++)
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

        Assert.That(runner.linearVelocity.x, Is.EqualTo(6f).Within(0.1f));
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

    private IEnumerator DodgeSweep(Component boss, int round)
    {
        yield return WaitFor(() => CombatValue<int>(boss, "Round") == round);
        float threshold = CombatValue<bool>(boss, "AttacksLow") ? 0.25f : 0.18f;
        yield return WaitFor(() => CombatValue<float>(boss, "WarningRemaining") <= threshold);
        yield return Tap(CombatValue<bool>(boss, "AttacksLow") ? Key.Space : Key.S);
        yield return WaitFor(() => CombatValue<bool>(boss, "WeakPointOpen") || runner.isKinematic);
        Assert.That(runner.isKinematic, Is.False, $"Failed to dodge round {round}.");
    }

    private IEnumerator JumpOver(float triggerX, float lead = 2.2f)
    {
        if (runner.position.x < triggerX - lead)
            yield return Reach(triggerX - lead);
        yield return Tap(Key.Space);
        yield return WaitFor(() => runner.position.x > triggerX + 1.4f || runner.isKinematic);
        Assert.That(runner.isKinematic, Is.False,
            $"Trap at {triggerX} m was not cleared: pos={runner.position} failure={FailureOfRunner()}");
    }

    private IEnumerator PassSegment(string kind, float start)
    {
        Component controller = runner.GetComponent("RunnerController");
        switch (kind)
        {
            case "Gap":
            case "GapPickup":
                yield return JumpOver(start + 11.25f);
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
                yield return Reach(start + 1.5f);
                yield return Tap(Key.Space);
                yield return WaitFor(() => CombatValue<bool>(controller, "IsOnRope") || runner.isKinematic);
                yield return Reach(start + 7.1f);
                yield return Tap(Key.S);
                yield return Reach(start + 12.4f);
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