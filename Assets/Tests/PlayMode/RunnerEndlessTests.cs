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
    public IEnumerator RunsBeyond250MetresAndReusesSegments()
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
        for (int index = 0; index <= 10; index++)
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

        yield return Reach(255f);
        Assert.That(runner.linearVelocity.x, Is.EqualTo(6f).Within(0.1f));
        Assert.That(reused, Is.True, "No discarded track instance was placed again.");
        Assert.That(PlayerPrefs.HasKey(BestKey), Is.False);
        Assert.That(combinations, Is.EquivalentTo(new[] { "GapUpperBarrier", "GapLowerBarrier" }));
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

    private Collider DroneAt(float x)
    {
        foreach (var collider in segments.GetComponentsInChildren<Collider>())
            if (collider.GetComponent("DroneTarget") != null && Mathf.Abs(collider.transform.position.x - x) < 0.01f)
                return collider;

        Assert.Fail($"Drone at {x} m was not found.");
        return null;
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

    private static IEnumerator WaitFor(Func<bool> condition)
    {
        float timeout = Time.realtimeSinceStartup + 8f;
        while (!condition())
        {
            Assert.That(Time.realtimeSinceStartup, Is.LessThan(timeout), "Run stopped progressing.");
            yield return new WaitForFixedUpdate();
        }
    }
}
