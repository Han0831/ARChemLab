using System.IO;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace ARChemLab.Editor
{
    public static class RunSurfaceTests
    {
        private static TestRunnerApi api;

        [MenuItem("AR ChemLab/Stage 2/Run Surface Stability Tests")]
        public static void Run()
        {
            api = ScriptableObject.CreateInstance<TestRunnerApi>();
            api.RegisterCallbacks(new Results());
            api.Execute(new ExecutionSettings(new Filter
            {
                testMode = TestMode.EditMode,
                assemblyNames = new[] { "ARChemLab.SurfaceTracking.Tests" }
            }));
        }

        private sealed class Results : ICallbacks
        {
            public void RunStarted(ITestAdaptor tests) { }
            public void TestStarted(ITestAdaptor test) { }
            public void TestFinished(ITestResultAdaptor result) { }
            public void RunFinished(ITestResultAdaptor result)
            {
                string message = "Surface tests: " + result.PassCount + " passed, " + result.FailCount + " failed. " + result.Message;
                File.WriteAllText("/private/tmp/archemlab-surface-tests.txt", message);
                Debug.Log("[AR ChemLab] " + message);
                Object.DestroyImmediate(api);
            }
        }
    }
}
