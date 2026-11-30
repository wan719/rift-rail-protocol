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
        AssertReady();
        Component track = segments.parent.GetComponent("EndlessTrack");
        Assert.That(track, Is.Not.Null);
        SetSeed(track, 42);
        yield return Tap(Key.R);
        yield return Tap(Key.Enter);

        string[] expected = { "Straight", "Gap", "Spikes", "Rope", "HangingSpikes", "CoinLine", "Straight" };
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
        yield return Tap(Key.Enter);
        yield return Reach(32.6f);
        yield return WaitFor(() => runner.isKinematic);
        Assert.That(FailureOfRunner(), Is.EqualTo("掉下轨道"));

        yield return Tap(Key.R);
        yield return Tap(Key.Enter);
        yield return JumpOver(35.25f);
        yield return Reach(39f);
        Assert.That(runner.isKinematic, Is.False);
    }

    [UnityTest]
    public IEnumerator SpikesMustBeJumped()
    {
        yield return StartAt(48f);
        yield return JumpOver(60f);
        yield return Reach(65f);
        Assert.That(runner.isKinematic, Is.False);

        yield return Tap(Key.R);
        yield return StartAt(48f);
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
        yield return StartAt(112f);
        yield return Reach(118f);

        yield return Reach(123f);
        yield return Tap(Key.Space);
        yield return Reach(140f);
        int singleScore = CombatValue<int>(boss, "PickupScore");

        yield return Tap(Key.R);
        yield return StartAt(112f);
        yield return Reach(123f);
        yield return Tap(Key.Space);
        yield return WaitFor(() => runner.position.y > 2.1f);
        yield return Tap(Key.Space);
        yield return Reach(140f);
        int doubleScore = CombatValue<int>(boss, "PickupScore");

        Assert.That(doubleScore, Is.GreaterThan(singleScore),
            $"The double jump should collect more coins: single={singleScore} double={doubleScore}");
        Assert.That(doubleScore, Is.GreaterThanOrEqualTo(50),
            $"The double jump should collect at least five coins: double={doubleScore}");
    }

    [UnityTest]
    public IEnumerator RopeCatchesTheRunnerMidAirAndCarriesItOverSpikes()
    {
        Component controller = runner.GetComponent("RunnerController");
        yield return StartAt(72f);
        yield return Reach(76f);
        yield return Tap(Key.Space);

        // As in NMD3, jumping into the cable attaches it; no extra key needed.
        yield return WaitFor(() => CombatValue<bool>(controller, "IsOnRope") || runner.isKinematic);
        Assert.That(runner.isKinematic, Is.False, "The rope grab should not stop the run.");
        Assert.That(CombatValue<bool>(controller, "IsOnRope"), Is.True,
            "Jumping into the rope should attach automatically.");
        Assert.That(runner.position.y, Is.GreaterThan(2.2f));

        yield return Reach(84.5f);
        Assert.That(runner.isKinematic, Is.False, "The rope should carry the runner over the spikes.");
        yield return Reach(88f);
        yield return Tap(Key.S);
        yield return WaitFor(() => !CombatValue<bool>(controller, "IsOnRope"));
        yield return Reach(94f);
        Assert.That(runner.isKinematic, Is.False, "Dropping from the rope should land on the ground.");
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
        yield return StartAt(121f);
        yield return Reach(123f);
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
        yield return StartAt(96f);
        yield return Reach(105.6f);
        yield return Tap(Key.S);
        Assert.That(CombatValue<bool>(controller, "IsSliding"), Is.True);
        Assert.That(capsule.height, Is.LessThan(1f));
        yield return Reach(111.5f);
        Assert.That(runner.isKinematic, Is.False);
        Assert.That(CombatValue<bool>(controller, "IsSliding"), Is.False);
        Assert.That(capsule.height, Is.EqualTo(1.6f).Within(0.01f));

        yield return Tap(Key.R);
        yield return StartAt(96f);
        yield return Reach(106.4f);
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
        yield return StartAt(121f);
        yield return Reach(135.5f);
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
        AssertReady();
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
        AssertReady();
        yield return Tap(Key.Enter);
        yield return Reach(32.6f);
        yield return WaitFor(() => runner.isKinematic);
        int distance = Mathf.FloorToInt(runner.position.x - 2f);
        Assert.That(distance, Is.GreaterThan(0));
        Assert.That(PlayerPrefs.GetInt(BestKey), Is.EqualTo(distance));

        yield return Tap(Key.R);
        AssertReady();
        yield return SceneManager.LoadSceneAsync("Arena");
        FindSceneObjects();
        yield return WaitFor(() => segments.childCount > 0);
        AssertReady();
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
        switch (kind)
        {
            case "Gap":
                yield return JumpOver(start + 11.25f);
                break;
            case "Spikes":
                yield return JumpOver(start + 12f);
                break;
            case "Rope":
                yield return JumpOver(start + 12f);
                break;
            case "HangingSpikes":
                if (runner.position.x < start + 10.2f)
                {
                    yield return Reach(start + 9.6f);
                    yield return Tap(Key.S);
                }
                yield return Reach(start + 14f);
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

    private void AssertReady()
    {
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
        Assert.That(opening[0], Is.EqualTo("Straight"));
        Assert.That(opening[24], Is.EqualTo("Gap"));
        Assert.That(opening[48], Is.EqualTo("Spikes"));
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