using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RIS.Editor
{
    /// <summary>
    /// Windows player with the scenes of the build settings: menu "RIS/Build Windows player", or with a closed editor Unity.exe
    /// -batchmode -quit -projectPath unity -executeMethod RIS.Editor.WindowsBuild.Build
    /// </summary>
    public static class WindowsBuild
    {
        public const string PlayerPath = "Builds/Windows/RIS Drone.exe"; // not in git

        [MenuItem("RIS/Build Windows player")]
        public static void Build()
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = PlayerPath,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.StrictMode
            });
            var s = report.summary;
            string text = $"Windows player: {s.result}, {s.totalErrors} errors, {s.totalWarnings} warnings, {s.totalSize / 1048576} MB, {s.totalTime.TotalSeconds:0} s, {PlayerPath}";
            if (s.result != BuildResult.Succeeded) throw new InvalidOperationException(text);
            Debug.Log(text);
        }
    }
}
