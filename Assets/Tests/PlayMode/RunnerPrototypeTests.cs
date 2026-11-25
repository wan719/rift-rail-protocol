using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class RunnerPrototypeTests
{
    private Keyboard keyboard;
    private Rigidbody runner;
    private float previousTimeScale;
    private InputSettings.BackgroundBehavior previousBackgroundBehavior;
    private InputSettings.EditorInputBehaviorInPlayMode previousEditorInputBehavior;

    [UnitySetUp]
    public IEnumerator LoadPrototype()
    {
        previousTimeScale = Time.timeScale;
        Assert.That(Application.CanStreamedLevelBeLoaded("RunnerPrototype"), Is.True,
            "Add the playable RunnerPrototype scene to the build scene list.");
        previousBackgroundBehavior = InputSystem.settings.backgroundBehavior;
        previousEditorInputBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode =
            InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        keyboard = InputSystem.AddDevice<Keyboard>();
        yield return SceneManager.LoadSceneAsync("RunnerPrototype");
        runner = GameObject.Find("Runner")?.GetComponent<Rigidbody>();
        Assert.That(runner, Is.Not.Null, "The scene needs a 3D runner.");
        Time.timeScale = 2f;
    }

    [UnityTearDown]
    public IEnumerator RestoreInput()
    {
        Time.timeScale = previousTimeScale;
        if (keyboard != null)
        {
            InputSystem.RemoveDevice(keyboard);
            keyboard = null;
            InputSystem.settings.backgroundBehavior = previousBackgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = previousEditorInputBehavior;
        }
        yield return null;
    }

    [UnityTest]
    public IEnumerator CompleteBothJumpsAndFlips()
    {
        AssertReady();
        yield return Tap(Key.Enter);
        yield return WaitFor(() => runner.position.x >= 8f, "Runner did not auto-run.");
        Assert.That(runner.linearVelocity.x, Is.EqualTo(6f).Within(0.1f));

        yield return WaitFor(() => runner.position.x >= 22.65f, "First jump approach.");
        yield return Tap(Key.Space);
        yield return WaitFor(() => runner.position.y > 1.40f, "First jump did not rise.");
        yield return Tap(Key.LeftShift);
        Assert.That(runner.position.y, Is.GreaterThan(0f), "Airborne Shift flipped the runner.");

        yield return WaitFor(() => runner.position.x >= 31f, "First gap was not cleared.");
        yield return Tap(Key.LeftShift);
        Assert.That(runner.position.y, Is.LessThan(-0.95f));
        Assert.That(runner.linearVelocity.x, Is.EqualTo(6f).Within(0.1f));

        yield return WaitFor(() => runner.position.x >= 32f, "Underside jump approach.");
        yield return Tap(Key.Space);
        yield return WaitFor(() => runner.position.y < -1.40f, "The underside jump did not move away from the rail.");

        yield return WaitFor(() => runner.position.x >= 36.55f, "Upper obstacle approach.");
        yield return Tap(Key.LeftShift);
        Assert.That(runner.position.y, Is.LessThan(-0.95f), "Flipped into the upper obstacle.");

        yield return WaitFor(() => runner.position.x >= 42f, "Upper obstacle was not cleared.");
        yield return Tap(Key.RightShift);
        Assert.That(runner.position.y, Is.GreaterThan(0.95f));
        yield return WaitFor(() => runner.position.x >= 56.65f, "Lower obstacle was not cleared.");
        yield return Tap(Key.Space);
        yield return WaitFor(() => runner.isKinematic, "Finish did not stop the run.");
        Assert.That(runner.position.x, Is.GreaterThan(77f), "The runner stopped before the finish.");
        Assert.That(runner.position.z, Is.EqualTo(0f).Within(0.001f));
        Assert.That(Camera.main.transform.position.x, Is.GreaterThan(runner.position.x));
        yield return Tap(Key.R);
        AssertReady();
    }

    [UnityTest]
    public IEnumerator MissingTheGapStopsRunAndThreeRestartsResetIt()
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            AssertReady();
            yield return Tap(Key.Enter);
            yield return WaitFor(() => runner.position.x >= 24.7f, "Gap approach.");
            yield return Tap(Key.LeftShift);
            Assert.That(runner.position.y, Is.GreaterThan(0f), "Shift flipped across an open gap.");
            yield return WaitFor(() => runner.isKinematic, "Falling through a gap did not stop the run.");
            Assert.That(runner.position.x, Is.InRange(24f, 27f));
            yield return Tap(Key.R);
        }
        AssertReady();
    }

    [UnityTest]
    public IEnumerator HittingUpperObstacleStopsRun()
    {
        yield return Tap(Key.Enter);
        yield return WaitFor(() => runner.position.x >= 22.65f, "First jump approach.");
        yield return Tap(Key.Space);
        yield return WaitFor(() => runner.isKinematic, "The obstacle did not stop the run.");
        Assert.That(runner.position.x, Is.InRange(35.5f, 36.5f));
    }

    [UnityTest]
    public IEnumerator ShiftWhileDescendingRequiresRailContact()
    {
        yield return Tap(Key.Enter);
        yield return WaitFor(() => runner.position.x >= 8f, "Runner did not start.");
        float runningTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        runner.position = new Vector3(runner.position.x, 1.075f, 0f);
        runner.linearVelocity = new Vector3(6f, -0.10f, 0f);
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.LeftShift));
        yield return null;
        yield return null;
        Assert.That(keyboard.leftShiftKey.isPressed, Is.True);
        Time.timeScale = runningTimeScale;
        yield return new WaitForFixedUpdate();
        yield return null;
        Assert.That(runner.position.y, Is.GreaterThan(0f), "Flipped before reaching the rail.");
    }

    private void AssertReady()
    {
        Assert.That(runner.isKinematic, Is.True);
        Assert.That(runner.position.x, Is.EqualTo(2f).Within(0.01f));
        Assert.That(runner.position.y, Is.GreaterThan(0.95f));
        var visuals = runner.transform.Find("Visuals");
        Assert.That(visuals, Is.Not.Null);
        Assert.That(Vector3.Dot(visuals.up, Vector3.up), Is.GreaterThan(0.99f));
    }

    private IEnumerator Tap(Key key)
    {
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
        yield return null;
        yield return new WaitForFixedUpdate();
        yield return null;
        Assert.That(keyboard[key].isPressed, Is.True, $"The simulated {key} did not reach the Input System.");
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;
        yield return null;
    }

    private static IEnumerator WaitFor(Func<bool> condition, string message)
    {
        var deadline = Time.realtimeSinceStartup + 12f;
        while (!condition())
        {
            Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), message);
            yield return new WaitForFixedUpdate();
        }
    }
}
