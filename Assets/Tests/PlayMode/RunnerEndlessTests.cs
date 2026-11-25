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
        Assert.That(Application.CanStreamedLevelBeLoaded("RunnerEndless"), Is.True,
            "Add RunnerEndless to the build scene list.");
        hadBest = PlayerPrefs.HasKey(BestKey);
        formerBest = PlayerPrefs.GetInt(BestKey);
        PlayerPrefs.DeleteKey(BestKey);
        formerBackground = InputSystem.settings.backgroundBehavior;
        formerEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode =
            InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        keyboard = InputSystem.AddDevice<Keyboard>();
        yield return SceneManager.LoadSceneAsync("RunnerEndless");
        FindSceneObjects();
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
    public IEnumerator RunsBeyond300MetresWithoutSkillsAndReusesSegments()
    {
        Assert.That(SceneUtility.GetScenePathByBuildIndex(0), Does.EndWith("/RunnerEndless.unity"));
        Component track = segments.parent.GetComponent("EndlessTrack");
        Assert.That(track, Is.Not.Null);
        FieldInfo seed = track.GetType().GetField("seed", BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.That(seed, Is.Not.Null);
        seed.SetValue(track, 42);
        yield return Tap(Key.Enter);
        yield return Tap(Key.R);
        yield return Tap(Key.Enter);

        var placements = new Dictionary<int, float>();
        bool reused = false;
        var combinations = new HashSet<string>();
        string previous = null;
        for (int index = 0; index <= 6; index++)
        {
            float start = index * 24f;
            yield return Reach(start + 1f);
            Transform segment = null;
            int active = 0;
            foreach (Transform instance in segments)
            {
                if (!instance.gameObject.activeSelf)
                    continue;
                active++;
                float x = instance.position.x;
                int id = instance.gameObject.GetInstanceID();
                if (placements.TryGetValue(id, out float oldX) && Mathf.Abs(x - oldX) > 0.1f)
                    reused = true;
                placements[id] = x;
                if (Mathf.Abs(x - start) < 0.01f)
                    segment = instance;
            }
            Assert.That(segment, Is.Not.Null, $"Segment not found at {start} m.");
            Assert.That(active, Is.LessThanOrEqualTo(5));

            string kind = segment.name;
            Assert.That(kind, Is.Not.EqualTo(previous));
            previous = kind;
            if (index < 3)
                Assert.That(kind, Is.EqualTo(new[] { "Gap", "UpperBarrier", "LowerBarrier" }[index]));

            if (kind == "LowBarrier")
            {
                yield return Reach(start + 10.2f);
                yield return Tap(Key.S);
                yield return Reach(start + 14.5f);
            }
            if (kind == "DroneSolo" && runner.position.y > 0f)
            {
                yield return Reach(start + 12f);
                yield return Tap(Key.LeftShift);
            }
            if (kind == "DronePair")
            {
                if (runner.position.y > 0f)
                {
                    yield return Reach(start + 10f);
                    yield return Tap(Key.LeftShift);
                }
                yield return Reach(start + 14.25f);
                yield return Tap(Key.LeftShift);
            }
            bool combo = kind.StartsWith("Gap") && kind.EndsWith("Barrier");
            Assert.That(combo, Is.EqualTo(index >= 6 && index % 2 == 0));
            bool dangerOnTop = kind.Contains("Upper");
            if (combo)
            {
                combinations.Add(kind);
                // Approach each combination on its dangerous side to exercise the jump-to-flip transition.
                if ((runner.position.y > 0f) != dangerOnTop)
                {
                    yield return Reach(start + 2f);
                    yield return Tap(Key.LeftShift);
                }
                Assert.That(runner.position.y > 0f, Is.EqualTo(dangerOnTop));
            }

            if (kind.StartsWith("Gap"))
            {
                float gapStart = start + (combo ? 7f : 10f);
                yield return Reach(gapStart - 1.35f);
                yield return Tap(Key.Space);
                yield return Reach(gapStart + 3.55f);
            }
            if (kind.EndsWith("Barrier") && (runner.position.y > 0f) == dangerOnTop)
            {
                yield return Reach(start + (combo ? 12.5f : 8.5f));
                yield return Tap(Key.LeftShift);
            }
        }

        Component boss = GetBoss();
        yield return WaitFor(() => BossState(boss) == "Boss");
        for (int round = 0; round < 3; round++)
            yield return DodgeSweep(boss, round);

        yield return WaitFor(() =>
        {
            int active = 0;
            foreach (Transform instance in segments)
            {
                if (!instance.gameObject.activeSelf)
                    continue;
                active++;
                int id = instance.gameObject.GetInstanceID();
                float x = instance.position.x;
                if (placements.TryGetValue(id, out float oldX) && Mathf.Abs(x - oldX) > 0.1f)
                    reused = true;
                placements[id] = x;
            }
            Assert.That(active, Is.LessThanOrEqualTo(5));
            return BossState(boss) == "Flight";
        });
        yield return WaitFor(() => BossState(boss) == "Resumed");
        yield return RunPast300();
        Assert.That(runner.linearVelocity.x, Is.EqualTo(6f).Within(0.1f));
        Assert.That(reused, Is.True, "No discarded track instance was placed again.");
        Assert.That(PlayerPrefs.HasKey(BestKey), Is.False);
        Assert.That(combinations.Count, Is.EqualTo(1));
        for (int attempt = 0; attempt < 3; attempt++)
        {
            yield return Tap(Key.R);
            AssertReady();
            Assert.That(PlayerPrefs.HasKey(BestKey), Is.False, "Restarting committed an unfinished run.");
            yield return Tap(Key.Enter);
            yield return Reach(5f);
        }
    }

    [UnityTest]
    public IEnumerator FailurePersistsBestAndRestartRebuildsOpening()
    {
        AssertReady();
        yield return Tap(Key.Enter);
        yield return WaitFor(() => runner.isKinematic);
        int distance = Mathf.FloorToInt(runner.position.x - 2f);
        Assert.That(distance, Is.GreaterThan(0));
        Assert.That(PlayerPrefs.GetInt(BestKey), Is.EqualTo(distance));
        yield return Tap(Key.R);
        AssertReady();
        yield return SceneManager.LoadSceneAsync("RunnerEndless");
        FindSceneObjects();
        yield return WaitFor(() => segments.childCount > 0);
        AssertReady();
        Assert.That(PlayerPrefs.GetInt(BestKey), Is.EqualTo(distance));

        Component track = segments.parent.GetComponent("EndlessTrack");
        Assert.That(track.GetType().GetProperty("BestDistance").GetValue(track), Is.EqualTo(distance));

        int higherBest = distance + 50;
        PlayerPrefs.SetInt(BestKey, higherBest);
        yield return SceneManager.LoadSceneAsync("RunnerEndless");
        FindSceneObjects();
        yield return WaitFor(() => segments.childCount > 0);
        yield return Tap(Key.Enter);
        yield return WaitFor(() => runner.isKinematic);
        Assert.That(PlayerPrefs.GetInt(BestKey), Is.EqualTo(higherBest));
    }

    [UnityTest]
    public IEnumerator ShiftWorksAcrossJoinedRailsButNotAtGapEdges()
    {
        yield return Tap(Key.Enter);
        yield return Reach(5f);
        yield return ShiftAt(24f);
        Assert.That(runner.position.y, Is.LessThan(0f), "Shift was rejected at a continuous rail seam.");

        yield return Tap(Key.R);
        yield return Tap(Key.Enter);
        yield return Reach(5f);
        yield return ShiftAt(10f);
        Assert.That(runner.position.y, Is.GreaterThan(0f), "Shift worked at an exposed gap edge.");
    }

    [UnityTest]
    public IEnumerator SlidePassesLowBarrierAndRestoresHeight()
    {
        Component controller = runner.GetComponent("RunnerController");
        var capsule = runner.GetComponent<CapsuleCollider>();
        yield return StartAt(96f);
        yield return Reach(106.2f);
        yield return Tap(Key.S);
        Assert.That(CombatValue<bool>(controller, "IsSliding"), Is.True);
        Assert.That(capsule.height, Is.LessThan(1f));
        yield return Reach(112f);
        Assert.That(runner.isKinematic, Is.False, "The low barrier should be cleared by a slide.");
        Assert.That(CombatValue<bool>(controller, "IsSliding"), Is.False);
        Assert.That(capsule.height, Is.EqualTo(1.6f).Within(0.01f));
    }

    [UnityTest]
    public IEnumerator StandingIntoLowBarrierFailsTheRun()
    {
        Component controller = runner.GetComponent("RunnerController");
        yield return StartAt(96f);
        yield return Reach(104.5f);
        yield return WaitFor(() => runner.isKinematic);
        Assert.That(CombatValue<string>(controller, "Failure"), Is.EqualTo("撞上低杆"));
    }

    [UnityTest]
    public IEnumerator BladeReturnsOnItsLaunchSideAndResetClearsCooldown()
    {
        Component combat = GetCombat();
        yield return StartAt(122f);
        yield return Reach(128f);
        Collider upper = DroneAt(133f);
        Collider lower = DroneAt(137f);
        yield return Tap(Key.J);
        Assert.That(CombatValue<float>(combat, "WeaponCooldown"), Is.GreaterThan(3f));
        yield return Tap(Key.LeftShift);
        yield return Reach(131.5f);
        Assert.That(upper.enabled, Is.False);
        Assert.That(lower.enabled, Is.True);
        Assert.That(CombatValue<bool>(combat, "BladeActive"), Is.True);
        float prior = CombatValue<float>(combat, "WeaponCooldown");
        yield return Tap(Key.J);
        Assert.That(CombatValue<float>(combat, "WeaponCooldown"), Is.LessThan(prior));

        yield return Tap(Key.R);
        AssertReady();
        Assert.That(CombatValue<float>(combat, "WeaponCooldown"), Is.Zero);
        Assert.That(CombatValue<int>(combat, "Energy"), Is.Zero);
        Assert.That(CombatValue<bool>(combat, "BladeActive"), Is.False);

        yield return StartAt(122f);
        yield return Reach(126f);
        upper = DroneAt(133f);
        lower = DroneAt(137f);
        Assert.That(upper.enabled && lower.enabled, Is.True);
        yield return Tap(Key.LeftShift);
        yield return Reach(129f);
        yield return Tap(Key.Space);
        yield return Tap(Key.J);
        yield return Reach(134f);
        Assert.That(lower.enabled, Is.False);
        Assert.That(upper.enabled, Is.True);
        Assert.That(runner.linearVelocity.x, Is.EqualTo(6f).Within(0.1f));
    }

    [UnityTest]
    public IEnumerator BladeTravelsEightMetresAndRechargesDuringTheRun()
    {
        Component combat = GetCombat();
        yield return StartAt(73f);
        yield return Reach(78f);
        float castX = runner.position.x;
        yield return Tap(Key.J);
        Transform blade = GameObject.Find("Magnetic Blade").transform;
        float furthest = blade.position.x;
        while (CombatValue<bool>(combat, "BladeActive"))
        {
            furthest = Mathf.Max(furthest, blade.position.x);
            yield return null;
        }
        Assert.That(furthest - castX, Is.InRange(7.6f, 9.1f), "Blade range must be measured from launch.");

        if (DroneAt(87.5f).enabled)
            yield return Tap(Key.LeftShift);
        yield return WaitFor(() => CombatValue<float>(combat, "WeaponCooldown") == 0f);
        Assert.That(runner.position.x - castX, Is.InRange(23f, 25f), "Expected a four-second cooldown at 6 m/s.");
        Assert.That(runner.isKinematic, Is.False);
        yield return Tap(Key.J);
        Assert.That(CombatValue<bool>(combat, "BladeActive"), Is.True);
    }

    [UnityTest]
    public IEnumerator SixCellsChargePulseAndClearTwoLanes()
    {
        Component combat = GetCombat();
        yield return StartAt(73f);
        yield return Reach(82f);
        Assert.That(CombatValue<int>(combat, "Energy"), Is.EqualTo(3));
        yield return Tap(Key.K);
        Assert.That(CombatValue<int>(combat, "Energy"), Is.EqualTo(3));
        Assert.That(DroneAt(87.5f).enabled, Is.True);
        yield return Tap(Key.LeftShift);
        yield return Reach(89f);

        runner.position = new Vector3(121f, runner.position.y, 0f);
        yield return Reach(129.5f);
        Assert.That(CombatValue<int>(combat, "Energy"), Is.EqualTo(6));
        Collider upper = DroneAt(133f);
        Collider lower = DroneAt(137f);
        var behind = UnityEngine.Object.Instantiate(upper.gameObject, new Vector3(127f, 1f, 0f), Quaternion.identity);
        var beyond = UnityEngine.Object.Instantiate(upper.gameObject, new Vector3(145f, 1f, 0f), Quaternion.identity);
        Physics.SyncTransforms();
        yield return Tap(Key.K);
        Assert.That(CombatValue<int>(combat, "Energy"), Is.Zero);
        Assert.That(upper.enabled || lower.enabled, Is.False);
        Assert.That(behind.GetComponent<Collider>().enabled && beyond.GetComponent<Collider>().enabled, Is.True);
        yield return Reach(138f);
        Assert.That(runner.linearVelocity.x, Is.EqualTo(6f).Within(0.1f));
    }

    private Component GetCombat()
    {
        Component combat = runner.GetComponent("RunnerCombat");
        Assert.That(combat, Is.Not.Null, "Wire the weapon and burst to the endless runner.");
        return combat;
    }

    private static T CombatValue<T>(Component combat, string name) =>
        (T)combat.GetType().GetProperty(name).GetValue(combat);

    private IEnumerator StartAt(float x)
    {
        yield return Tap(Key.Enter);
        yield return Reach(5f);
        runner.position = new Vector3(x, runner.position.y, 0f);
    }

    private IEnumerator StartBossAt(float x)
    {
        Component track = GameObject.Find("Endless Track").GetComponent("EndlessTrack");
        Assert.That(track, Is.Not.Null);
        FieldInfo seed = track.GetType().GetField("seed", BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.That(seed, Is.Not.Null);
        seed.SetValue(track, 42);
        yield return Tap(Key.R);
        yield return StartAt(x);
    }

    private Collider DroneAt(float x)
    {
        foreach (var collider in segments.GetComponentsInChildren<Collider>())
            if (collider.GetComponent("DroneTarget") != null && Mathf.Abs(collider.transform.position.x - x) < 0.01f)
                return collider;

        Assert.Fail($"Drone at {x} m was not found.");
        return null;
    }

    [UnityTest]
    public IEnumerator BladeCanWinAllThreeBossWindowsAndAllSixFlightTargetsCanBeCollected()
    {
        Component boss = GetBoss();
        yield return StartAt(169f);
        yield return WaitFor(() => BossState(boss) == "Boss");
        for (int round = 0; round < 3; round++)
        {
            yield return DodgeSweep(boss, round);
            yield return WaitFor(() => CombatValue<bool>(boss, "WeakPointOpen"));
            yield return Tap(Key.J);
            int damage = (round + 1) * 100;
            yield return WaitFor(() => CombatValue<int>(boss, "DamageScore") >= damage);
        }

        Assert.That(BossState(boss), Is.EqualTo("Flight"));
        Assert.That(CombatValue<int>(boss, "DamageScore"), Is.EqualTo(300));
        Assert.That(CombatValue<int>(boss, "KillScore"), Is.EqualTo(300));
        Assert.That(CombatValue<int>(boss, "TimeScore"), Is.InRange(1, 115));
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
        Assert.That(runner.position.y, Is.InRange(0.95f, 1.1f));
        AssertSafeResume(start);
        yield return RunPast300();
    }

    [UnityTest]
    public IEnumerator ChargedPulseShortensBossFightAndRestartClearsFlight()
    {
        Component boss = GetBoss();
        Component combat = GetCombat();
        yield return StartAt(73f);
        yield return Reach(82f);
        yield return Tap(Key.LeftShift);
        yield return Reach(89f);
        runner.position = new Vector3(121f, runner.position.y, 0f);
        yield return Reach(129.5f);
        Assert.That(CombatValue<int>(combat, "Energy"), Is.EqualTo(6));
        runner.position = new Vector3(169f, runner.position.y, 0f);
        yield return WaitFor(() => BossState(boss) == "Boss");
        yield return DodgeSweep(boss, 0);
        yield return WaitFor(() => CombatValue<bool>(boss, "WeakPointOpen"));
        yield return Tap(Key.K);
        Assert.That(CombatValue<int>(boss, "DamageScore"), Is.EqualTo(200));
        yield return Tap(Key.J);
        yield return WaitFor(() => BossState(boss) == "Flight");
        Assert.That(CombatValue<int>(boss, "TimeScore"), Is.GreaterThan(300));
        yield return Tap(Key.R);
        AssertReady();
        Assert.That(BossState(boss), Is.EqualTo("Waiting"));
        Assert.That(CombatValue<int>(boss, "Score"), Is.Zero);
        Assert.That(GameObject.Find("Flight Pickup"), Is.Null);
    }

    [UnityTest]
    public IEnumerator BossTimeoutKeepsDamagePointsAndAHitEndsTheRun()
    {
        Component boss = GetBoss();
        yield return StartAt(169f);
        yield return WaitFor(() => BossState(boss) == "Boss");
        yield return Tap(Key.R);
        AssertReady();
        Assert.That(BossState(boss), Is.EqualTo("Waiting"));
        Assert.That(GameObject.Find("Rail Guardian"), Is.Null);

        yield return StartAt(169f);
        yield return WaitFor(() => BossState(boss) == "Boss");
        yield return WaitFor(() => runner.isKinematic);
        Assert.That(GameObject.Find("Flight Shuttle"), Is.Null);
        yield return Tap(Key.R);

        yield return StartAt(169f);
        yield return WaitFor(() => BossState(boss) == "Boss");
        for (int round = 0; round < 3; round++)
        {
            yield return DodgeSweep(boss, round);
            if (round == 0)
            {
                yield return WaitFor(() => CombatValue<bool>(boss, "WeakPointOpen"));
                yield return Tap(Key.J);
                yield return WaitFor(() => CombatValue<int>(boss, "DamageScore") == 100);
            }
        }
        yield return WaitFor(() => BossState(boss) == "Flight");
        Assert.That(CombatValue<int>(boss, "DamageScore"), Is.EqualTo(100));
        Assert.That(CombatValue<int>(boss, "KillScore"), Is.Zero);
        Assert.That(CombatValue<int>(boss, "TimeScore"), Is.Zero);
        float start = FlightOrigin();
        yield return WaitFor(() => BossState(boss) == "Resumed");
        AssertSafeResume(start);
        yield return RunPast300();
    }

    [UnityTest]
    public IEnumerator FirstBossAnnouncesApproachThenGivesTimeToReadAndShift()
    {
        Component boss = GetBoss();
        yield return StartBossAt(162f);
        yield return null;

        Assert.That(CombatValue<bool>(boss, "Incoming"), Is.True);
        var panel = GameObject.Find("Encounter Status");
        Assert.That(panel, Is.Not.Null, "The approach banner should be visible before the boss.");
        Assert.That(panel.activeSelf, Is.True);
        Text hint = GameObject.Find("Encounter Hint").GetComponent<Text>();
        Assert.That(hint.text, Does.Contain("前方"));

        yield return WaitFor(() => BossState(boss) == "Boss" || runner.isKinematic);
        Assert.That(runner.isKinematic, Is.False,
            $"The runner stopped at {runner.position} before reaching the boss.");
        Assert.That(CombatValue<bool>(boss, "IntroActive"), Is.True);
        yield return null;
        Assert.That(hint.text, Does.Contain("上方轨道"));
        Assert.That(hint.text, Does.Contain("按 Shift 向下"));

        float introStarted = Time.time;
        yield return WaitFor(() => !CombatValue<bool>(boss, "IntroActive"));
        Assert.That(Time.time - introStarted, Is.GreaterThan(1.1f),
            "The first sweep must wait for the intro to finish.");
        yield return null;

        Assert.That(CombatValue<float>(boss, "WarningRemaining"), Is.GreaterThan(1.5f));
        Assert.That(CombatValue<float>(boss, "WarningRemaining"), Is.LessThanOrEqualTo(1.8f));
        Transform warning = GameObject.Find("Sweep warning").transform;
        Assert.That(warning.gameObject.activeSelf, Is.True);
        Assert.That(warning.position.x, Is.GreaterThan(runner.position.x + 1f),
            "The sweep line should be ahead of the runner, not hidden underneath.");
        Assert.That(hint.text, Does.Contain("上方横扫"));
        Assert.That(hint.text, Does.Contain("按 Shift 向下"));

        if (runner.position.y > 0f)
            yield return Tap(Key.LeftShift);
        yield return WaitFor(() => runner.position.y < 0f);
        yield return WaitFor(() => CombatValue<bool>(boss, "WeakPointOpen"));
        yield return null;
        Assert.That(runner.isKinematic, Is.False, "The player should survive the first sweep after shifting.");
        Assert.That(BossState(boss), Is.EqualTo("Boss"));
        Assert.That(hint.text, Does.Contain("弱点开启"));
    }

    [UnityTest]
    public IEnumerator BossIntroTellsAnAlreadySafePlayerToHold()
    {
        Component boss = GetBoss();
        yield return StartBossAt(162f);
        yield return WaitFor(() => BossState(boss) == "Boss");
        Assert.That(CombatValue<bool>(boss, "IntroActive"), Is.True);
        Assert.That(runner.position.y, Is.GreaterThan(0f));

        yield return Tap(Key.LeftShift);
        yield return WaitFor(() => runner.position.y < 0f);
        yield return null;

        Text hint = GameObject.Find("Encounter Hint").GetComponent<Text>();
        Assert.That(hint.text, Does.Contain("上方轨道"));
        Assert.That(hint.text, Does.Contain("保持位置"));
        Assert.That(hint.text, Does.Not.Contain("按 Shift 向下"));
    }

    [UnityTest]
    public IEnumerator StayingOnTheFirstSweptRailStillFailsTheRun()
    {
        Component boss = GetBoss();
        yield return StartAt(169f);
        yield return WaitFor(() => BossState(boss) == "Boss");
        Assert.That(runner.position.y, Is.GreaterThan(0f),
            "The first sweep is the upper rail; this test must start there.");
        yield return WaitFor(() => runner.isKinematic);

        Component controller = runner.GetComponent("RunnerController");
        Assert.That(controller, Is.Not.Null);
        Assert.That(CombatValue<string>(controller, "Failure"), Is.EqualTo("被轨道守卫击中"));
        Assert.That(BossState(boss), Is.EqualTo("Resumed"));
    }

    private static float FlightOrigin()
    {
        Transform targets = GameObject.Find("Flight Targets").transform;
        Assert.That(targets.childCount, Is.EqualTo(6));
        float firstX = float.PositiveInfinity;
        foreach (Transform target in targets)
            firstX = Mathf.Min(firstX, target.position.x);
        return firstX - 6f;
    }

    private void AssertSafeResume(float flightStart)
    {
        float landingX = flightStart + 36f;
        Assert.That(runner.position.x, Is.EqualTo(landingX).Within(0.36f));
        float boundary = Mathf.Ceil((landingX + 6f) / 24f) * 24f;
        Transform firstNormal = null;
        foreach (Transform segment in segments)
        {
            if (!segment.gameObject.activeSelf)
                continue;
            float x = segment.position.x;
            if (x + 24f > landingX && x < boundary)
                Assert.That(segment.name, Is.EqualTo("Straight"));
            if (Mathf.Abs(x - boundary) < 0.01f)
                firstNormal = segment;
        }
        Assert.That(firstNormal, Is.Not.Null);
        Assert.That(firstNormal.name, Is.Not.EqualTo("Straight"));
    }

    private Component GetBoss()
    {
        Component boss = GameObject.Find("Boss Encounter")?.GetComponent("RailBossEncounter");
        Assert.That(boss, Is.Not.Null, "Wire the rail guardian and bonus flight into RunnerEndless.");
        return boss;
    }

    private string BossState(Component boss) => CombatValue<object>(boss, "State").ToString();

    private IEnumerator DodgeSweep(Component boss, int round)
    {
        yield return WaitFor(() => CombatValue<int>(boss, "Round") == round);
        bool dangerUpper = round % 2 == 0;
        if ((runner.position.y > 0f) == dangerUpper)
            yield return Tap(Key.LeftShift);
    }

    private IEnumerator RunPast300()
    {
        int index = Mathf.FloorToInt(runner.position.x / 24f);
        for (; runner.position.x < 303f; index++)
        {
            float start = index * 24f;
            yield return Reach(start + 1f);
            Transform segment = null;
            foreach (Transform candidate in segments)
                if (candidate.gameObject.activeSelf && Mathf.Abs(candidate.position.x - start) < 0.01f)
                    segment = candidate;
            Assert.That(segment, Is.Not.Null);
            yield return PassSegment(segment.name, start);
        }
    }

    private IEnumerator PassSegment(string kind, float start)
    {
        if (kind == "LowBarrier")
        {
            yield return Reach(start + 10.2f);
            yield return Tap(Key.S);
            yield return Reach(start + 14.5f);
        }
        if (kind == "DroneSolo" && runner.position.y > 0f)
        {
            yield return Reach(start + 12f);
            yield return Tap(Key.LeftShift);
        }
        if (kind == "DronePair")
        {
            if (runner.position.y > 0f)
            {
                yield return Reach(start + 10f);
                yield return Tap(Key.LeftShift);
            }
            yield return Reach(start + 14.25f);
            yield return Tap(Key.LeftShift);
        }
        bool combo = kind.StartsWith("Gap") && kind.EndsWith("Barrier");
        if (kind.StartsWith("Gap"))
        {
            float gapStart = start + (combo ? 7f : 10f);
            yield return Reach(gapStart - 1.35f);
            yield return Tap(Key.Space);
            yield return Reach(gapStart + 3.55f);
        }
        if (kind.EndsWith("Barrier") && (runner.position.y > 0f) == kind.Contains("Upper"))
        {
            yield return Reach(start + (combo ? 12.5f : 8.5f));
            yield return Tap(Key.LeftShift);
        }
    }

    private IEnumerator ShiftAt(float x)
    {
        float runningTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        runner.position = new Vector3(x, 1.004f, 0f);
        runner.linearVelocity = new Vector3(6f, 0f, 0f);
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.LeftShift));
        yield return null;
        yield return null;
        Assert.That(keyboard.leftShiftKey.isPressed, Is.True);
        Time.timeScale = runningTimeScale;
        yield return new WaitForFixedUpdate();
        yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;
        yield return null;
    }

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
        Assert.That(Camera.main.transform.position.x, Is.EqualTo(5.5f).Within(0.2f));
        var opening = new Dictionary<int, string>();
        foreach (Transform item in segments)
            if (item.gameObject.activeSelf)
                opening[Mathf.RoundToInt(item.position.x)] = item.name;
        Assert.That(opening.Count, Is.EqualTo(3));
        Assert.That(opening[0], Is.EqualTo("Gap"));
        Assert.That(opening[24], Is.EqualTo("UpperBarrier"));
        Assert.That(opening[48], Is.EqualTo("LowerBarrier"));
    }

    private IEnumerator Reach(float x)
    {
        yield return WaitFor(() => runner.position.x >= x || runner.isKinematic);
        Assert.That(runner.isKinematic, Is.False, $"Stopped at {runner.position} before {x} m.");
    }

    private IEnumerator Tap(Key key)
    {
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
        yield return null;
        yield return new WaitForFixedUpdate();
        yield return null;
        Assert.That(keyboard[key].isPressed, Is.True);
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;
        yield return null;
    }

    private static IEnumerator WaitFor(Func<bool> condition,
        [System.Runtime.CompilerServices.CallerMemberName] string caller = "",
        [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
    {
        float timeout = Time.realtimeSinceStartup + 8f;
        while (!condition())
        {
            Assert.That(Time.realtimeSinceStartup, Is.LessThan(timeout),
                $"Run stopped progressing in {caller} at line {line}.");
            yield return new WaitForFixedUpdate();
        }
    }
}
