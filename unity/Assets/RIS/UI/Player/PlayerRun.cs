using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using RIS.Runtime.Export;
using RIS.UI.Compare;
using RIS.UI.Shell;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RIS.UI.Player
{
    /// <summary>
    /// Does what the command line of the player asks for (<see cref="PlayerOptions"/>) and writes to the player log how fast it
    /// was.
    /// </summary>
    public sealed class PlayerRun : MonoBehaviour
    {
        private readonly List<float> _frames = new List<float>(); // real time of every picture while the mission runs [ms]
        private PlayerOptions _options;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Begin()
        {
            if (Application.isEditor) return;
            var o = PlayerOptions.Parse(Environment.GetCommandLineArgs());
            if (!o.Any) return;
            var go = new GameObject("Player run");
            DontDestroyOnLoad(go);
            go.AddComponent<PlayerRun>()._options = o;
        }

        private IEnumerator Start()
        {
            if (_options.NoVSync) QualitySettings.vSyncCount = 0;
            if (_options.Scenario != null && SceneManager.GetActiveScene().name != _options.Scenario)
            {
                if (Application.CanStreamedLevelBeLoaded(_options.Scenario)) SceneManager.LoadScene(_options.Scenario);
                else Debug.LogError("There is no scenario " + _options.Scenario);
            }
            yield return null;
            yield return null; // all parts of the dashboard are connected
            var shell = FindObjectOfType<DashboardShell>();
            var clock = shell.Sources.Clock;
            if (_options.Speed != null) clock.RealTimeFactor = (float)_options.Speed.Value;
            if (_options.Compare) shell.GetComponent<CompareMode>().IsOn = true;
            if (!_options.Play) yield break;
            clock.Play();

            var exporter = shell.GetComponent<RunExporter>();
            int collections = GC.CollectionCount(0);
            while (clock != null && exporter.LastReport == null && !exporter.HasFailed)
            {
                if (clock.Clock.IsRunning && clock.Time > 0) _frames.Add(Time.unscaledDeltaTime * 1000);
                yield return null;
            }
            if (clock == null || _frames.Count == 0) yield break; // the other scene was opened
            Debug.Log(Describe(_frames, clock.Time, shell.Sources.Localization.Pipeline.MeanComputeS * 1000, GC.CollectionCount(0) - collections));
            Debug.Log("[RIS] " + exporter.Message + ": " + exporter.LastReport);
            if (_options.Exit) Application.Quit(exporter.HasFailed ? 1 : 0);
        }

        /// <summary>One line for the player log.</summary>
        public static string Describe(List<float> frames, double missionS, double computeMs, int collections)
        {
            var sorted = frames.OrderBy(f => f).ToList();
            double real = frames.Sum(f => (double)f) / 1000;
            return FormattableString.Invariant($"[RIS] mission {missionS:0.0} s in {real:0.0} s ({missionS / real:0.0}x), {frames.Count / real:0} pictures per second, ") +
                   FormattableString.Invariant($"picture median {sorted[sorted.Count / 2]:0.0} ms, 99 % below {sorted[(int)(0.99 * (sorted.Count - 1))]:0.0} ms, longest {sorted[sorted.Count - 1]:0} ms, ") +
                   FormattableString.Invariant($"window {computeMs:0.0} ms, {collections} garbage collections");
        }
    }
}
