using System;
using System.IO;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace RiftRail.EditorTools
{
    /// <summary>
    /// 编辑器里跑单项 PlayMode 测试：写 Temp/arena-test.cmd 触发，结果写到 Temp/arena-test.status。
    /// 域重载会重建静态字段，所以每次加载都重新注册一次回调。
    /// </summary>
    [InitializeOnLoad]
    public static class ArenaTestRunner
    {
        private const string CommandFile = "Temp/arena-test.cmd";
        private const string StatusFile = "Temp/arena-test.status";
        private const string LastKey = "ArenaTest.Last";

        private static TestRunnerApi api;
        private static double nextPoll;

        static ArenaTestRunner()
        {
            api = ScriptableObject.CreateInstance<TestRunnerApi>();
            api.RegisterCallbacks(new Callbacks());
            EditorApplication.update += Poll;
        }

        public static void Request(string testName)
        {
            File.WriteAllText(Path.GetFullPath(CommandFile), testName);
            Write("requested " + testName);
        }

        private static void Poll()
        {
            if (EditorApplication.timeSinceStartup < nextPoll)
                return;
            nextPoll = EditorApplication.timeSinceStartup + 0.2;

            string path = Path.GetFullPath(CommandFile);
            if (!File.Exists(path))
                return;

            string testName = File.ReadAllText(path).Trim();
            if (testName.Length == 0 || testName == SessionState.GetString(LastKey, string.Empty))
                return;

            SessionState.SetString(LastKey, testName);
            Execute(testName);
        }

        private static void Execute(string testName)
        {
            if (EditorApplication.isPlaying)
            {
                Write("error still playing");
                return;
            }

            Filter filter = testName == "all"
                ? new Filter { testMode = TestMode.PlayMode }
                : new Filter { testNames = new[] { testName }, testMode = TestMode.PlayMode };
            api.Execute(new ExecutionSettings(filter));
            Write("running " + testName);
        }

        private sealed class Callbacks : ICallbacks
        {
            public void RunStarted(ITestAdaptor testsToRun) => Write("started " + testsToRun.Name);

            public void RunFinished(ITestResultAdaptor result) => Write(string.Format(
                "finished pass={0} fail={1} skip={2} status={3}", result.PassCount, result.FailCount,
                result.SkipCount, result.TestStatus));

            public void TestStarted(ITestAdaptor test)
            {
            }

            public void TestFinished(ITestResultAdaptor result)
            {
                if (result.TestStatus != TestStatus.Passed)
                    Write("case " + result.Name + " " + result.TestStatus + " " + (result.Message ?? string.Empty));
            }
        }

        private static void Write(string text)
        {
            try
            {
                File.WriteAllText(Path.GetFullPath(StatusFile), text);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Arena test status failed: " + exception.Message);
            }
        }
    }
}
