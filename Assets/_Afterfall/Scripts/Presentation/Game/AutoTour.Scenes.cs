using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Focused scenes by name: <c>-afterfall-tour-scene combat,streets</c> starts <c>-afterfall-tour-world</c>
    /// (<c>coast</c> by default, or <c>valley</c>, <c>region</c>, <c>basin</c>) directly and runs only those, each with a time limit and
    /// its own error report, so one broken scene neither hangs nor hides the rest.
    /// </summary>
    public sealed partial class AutoTour
    {
        public const string SceneFlag = "-afterfall-tour-scene";
        public const string WorldFlag = "-afterfall-tour-world";

        /// <summary>Seconds (times the patience) a focused scene may take before it is failed.</summary>
        private const float SceneBudget = 420f;

        private readonly Dictionary<string, Func<GameController, IEnumerator>> _scenes = new Dictionary<string, Func<GameController, IEnumerator>>(StringComparer.Ordinal);

        partial void RegisterCombatScenes();
        partial void RegisterConditionScenes();
        partial void RegisterSkillsScenes();
        partial void RegisterScavengingScenes();
        partial void RegisterOutbreakScenes();
        partial void RegisterHordeScenes();
        partial void RegisterStreetsScenes();
        partial void RegisterFacadesScenes();
        partial void RegisterRunsScenes();
        partial void RegisterCorpsesScenes();
        partial void RegisterMainsScenes();
        partial void RegisterCityEventsScenes();
        partial void RegisterDrivingScenes();
        partial void RegisterSoundScenes();

        private static string ArgumentOf(string flag)
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, flag);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        private static string[] RequestedScenes() => ArgumentOf(SceneFlag)?.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);

        private void WriteReport() => File.WriteAllText(Path.Combine(_dir, "tour-report.txt"), _report + $"Errors logged: {_errors.Count}\n" + string.Join("\n", _errors));

        private IEnumerator RunRequestedScenes(string playerSaves)
        {
            RegisterCombatScenes();
            RegisterConditionScenes();
            RegisterSkillsScenes();
            RegisterScavengingScenes();
            RegisterOutbreakScenes();
            RegisterHordeScenes();
            RegisterStreetsScenes();
            RegisterFacadesScenes();
            RegisterRunsScenes();
            RegisterCorpsesScenes();
            RegisterMainsScenes();
            RegisterCityEventsScenes();
            RegisterDrivingScenes();
            RegisterSoundScenes();
            string world = ArgumentOf(WorldFlag) ?? "coast";
            float t0 = Time.realtimeSinceStartup;
            _boot.StartNewGame(DifficultyPreset.Survival, 20261107, GameMode.Survival, world == "valley" ? 1 : world == "region" ? 2 : 3, world == "coast", setup: TourRules());
            float timeout = t0 + P(300f);
            while ((_boot.Game == null || !_boot.Game.Running) && Time.realtimeSinceStartup < timeout) yield return null;
            GameController gc = _boot.Game;
            if (gc == null || !gc.Running)
            {
                Line($"FAIL: the {world} world did not load");
                Finish();
                yield break;
            }
            while (!gc.NavReady && Time.realtimeSinceStartup < timeout) yield return null;
            Line($"World '{world}' ready in {Time.realtimeSinceStartup - t0:0.0} s, navigation ready {gc.NavReady}");
            gc.Session.Threats.SpawningEnabled = false;
            gc.Session.Weather.Hold(WeatherKind.Clear);
            yield return Seconds(1f);
            foreach (string name in RequestedScenes())
            {
                if (!_scenes.TryGetValue(name, out Func<GameController, IEnumerator> scene))
                {
                    Line($"FAIL: no scene '{name}' (known: {string.Join(", ", _scenes.Keys.OrderBy(k => k, StringComparer.Ordinal))})");
                    continue;
                }
                Line($"— Scene {name} —");
                yield return Guarded(name, scene(_boot.Game));
                Time.timeScale = 1f;
                WriteReport();
            }
            Check(SaveFolderSnapshot() == playerSaves, $"The tour left the player's save folder untouched ({GameBootstrap.SaveDirectory})");
            Finish();
        }

        /// <summary>Steps a scene and everything it waits on, turning an exception or an endless wait into a failed check.</summary>
        private IEnumerator Guarded(string name, IEnumerator scene)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(scene);
            float end = Time.realtimeSinceStartup + P(SceneBudget);
            while (stack.Count > 0)
            {
                if (Time.realtimeSinceStartup > end)
                {
                    Line($"FAIL: scene {name} did not finish within {P(SceneBudget):0} s");
                    yield break;
                }
                bool more;
                try
                {
                    more = stack.Peek().MoveNext();
                }
                catch (Exception ex)
                {
                    Line($"FAIL: scene {name} threw {ex}");
                    yield break;
                }
                if (!more)
                {
                    stack.Pop();
                    continue;
                }
                if (stack.Peek().Current is IEnumerator inner) stack.Push(inner);
                else yield return stack.Peek().Current;
            }
        }
    }
}
