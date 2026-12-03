using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace RiftRail.EditorTools
{
    /// <summary>
    /// 验收截图工具（仅编辑器）：轮询 Temp/arena-shot.cmd，进入 Play Mode 后把跑者放到指定世界 X，
    /// 冻结时间，用主相机按指定分辨率渲染一张 PNG 到 output/shots。
    /// 命令：play / stop / shot &lt;名字&gt; &lt;世界X&gt; [宽 高]。
    /// </summary>
    [InitializeOnLoad]
    public static class ArenaShotDriver
    {
        private const string CommandFile = "Temp/arena-shot.cmd";
        private const string StatusFile = "Temp/arena-shot.status";
        private const string ScenePath = "Assets/Scenes/Arena.unity";

        private static double nextPoll;
        private static IEnumerator routine;
        private static bool savedRunInBackground;

        // 域重载（进出 Play Mode / 编译）会清掉静态字段，用 SessionState 记住已处理的命令，避免同一条命令跑两遍。
        private static string lastCommand
        {
            get => SessionState.GetString("ArenaShot.LastCommand", string.Empty);
            set => SessionState.SetString("ArenaShot.LastCommand", value);
        }

        static ArenaShotDriver()
        {
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            if (routine != null)
            {
                bool more = true;
                try
                {
                    more = routine.MoveNext();
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                    WriteStatus("error " + exception.Message);
                    more = false;
                }

                if (!more)
                {
                    routine = null;
                    Application.runInBackground = savedRunInBackground;
                }
                return;
            }

            if (EditorApplication.timeSinceStartup < nextPoll)
                return;
            nextPoll = EditorApplication.timeSinceStartup + 0.15;

            string path = Path.GetFullPath(CommandFile);
            if (!File.Exists(path))
                return;

            string command;
            try
            {
                command = File.ReadAllText(path).Trim();
            }
            catch (IOException)
            {
                // 文件正在被写入，下一帧再读，别让异常打断 update 循环。
                return;
            }

            if (command.Length == 0 || string.Equals(command, lastCommand, StringComparison.Ordinal))
                return;

            lastCommand = command;

            // 编辑器失焦时 Play Mode 会被暂停；截图/录像期间强制后台运行。
            savedRunInBackground = Application.runInBackground;
            Application.runInBackground = true;
            routine = Execute(command);
        }

        private static IEnumerator Execute(string command)
        {
            string[] parts = command.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            switch (parts[0])
            {
                case "play":
                    return Play();
                case "stop":
                    return Stop();
                case "shot":
                    return Shot(parts);
                case "probe":
                    return Probe(parts);
                case "slide":
                    return Slide(parts);
                case "clip":
                    return Clip(parts);
                case "rope":
                    return RopeCheck(parts);
                case "ropeclip":
                    return RopeClip(parts);
                case "restart":
                    return RestartDuringSlide(parts);
                case "menustart":
                    return MenuStart(parts);
                case "titleshot":
                    return MenuShot(parts, false);
                case "resultshot":
                    return MenuShot(parts, true);
                case "flightshot":
                    return FlightShot(parts);
                case "skillshot":
                    return SkillShot(parts);
                case "hurt":
                    return Hurt(parts);
                case "bossshot":
                    return BossShot(parts);
                case "test":
                    if (parts.Length > 1)
                        ArenaTestRunner.Request(parts[1]);
                    WriteStatus("test requested " + (parts.Length > 1 ? parts[1] : "?"));
                    return null;
                case "info":
                    return Info();
                default:
                    WriteStatus("error unknown command " + parts[0]);
                    return null;
            }
        }

        private static IEnumerator Play()
        {
            if (!EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorSceneManager.OpenScene(ScenePath);
                EditorApplication.EnterPlaymode();
            }

            while (!EditorApplication.isPlaying)
                yield return null;

            for (int i = 0; i < 20; i++)
                yield return null;

            WriteStatus("playing");
        }

        private static IEnumerator Stop()
        {
            if (EditorApplication.isPlaying)
                EditorApplication.ExitPlaymode();
            WriteStatus("stopped");
            yield break;
        }

        private static IEnumerator Shot(string[] parts)
        {
            if (!EditorApplication.isPlaying)
            {
                WriteStatus("error not playing");
                yield break;
            }

            string name = parts.Length > 1 ? parts[1] : "shot";
            float targetX = parts.Length > 2 ? Parse(parts[2], 26.75f) : 26.75f;
            int width = parts.Length > 3 ? Mathf.RoundToInt(Parse(parts[3], 1672f)) : 1672;
            int height = parts.Length > 4 ? Mathf.RoundToInt(Parse(parts[4], 941f)) : 941;

            Time.timeScale = 1f;

            RunnerController runner = UnityEngine.Object.FindFirstObjectByType<RunnerController>();
            RunnerCamera camera = UnityEngine.Object.FindFirstObjectByType<RunnerCamera>();
            if (runner == null || camera == null)
            {
                WriteStatus("error missing runner or camera");
                yield break;
            }

            // 上一张图之后跑者可能已经掉进缺口，先回炉再开跑。
            // 先回炉重置赛道，再挪到目标位置，避免向后传送时脚下没有生成路段。
            MethodInfo resetRun = typeof(RunnerController).GetMethod("ResetRun", BindingFlags.Instance | BindingFlags.NonPublic);
            resetRun?.Invoke(runner, null);
            yield return null;
            runner.ForceStart();

            Rigidbody body = runner.GetComponent<Rigidbody>();
            float standY = 0.2f + runner.GetComponent<CapsuleCollider>().height * 0.5f;

            // 先把跑者挪过去，让 EndlessTrack 把这一段路面生成出来。
            for (int i = 0; i < 8; i++)
            {
                body.position = new Vector3(targetX, standY, 0f);
                body.linearVelocity = Vector3.zero;
                yield return null;
            }

            body.position = new Vector3(targetX, standY, 0f);
            body.linearVelocity = Vector3.zero;
            runner.transform.SetPositionAndRotation(new Vector3(targetX, standY, 0f), runner.transform.rotation);
            Time.timeScale = 0f;

            // 相机每帧都会重算自己的位置，截图时先停掉组件，再按同一套取景公式摆位，避免和 LateUpdate 抢。
            var view = camera.GetComponent<Camera>();
            float ahead = ReadLookAhead(camera);
            camera.enabled = false;
            PlaceCamera(view, targetX + ahead);
            yield return null;
            yield return null;

            string relative = "output/shots/" + name + ".png";
            string absolute = Path.GetFullPath(relative);
            Directory.CreateDirectory(Path.GetDirectoryName(absolute));
            Capture(view, width, height, absolute);
            camera.enabled = true;

            float footY = runner.transform.position.y - runner.GetComponent<CapsuleCollider>().height * 0.5f;
            WriteStatus(string.Format(CultureInfo.InvariantCulture,
                "done {0} x={1:F3} footY={2:F3} surfaceY=0.200 focus={3:F3}",
                relative, runner.transform.position.x, footY, targetX + 3.5f));
            Time.timeScale = 1f;
        }

        /// <summary>把跑者、相机取景和当前路段的位置写进状态文件，截图对不上时用来看真实数值。</summary>
        private static IEnumerator Info()
        {
            if (!EditorApplication.isPlaying)
            {
                WriteStatus("error not playing");
                yield break;
            }

            RunnerCamera camera = UnityEngine.Object.FindFirstObjectByType<RunnerCamera>();
            RunnerController runner = UnityEngine.Object.FindFirstObjectByType<RunnerController>();
            EndlessTrack track = UnityEngine.Object.FindFirstObjectByType<EndlessTrack>();
            Camera view = camera != null ? camera.GetComponent<Camera>() : null;
            FieldInfo focusField = typeof(RunnerCamera).GetField("focusX", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo segmentsField = typeof(EndlessTrack).GetField("segments", BindingFlags.Instance | BindingFlags.NonPublic);

            var report = new System.Text.StringBuilder();
            report.AppendFormat(CultureInfo.InvariantCulture,
                "info ts={0:F2} runner={1:F3} phase={2} focus={3:F3} ortho={4:F2} camX={5:F3}",
                Time.timeScale,
                runner != null ? runner.transform.position.x : float.NaN,
                runner != null ? runner.Phase.ToString() : "none",
                camera != null && focusField != null ? (float)focusField.GetValue(camera) : float.NaN,
                view != null ? view.orthographicSize : -1f,
                view != null ? view.transform.position.x : float.NaN);

            Transform segments = segmentsField != null ? segmentsField.GetValue(track) as Transform : null;
            if (segments != null)
            {
                foreach (Transform child in segments)
                    report.AppendFormat(CultureInfo.InvariantCulture, " [{0}@{1:F1}]", child.name, child.localPosition.x);
            }

            WriteStatus(report.ToString());
            yield break;
        }

        /// <summary>沿世界 X 向下打射线，验证断口两侧的可站立边界与画面上的梁体断口是否一致。</summary>
        private static IEnumerator Probe(string[] parts)
        {
            if (!EditorApplication.isPlaying)
            {
                WriteStatus("error not playing");
                yield break;
            }

            var report = new System.Text.StringBuilder("probe");
            for (int i = 1; i < parts.Length; i++)
            {
                float x = Parse(parts[i], float.NaN);
                bool hit = Physics.Raycast(new Vector3(x, 4f, 0f), Vector3.down, out RaycastHit info,
                    8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                report.AppendFormat(CultureInfo.InvariantCulture, " {0:F2}={1:F3}", x, hit ? info.point.y : float.NaN);
            }

            WriteStatus(report.ToString());
            yield break;
        }

        /// <summary>验收滑铲：把跑者放到指定 X，强制进入滑铲，停在某个阶段后按同一取景出图。</summary>
        private static IEnumerator Slide(string[] parts)
        {
            if (!EditorApplication.isPlaying)
            {
                WriteStatus("error not playing");
                yield break;
            }

            string name = parts.Length > 1 ? parts[1] : "slide";
            float x = parts.Length > 2 ? Parse(parts[2], 26.75f) : 26.75f;
            string phase = parts.Length > 3 ? parts[3] : "hold";
            int width = 1672;
            int height = 941;

            Time.timeScale = 1f;

            RunnerController runner = UnityEngine.Object.FindFirstObjectByType<RunnerController>();
            RunnerCamera camera = UnityEngine.Object.FindFirstObjectByType<RunnerCamera>();
            if (runner == null || camera == null)
            {
                WriteStatus("error missing runner or camera");
                yield break;
            }

            if (runner.Phase == RunnerController.RunPhase.Failed || runner.Phase == RunnerController.RunPhase.Complete)
            {
                MethodInfo reset = typeof(RunnerController).GetMethod("ResetRun", BindingFlags.Instance | BindingFlags.NonPublic);
                reset?.Invoke(runner, null);
            }

            if (runner.Phase != RunnerController.RunPhase.Running)
                runner.ForceStart();

            Rigidbody body = runner.GetComponent<Rigidbody>();
            float standY = 0.2f + runner.GetComponent<CapsuleCollider>().height * 0.5f;
            for (int i = 0; i < 8; i++)
            {
                body.position = new Vector3(x, standY, 0f);
                body.linearVelocity = Vector3.zero;
                yield return null;
            }

            body.position = new Vector3(x, standY, 0f);
            body.linearVelocity = Vector3.zero;
            runner.transform.SetPositionAndRotation(new Vector3(x, standY, 0f), runner.transform.rotation);
            yield return null;

            MethodInfo begin = typeof(RunnerController).GetMethod("BeginSlide", BindingFlags.Instance | BindingFlags.NonPublic);
            if (begin == null)
            {
                WriteStatus("error BeginSlide missing");
                yield break;
            }
            begin.Invoke(runner, null);

            // 放慢时间，才能停在入铲 / 滑行 / 收势的具体时刻上。
            Time.timeScale = 0.12f;
            float target = phase == "enter" ? 0.045f : phase == "exit" ? 0.555f : 0.30f;
            float guard = 0f;
            while (runner.IsSliding && runner.SlideElapsed < target && guard < 60000f)
            {
                guard += 1f;
                yield return null;
            }

            Time.timeScale = 0f;
            float currentX = runner.transform.position.x;

            var view = camera.GetComponent<Camera>();
            float ahead = ReadLookAhead(camera);
            camera.enabled = false;
            PlaceCamera(view, currentX + ahead);
            yield return null;
            yield return null;

            string relative = "output/shots/" + name + ".png";
            string absolute = Path.GetFullPath(relative);
            Directory.CreateDirectory(Path.GetDirectoryName(absolute));
            Capture(view, width, height, absolute);
            camera.enabled = true;

            WriteStatus(string.Format(CultureInfo.InvariantCulture,
                "done {0} x={1:F3} elapsed={2:F3} remain={3:F3} blend={4:F2} frontFoot={5:F3} backFoot={6:F3} head={7:F3}",
                relative, currentX, runner.SlideElapsed, runner.SlideTimeRemaining, SlideBlendOf(runner),
                PartY(runner, "Front leg end"), PartY(runner, "Back leg end"), PartY(runner, "Head")));
            Time.timeScale = 1f;
        }

        private static float SlideBlendOf(RunnerController runner)
        {
            RunnerVisual visual = runner.GetComponentInChildren<RunnerVisual>(true);
            if (visual == null)
                return -1f;
            FieldInfo field = typeof(RunnerVisual).GetField("slideBlend", BindingFlags.Instance | BindingFlags.NonPublic);
            return field != null ? (float)field.GetValue(visual) : -1f;
        }

        private static float PartY(RunnerController runner, string partName)
        {
            foreach (Transform part in runner.GetComponentsInChildren<Transform>(true))
                if (part.name == partName)
                    return part.position.y;
            return float.NaN;
        }

        /// <summary>滑铲进行到一半时重开，检查视觉有没有把滑铲姿势/缩放清干净。</summary>
        private static IEnumerator RestartDuringSlide(string[] parts)
        {
            if (!EditorApplication.isPlaying)
            {
                WriteStatus("error not playing");
                yield break;
            }

            string name = parts.Length > 1 ? parts[1] : "restart";
            float x = parts.Length > 2 ? Parse(parts[2], 20.5f) : 20.5f;

            Time.timeScale = 1f;
            RunnerController runner = UnityEngine.Object.FindFirstObjectByType<RunnerController>();
            RunnerCamera camera = UnityEngine.Object.FindFirstObjectByType<RunnerCamera>();
            if (runner == null || camera == null)
            {
                WriteStatus("error missing");
                yield break;
            }

            MethodInfo reset = typeof(RunnerController).GetMethod("ResetRun", BindingFlags.Instance | BindingFlags.NonPublic);
            reset?.Invoke(runner, null);
            runner.ForceStart();

            Rigidbody body = runner.GetComponent<Rigidbody>();
            float standY = 0.2f + runner.GetComponent<CapsuleCollider>().height * 0.5f;
            for (int i = 0; i < 6; i++)
            {
                body.position = new Vector3(x, standY, 0f);
                body.linearVelocity = Vector3.zero;
                yield return null;
            }

            MethodInfo begin = typeof(RunnerController).GetMethod("BeginSlide", BindingFlags.Instance | BindingFlags.NonPublic);
            begin?.Invoke(runner, null);

            Time.timeScale = 0.2f;
            float guard = 0f;
            while (runner.SlideElapsed < 0.18f && guard < 30000f)
            {
                guard += 1f;
                yield return null;
            }

            // 滑铲中途按 R：直接重开
            reset?.Invoke(runner, null);
            Time.timeScale = 1f;
            for (int i = 0; i < 10; i++)
                yield return null;

            Time.timeScale = 0f;
            var view = camera.GetComponent<Camera>();
            float ahead = ReadLookAhead(camera);
            camera.enabled = false;
            PlaceCamera(view, runner.transform.position.x + ahead);
            yield return null;
            yield return null;

            string relative = "output/shots/" + name + ".png";
            string absolute = Path.GetFullPath(relative);
            Directory.CreateDirectory(Path.GetDirectoryName(absolute));
            Capture(view, 1280, 720, absolute);
            camera.enabled = true;

            WriteStatus(string.Format(CultureInfo.InvariantCulture,
                "done {0} phase={1} sliding={2} blend={3:F2} footY={4:F3}",
                relative, runner.Phase, runner.IsSliding, SlideBlendOf(runner),
                runner.transform.position.y - 0.8f));
            Time.timeScale = 1f;
        }

        private static Keyboard syntheticKeyboard;
        private static InputSettings.BackgroundBehavior savedBackground;
        private static InputSettings.EditorInputBehaviorInPlayMode savedEditorInput;

        /// <summary>编辑器窗口没焦点时，默认输入不会进 Game View；这里照测试的做法临时放开。</summary>
        private static void BeginInput()
        {
            savedBackground = InputSystem.settings.backgroundBehavior;
            savedEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            syntheticKeyboard = InputSystem.AddDevice<Keyboard>();
        }

        private static void EndInput()
        {
            if (syntheticKeyboard != null)
                InputSystem.RemoveDevice(syntheticKeyboard);
            syntheticKeyboard = null;
            InputSystem.settings.backgroundBehavior = savedBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = savedEditorInput;
        }

        private static void Tap(Key key, bool down)
        {
            Keyboard keyboard = syntheticKeyboard != null ? syntheticKeyboard : Keyboard.current;
            if (keyboard == null)
                return;
            InputSystem.QueueStateEvent(keyboard, down ? new KeyboardState(key) : new KeyboardState());
        }

        private static IEnumerator WaitFrames(int frames)
        {
            int target = Time.frameCount + Mathf.Max(1, frames);
            while (Time.frameCount < target)
                yield return null;
        }

        /// <summary>跳上第一段绳索 → S 翻到绳下 → W 翻回绳上，各停一帧截图。</summary>
        private static IEnumerator RopeCheck(string[] parts)
        {
            if (!EditorApplication.isPlaying)
            {
                WriteStatus("error not playing");
                yield break;
            }

            string prefix = parts.Length > 1 ? parts[1] : "rope";
            Time.timeScale = 1f;
            BeginInput();

            RunnerController runner = UnityEngine.Object.FindFirstObjectByType<RunnerController>();
            RunnerCamera camera = UnityEngine.Object.FindFirstObjectByType<RunnerCamera>();
            if (runner == null || camera == null)
            {
                WriteStatus("error missing");
                yield break;
            }

            if (runner.Phase != RunnerController.RunPhase.Ready)
            {
                MethodInfo reset = typeof(RunnerController).GetMethod("ResetRun", BindingFlags.Instance | BindingFlags.NonPublic);
                reset?.Invoke(runner, null);
            }
            runner.ForceStart();

            Rigidbody body = runner.GetComponent<Rigidbody>();
            for (int i = 0; i < 6; i++)
            {
                body.position = new Vector3(73.2f, 1.0f, 0f);
                body.linearVelocity = Vector3.zero;
                yield return null;
            }

            Tap(Key.Space, true);
            yield return null;
            Tap(Key.Space, false);

            float guard = 0f;
            while (!runner.IsOnRope && guard < 4000f)
            {
                guard += 1f;
                yield return null;
            }

            var view = camera.GetComponent<Camera>();
            float ahead = ReadLookAhead(camera);
            var trace = new System.Text.StringBuilder();
            trace.Append(State(runner, "attach"));

            MethodInfo flip = typeof(RunnerController).GetMethod("BeginRopeFlip", BindingFlags.Instance | BindingFlags.NonPublic);

            for (int shot = 0; shot < 3; shot++)
            {
                Time.timeScale = 0f;
                camera.enabled = false;
                PlaceCamera(view, runner.transform.position.x + ahead);
                yield return null;
                yield return null;
                CaptureAt(view, prefix + (shot == 0 ? "_top" : shot == 1 ? "_under" : "_back"));
                camera.enabled = true;
                Time.timeScale = 1f;

                if (shot == 0)
                {
                    Tap(Key.S, true);
                    yield return WaitFrames(2);
                    Tap(Key.S, false);
                    yield return WaitFrames(16);
                    trace.Append(State(runner, "afterS"));
                    if (!runner.IsUnderRope)
                    {
                        // 冻结时间下翻面动画不会推进，截图直接切到绳下侧。
                        FieldInfo underField = typeof(RunnerController).GetField("ropeUnder", BindingFlags.Instance | BindingFlags.NonPublic);
                        FieldInfo flipField = typeof(RunnerController).GetField("ropeFlipActive", BindingFlags.Instance | BindingFlags.NonPublic);
                        flipField?.SetValue(runner, false);
                        underField?.SetValue(runner, true);
                        yield return WaitFrames(4);
                        trace.Append(State(runner, "reflectDown"));
                    }
                }
                else if (shot == 1)
                {
                    Tap(Key.W, true);
                    yield return WaitFrames(2);
                    Tap(Key.W, false);
                    yield return WaitFrames(16);
                    trace.Append(State(runner, "afterW"));
                    if (runner.IsUnderRope)
                    {
                        flip?.Invoke(runner, new object[] { false });
                        yield return WaitFrames(16);
                        trace.Append(State(runner, "reflectUp"));
                    }
                }
            }

            EndInput();
            WriteStatus("done rope x=" + runner.transform.position.x.ToString("F2", CultureInfo.InvariantCulture) + trace);
        }

        private static string State(RunnerController runner, string label)
        {
            FieldInfo active = typeof(RunnerController).GetField("ropeFlipActive", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo elapsed = typeof(RunnerController).GetField("ropeFlipElapsed", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo under = typeof(RunnerController).GetField("ropeUnder", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo ropeField = typeof(RunnerController).GetField("rope", BindingFlags.Instance | BindingFlags.NonPublic);

            return string.Format(CultureInfo.InvariantCulture,
                " {0}[x={1:F2} on={2} under={3} blend={4:F2} flip={5}/{6:F3} raw={7}]",
                label, runner.transform.position.x, runner.IsOnRope, runner.IsUnderRope,
                runner.RopeUnderBlend,
                active != null && (bool)active.GetValue(runner), elapsed != null ? (float)elapsed.GetValue(runner) : -1f,
                ropeField != null && ropeField.GetValue(runner) != null);
        }

        /// <summary>技能卡两种状态：刚放完的冷却读数，和满能量/冷却结束的「就绪」。</summary>
        private static IEnumerator SkillShot(string[] parts)
        {
            if (!EditorApplication.isPlaying)
            {
                WriteStatus("error not playing");
                yield break;
            }

            string prefix = parts.Length > 1 ? parts[1] : "hud_skill";
            Time.timeScale = 1f;

            RunnerController runner = UnityEngine.Object.FindFirstObjectByType<RunnerController>();
            RunnerCamera camera = UnityEngine.Object.FindFirstObjectByType<RunnerCamera>();
            RunnerCombat combat = UnityEngine.Object.FindFirstObjectByType<RunnerCombat>();
            if (runner == null || camera == null || combat == null)
            {
                WriteStatus("error missing");
                yield break;
            }

            MethodInfo reset = typeof(RunnerController).GetMethod("ResetRun", BindingFlags.Instance | BindingFlags.NonPublic);
            reset?.Invoke(runner, null);
            yield return null;
            runner.ForceStart();

            Rigidbody body = runner.GetComponent<Rigidbody>();
            for (int i = 0; i < 6; i++)
            {
                body.position = new Vector3(96f, 1.0f, 0f);
                body.linearVelocity = Vector3.zero;
                yield return null;
            }

            var view = camera.GetComponent<Camera>();
            float ahead = ReadLookAhead(camera);

            BeginInput();
            Tap(Key.J, true);
            yield return WaitFrames(2);
            Tap(Key.J, false);
            yield return WaitFrames(4);
            EndInput();

            Time.timeScale = 0f;
            camera.enabled = false;
            PlaceCamera(view, runner.transform.position.x + ahead);
            yield return null;
            yield return null;
            string cooling = Path.GetFullPath("output/shots/" + prefix + "_cooldown.png");
            Directory.CreateDirectory(Path.GetDirectoryName(cooling));
            Capture(view, 1280, 720, cooling);
            camera.enabled = true;

            MethodInfo setCooldown = typeof(RunnerCombat).GetProperty("WeaponCooldown", BindingFlags.Instance | BindingFlags.Public).GetSetMethod(true);
            FieldInfo energyField = typeof(RunnerCombat).GetField("<Energy>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
            setCooldown?.Invoke(combat, new object[] { 0f });
            energyField?.SetValue(combat, RunnerCombat.EnergyCapacity);
            yield return WaitFrames(2);

            Time.timeScale = 0f;
            camera.enabled = false;
            PlaceCamera(view, runner.transform.position.x + ahead);
            yield return null;
            yield return null;
            string ready = Path.GetFullPath("output/shots/" + prefix + "_ready.png");
            Capture(view, 1280, 720, ready);
            camera.enabled = true;

            WriteStatus("done " + prefix + " cooldown=" + combat.WeaponCooldown + " energy=" + combat.Energy);
        }

        /// <summary>挨一下再截图，用来验收生命点从实心变空心。</summary>
        private static IEnumerator Hurt(string[] parts)
        {
            if (!EditorApplication.isPlaying)
            {
                WriteStatus("error not playing");
                yield break;
            }

            string name = parts.Length > 1 ? parts[1] : "hurt";
            Time.timeScale = 1f;

            RunnerController runner = UnityEngine.Object.FindFirstObjectByType<RunnerController>();
            RunnerCamera camera = UnityEngine.Object.FindFirstObjectByType<RunnerCamera>();
            if (runner == null || camera == null)
            {
                WriteStatus("error missing");
                yield break;
            }

            MethodInfo reset = typeof(RunnerController).GetMethod("ResetRun", BindingFlags.Instance | BindingFlags.NonPublic);
            reset?.Invoke(runner, null);
            yield return null;
            runner.ForceStart();

            Rigidbody body = runner.GetComponent<Rigidbody>();
            for (int i = 0; i < 6; i++)
            {
                body.position = new Vector3(100f, 1.0f, 0f);
                body.linearVelocity = Vector3.zero;
                yield return null;
            }

            MethodInfo hit = typeof(RunnerController).GetMethod("TakeHit", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            hit?.Invoke(runner, new object[] { "撞上地刺" });
            yield return null;

            Time.timeScale = 0f;
            var view = camera.GetComponent<Camera>();
            float ahead = ReadLookAhead(camera);
            camera.enabled = false;
            PlaceCamera(view, runner.transform.position.x + ahead);
            yield return null;
            yield return null;

            string relative = "output/shots/" + name + ".png";
            string absolute = Path.GetFullPath(relative);
            Directory.CreateDirectory(Path.GetDirectoryName(absolute));
            Capture(view, 1280, 720, absolute);
            camera.enabled = true;

            WriteStatus(string.Format(CultureInfo.InvariantCulture, "done {0} health={1}/{2} x={3:F1}",
                relative, runner.Health, runner.MaxHealth, runner.transform.position.x));
        }

        /// <summary>模拟点「开始奔跑」：走按钮的 Begin→淡入→开跑，中途和结束后各抓一帧。</summary>
        private static IEnumerator MenuStart(string[] parts)
        {
            if (!EditorApplication.isPlaying)
            {
                WriteStatus("error not playing");
                yield break;
            }

            Time.timeScale = 1f;

            RunnerController runner = UnityEngine.Object.FindFirstObjectByType<RunnerController>();
            RunnerCamera camera = UnityEngine.Object.FindFirstObjectByType<RunnerCamera>();
            if (runner == null || camera == null)
            {
                WriteStatus("error missing");
                yield break;
            }

            MethodInfo reset = typeof(RunnerController).GetMethod("ResetRun", BindingFlags.Instance | BindingFlags.NonPublic);
            reset?.Invoke(runner, null);
            yield return WaitFrames(8);

            TitleScreen title = UnityEngine.Object.FindFirstObjectByType<TitleScreen>(FindObjectsInactive.Include);
            MethodInfo begin = title != null ? typeof(TitleScreen).GetMethod("Begin", BindingFlags.Instance | BindingFlags.NonPublic) : null;
            begin?.Invoke(title, null);

            var view = camera.GetComponent<Camera>();
            float ahead = ReadLookAhead(camera);
            yield return WaitFrames(6);
            camera.enabled = false;
            PlaceCamera(view, runner.transform.position.x + ahead);
            yield return null;
            Capture(view, 1280, 720, Path.GetFullPath("output/shots/menu_fade.png"));
            camera.enabled = true;

            yield return WaitFrames(40);
            camera.enabled = false;
            PlaceCamera(view, runner.transform.position.x + ahead);
            yield return null;
            Capture(view, 1280, 720, Path.GetFullPath("output/shots/menu_started.png"));
            camera.enabled = true;

            WriteStatus("done menustart phase=" + runner.Phase);
        }

        /// <summary>开始 / 结束界面的实机截图：冻结时间后按同一取景抓帧（含 UI）。</summary>
        private static IEnumerator MenuShot(string[] parts, bool result)
        {
            if (!EditorApplication.isPlaying)
            {
                WriteStatus("error not playing");
                yield break;
            }

            string name = parts.Length > 1 ? parts[1] : (result ? "result" : "title");
            Time.timeScale = 1f;

            RunnerController runner = UnityEngine.Object.FindFirstObjectByType<RunnerController>();
            RunnerCamera camera = UnityEngine.Object.FindFirstObjectByType<RunnerCamera>();
            if (runner == null || camera == null)
            {
                WriteStatus("error missing");
                yield break;
            }

            MethodInfo reset = typeof(RunnerController).GetMethod("ResetRun", BindingFlags.Instance | BindingFlags.NonPublic);
            reset?.Invoke(runner, null);
            yield return null;

            if (result)
            {
                runner.ForceStart();
                Rigidbody body = runner.GetComponent<Rigidbody>();
                for (int i = 0; i < 4; i++)
                {
                    body.position = new Vector3(120f, 1.0f, 0f);
                    body.linearVelocity = Vector3.zero;
                    yield return null;
                }
                yield return WaitFrames(8);

                MethodInfo end = typeof(RunnerController).GetMethod("EndRun", BindingFlags.Instance | BindingFlags.NonPublic);
                end?.Invoke(runner, new object[] { RunnerController.RunPhase.Failed, "撞上地刺" });
                yield return WaitFrames(4);
            }
            else
            {
                yield return WaitFrames(8);
            }

            Time.timeScale = 0f;
            var view = camera.GetComponent<Camera>();
            float ahead = ReadLookAhead(camera);
            camera.enabled = false;
            PlaceCamera(view, runner.transform.position.x + ahead);
            yield return null;
            yield return null;

            string relative = "output/shots/" + name + ".png";
            string absolute = Path.GetFullPath(relative);
            Directory.CreateDirectory(Path.GetDirectoryName(absolute));
            Capture(view, 1280, 720, absolute);
            camera.enabled = true;

            WriteStatus("done " + relative + " phase=" + runner.Phase);
        }

        /// <summary>直接进奖励飞行段再截图，用来验收飞行提示。</summary>
        private static IEnumerator FlightShot(string[] parts)
        {
            if (!EditorApplication.isPlaying)
            {
                WriteStatus("error not playing");
                yield break;
            }

            string name = parts.Length > 1 ? parts[1] : "flight";
            Time.timeScale = 1f;

            RunnerController runner = UnityEngine.Object.FindFirstObjectByType<RunnerController>();
            RunnerCamera camera = UnityEngine.Object.FindFirstObjectByType<RunnerCamera>();
            RailBossEncounter boss = UnityEngine.Object.FindFirstObjectByType<RailBossEncounter>();
            if (runner == null || camera == null || boss == null)
            {
                WriteStatus("error missing");
                yield break;
            }

            MethodInfo reset = typeof(RunnerController).GetMethod("ResetRun", BindingFlags.Instance | BindingFlags.NonPublic);
            reset?.Invoke(runner, null);
            yield return null;
            runner.ForceStart();

            Rigidbody body = runner.GetComponent<Rigidbody>();
            for (int i = 0; i < 6; i++)
            {
                body.position = new Vector3(boss.NextBossX - 3f, 1.0f, 0f);
                body.linearVelocity = Vector3.zero;
                yield return null;
            }

            float guard = 0f;
            while (guard < 3000f && boss.State != RailBossEncounter.EncounterState.Boss)
            {
                guard += 1f;
                if (runner.Phase != RunnerController.RunPhase.Running)
                    break;
                yield return null;
            }

            MethodInfo flight = typeof(RailBossEncounter).GetMethod("BeginBonusFlight", BindingFlags.Instance | BindingFlags.NonPublic);
            flight?.Invoke(boss, new object[] { true });
            yield return WaitFrames(6);

            Time.timeScale = 0f;
            var view = camera.GetComponent<Camera>();
            float ahead = ReadLookAhead(camera);
            camera.enabled = false;
            PlaceCamera(view, runner.transform.position.x + ahead);
            yield return null;
            yield return null;

            string relative = "output/shots/" + name + ".png";
            string absolute = Path.GetFullPath(relative);
            Directory.CreateDirectory(Path.GetDirectoryName(absolute));
            Capture(view, 1280, 720, absolute);
            camera.enabled = true;

            WriteStatus("done " + relative + " state=" + boss.State + " flight=" + boss.FlightScore);
        }

        /// <summary>跑到守卫面前、等到横扫预警，再冻结截图（用来验收 Boss 战 HUD）。</summary>
        private static IEnumerator BossShot(string[] parts)
        {
            if (!EditorApplication.isPlaying)
            {
                WriteStatus("error not playing");
                yield break;
            }

            string name = parts.Length > 1 ? parts[1] : "boss";
            Time.timeScale = 1f;

            RunnerController runner = UnityEngine.Object.FindFirstObjectByType<RunnerController>();
            RunnerCamera camera = UnityEngine.Object.FindFirstObjectByType<RunnerCamera>();
            RailBossEncounter boss = UnityEngine.Object.FindFirstObjectByType<RailBossEncounter>();
            if (runner == null || camera == null || boss == null)
            {
                WriteStatus("error missing");
                yield break;
            }

            MethodInfo reset = typeof(RunnerController).GetMethod("ResetRun", BindingFlags.Instance | BindingFlags.NonPublic);
            reset?.Invoke(runner, null);
            yield return null;
            runner.ForceStart();

            Rigidbody body = runner.GetComponent<Rigidbody>();
            float startX = Mathf.Max(2f, boss.NextBossX - 4f);
            for (int i = 0; i < 6; i++)
            {
                body.position = new Vector3(startX, 1.0f, 0f);
                body.linearVelocity = Vector3.zero;
                yield return null;
            }

            float guard = 0f;
            while (guard < 4000f)
            {
                guard += 1f;
                if (boss.State == RailBossEncounter.EncounterState.Boss && boss.WarningRemaining > 0.25f)
                    break;
                if (runner.Phase != RunnerController.RunPhase.Running)
                    break;
                yield return null;
            }

            Time.timeScale = 0f;
            var view = camera.GetComponent<Camera>();
            float ahead = ReadLookAhead(camera);
            camera.enabled = false;
            PlaceCamera(view, runner.transform.position.x + ahead);
            yield return null;
            yield return null;

            string relative = "output/shots/" + name + ".png";
            string absolute = Path.GetFullPath(relative);
            Directory.CreateDirectory(Path.GetDirectoryName(absolute));
            Capture(view, 1280, 720, absolute);
            camera.enabled = true;
            Time.timeScale = 0f;

            WriteStatus(string.Format(CultureInfo.InvariantCulture,
                "done {0} state={1} warn={2:F2} low={3} x={4:F1}",
                relative, boss.State, boss.WarningRemaining, boss.AttacksLow, runner.transform.position.x));
        }

        private static void CaptureAt(Camera view, string name)
        {
            string absolute = Path.GetFullPath("output/shots/" + name + ".png");
            Directory.CreateDirectory(Path.GetDirectoryName(absolute));
            Capture(view, 1280, 720, absolute);
        }

        /// <summary>从地面跑向第一段绳索 → 跳上绳 → S 翻下 → W 翻上 → 跑回箱梁，全程 60 帧/秒抓帧。</summary>
        private static IEnumerator RopeClip(string[] parts)
        {
            if (!EditorApplication.isPlaying)
            {
                WriteStatus("error not playing");
                yield break;
            }

            string name = parts.Length > 1 ? parts[1] : "ropeclip";
            Time.timeScale = 1f;
            BeginInput();

            RunnerController runner = UnityEngine.Object.FindFirstObjectByType<RunnerController>();
            RunnerCamera camera = UnityEngine.Object.FindFirstObjectByType<RunnerCamera>();
            if (runner == null || camera == null)
            {
                WriteStatus("error missing");
                yield break;
            }

            if (runner.Phase != RunnerController.RunPhase.Ready)
            {
                MethodInfo reset = typeof(RunnerController).GetMethod("ResetRun", BindingFlags.Instance | BindingFlags.NonPublic);
                reset?.Invoke(runner, null);
            }
            runner.ForceStart();

            Rigidbody body = runner.GetComponent<Rigidbody>();
            for (int i = 0; i < 6; i++)
            {
                body.position = new Vector3(68f, 1.0f, 0f);
                body.linearVelocity = Vector3.zero;
                yield return null;
            }

            var view = camera.GetComponent<Camera>();
            string directory = Path.GetFullPath("output/frames/" + name);
            Directory.CreateDirectory(directory);
            Time.captureFramerate = 60;

            bool jumped = false;
            bool flippedDown = false;
            bool flippedUp = false;
            int pendingRelease = -1;
            Key pendingKey = Key.None;
            int frames = 340;

            for (int i = 0; i < frames; i++)
            {
                float x = runner.transform.position.x;

                if (pendingRelease == i && pendingKey != Key.None)
                {
                    Tap(pendingKey, false);
                    pendingKey = Key.None;
                }

                if (!jumped && x >= 72.6f)
                {
                    Tap(Key.Space, true);
                    jumped = true;
                    pendingKey = Key.Space;
                    pendingRelease = i + 1;
                }

                if (!flippedDown && runner.IsOnRope && x >= 80.4f)
                {
                    Tap(Key.S, true);
                    flippedDown = true;
                    pendingKey = Key.S;
                    pendingRelease = i + 1;
                }

                if (!flippedUp && runner.IsUnderRope && x >= 86.4f && runner.RopeFlipProgress <= 0f)
                {
                    Tap(Key.W, true);
                    flippedUp = true;
                    pendingKey = Key.W;
                    pendingRelease = i + 1;
                }

                int frame = Time.frameCount;
                yield return null;
                while (Time.frameCount == frame)
                    yield return null;
                Capture(view, 1280, 720, Path.Combine(directory, "frame-" + i.ToString("0000") + ".png"));
            }

            Tap(Key.S, false);
            Tap(Key.W, false);
            EndInput();
            Time.captureFramerate = 0;
            Time.timeScale = 0f;
            WriteStatus("done ropeclip " + frames + " frames");
        }

        /// <summary>按 60 帧/秒抓一段帧序列（存 output/frames），交给 ffmpeg 合成正常速度的短片。</summary>
        private static IEnumerator Clip(string[] parts)
        {
            if (!EditorApplication.isPlaying)
            {
                WriteStatus("error not playing");
                yield break;
            }

            string name = parts.Length > 1 ? parts[1] : "clip";
            float startX = parts.Length > 2 ? Parse(parts[2], 14f) : 14f;
            int frames = parts.Length > 3 ? Mathf.RoundToInt(Parse(parts[3], 150f)) : 150;
            int slideFrame = parts.Length > 4 ? Mathf.RoundToInt(Parse(parts[4], 40f)) : 40;
            const int width = 1280;
            const int height = 720;

            Time.timeScale = 1f;
            RunnerController runner = UnityEngine.Object.FindFirstObjectByType<RunnerController>();
            RunnerCamera camera = UnityEngine.Object.FindFirstObjectByType<RunnerCamera>();
            if (runner == null || camera == null)
            {
                WriteStatus("error missing runner or camera");
                yield break;
            }

            if (runner.Phase != RunnerController.RunPhase.Ready)
            {
                MethodInfo reset = typeof(RunnerController).GetMethod("ResetRun", BindingFlags.Instance | BindingFlags.NonPublic);
                reset?.Invoke(runner, null);
            }

            runner.ForceStart();

            Rigidbody body = runner.GetComponent<Rigidbody>();
            float standY = 0.2f + runner.GetComponent<CapsuleCollider>().height * 0.5f;
            for (int i = 0; i < 8; i++)
            {
                body.position = new Vector3(startX, standY, 0f);
                body.linearVelocity = Vector3.zero;
                yield return null;
            }

            var view = camera.GetComponent<Camera>();
            string directory = Path.GetFullPath("output/frames/" + name);
            Directory.CreateDirectory(directory);
            MethodInfo beginSlide = typeof(RunnerController).GetMethod("BeginSlide", BindingFlags.Instance | BindingFlags.NonPublic);

            Time.captureFramerate = 60;
            for (int i = 0; i < frames; i++)
            {
                if (i == slideFrame)
                    beginSlide?.Invoke(runner, null);
                int frame = Time.frameCount;
                yield return null;
                while (Time.frameCount == frame)
                    yield return null;
                Capture(view, width, height, Path.Combine(directory, "frame-" + i.ToString("0000") + ".png"));
            }
            Time.captureFramerate = 0;
            Time.timeScale = 0f;

            WriteStatus("done clip " + frames + " frames of " + name);
        }

        private static float ReadLookAhead(RunnerCamera camera)
        {
            FieldInfo lookAhead = typeof(RunnerCamera).GetField("lookAhead", BindingFlags.Instance | BindingFlags.NonPublic);
            return lookAhead != null ? (float)lookAhead.GetValue(camera) : 3.5f;
        }

        /// <summary>复刻 RunnerCamera.LateUpdate 的取景公式：让 (focusX, baseY, 0) 落在画面中心。</summary>
        private static void PlaceCamera(Camera view, float focusX)
        {
            Vector3 forward = view.transform.forward;
            float viewDistance = -view.transform.position.z / forward.z;
            float baseY = view.transform.position.y + forward.y * viewDistance;
            Vector3 focus = new Vector3(focusX, baseY, 0f);
            view.transform.position = focus - forward * viewDistance;
        }

        private static void Capture(Camera camera, int width, int height, string path)
        {
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            target.Create();
            RenderTexture previousActive = RenderTexture.active;
            RenderTexture previousTarget = camera.targetTexture;
            float previousAspect = camera.aspect;

            // Overlay 画布不会进 RenderTexture，截图时临时切到 Screen Space - Camera。
            Canvas[] canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            var modes = new RenderMode[canvases.Length];
            var camModes = new Camera[canvases.Length];
            var planes = new float[canvases.Length];
            for (int i = 0; i < canvases.Length; i++)
            {
                modes[i] = canvases[i].renderMode;
                camModes[i] = canvases[i].worldCamera;
                planes[i] = canvases[i].planeDistance;
                if (canvases[i].renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    canvases[i].renderMode = RenderMode.ScreenSpaceCamera;
                    canvases[i].worldCamera = camera;
                    canvases[i].planeDistance = 12f;
                }
            }

            camera.targetTexture = target;
            camera.aspect = width / (float)height;
            camera.Render();

            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] == null || modes[i] != RenderMode.ScreenSpaceOverlay)
                    continue;
                canvases[i].renderMode = modes[i];
                canvases[i].worldCamera = camModes[i];
                canvases[i].planeDistance = planes[i];
            }

            RenderTexture.active = target;
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());

            RenderTexture.active = previousActive;
            camera.targetTexture = previousTarget;
            camera.aspect = previousAspect;
            UnityEngine.Object.DestroyImmediate(texture);
            target.Release();
            UnityEngine.Object.DestroyImmediate(target);
        }

        private static float Parse(string text, float fallback) =>
            float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : fallback;

        private static void WriteStatus(string text)
        {
            try
            {
                File.WriteAllText(Path.GetFullPath(StatusFile), text);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Arena shot status failed: " + exception.Message);
            }
        }
    }
}
