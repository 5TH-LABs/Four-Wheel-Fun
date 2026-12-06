using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace FWF.EditorTools
{
    /// <summary>
    /// Local/headless builds into Builds/ (git-ignored). Headless:
    ///   Unity -batchmode -nographics -projectPath . -buildTarget WebGL -executeMethod FWF.EditorTools.BuildTools.BuildWebGL
    /// CI uses game-ci/unity-builder instead (same scenes from Build Settings).
    /// </summary>
    public static class BuildTools
    {
        [MenuItem("Tools/FWF/Build/WebGL (itch.io)")]
        public static void BuildWebGL() => Build(BuildTarget.WebGL, "Builds/WebGL", "");

        [MenuItem("Tools/FWF/Build/Windows 64-bit")]
        public static void BuildWindows64() => Build(BuildTarget.StandaloneWindows64, "Builds/Windows64", "FourWheelFun.exe");

        [MenuItem("Tools/FWF/Build/The Road Back (Windows 64-bit)")]
        public static void BuildRoadBack() => Build(BuildTarget.StandaloneWindows64, "Builds/RoadBack-Windows", "RoadBack.exe",
            new[] { "Assets/_Project/Scenes/RoadBack_Graybox.unity" });

        static void Build(BuildTarget target, string dir, string file, string[] entryScenes = null)
        {
            var scenes = entryScenes ?? EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) { Fail("No enabled scenes in Build Settings."); return; }

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(dir, file),
                target = target,
                targetGroup = BuildPipeline.GetBuildTargetGroup(target),
                options = BuildOptions.None,
            });

            var s = report.summary;
            Debug.Log($"[FWF] build {target}: {s.result}, {s.totalSize / (1024f * 1024f):F1} MB, {s.totalErrors} errors, {s.totalWarnings} warnings, {s.totalTime.TotalSeconds:F0}s -> {dir}");
            if (s.result != BuildResult.Succeeded) { Fail($"Build {target} failed."); return; }
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        static void Fail(string msg)
        {
            Debug.LogError("[FWF] " + msg);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }
}
