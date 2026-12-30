using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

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
        private float _sceneEnd;

        private readonly Dictionary<string, Func<GameController, IEnumerator>> _scenes = new Dictionary<string, Func<GameController, IEnumerator>>(StringComparer.Ordinal);

        partial void RegisterCombatScenes();
        partial void RegisterConditionScenes();
        partial void RegisterSkillsScenes();
        partial void RegisterScavengingScenes();
        partial void RegisterRoomLightScenes();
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
        partial void RegisterAtmosphereScenes();
        partial void RegisterWindowsScenes();
        partial void RegisterFireScenes();
        partial void RegisterPanelsScenes();
        partial void RegisterNatureScenes();
        partial void RegisterEffectsScenes();
        partial void RegisterHudScenes();
        partial void RegisterCityNightScenes();
        partial void RegisterFleetScenes();
        partial void RegisterCarsScenes();
        partial void RegisterBusesScenes();

        private static string ArgumentOf(string flag)
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, flag);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        private static string[] RequestedScenes() => ArgumentOf(SceneFlag)?.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);

        private IEnumerator RunRequestedScenes(string playerSaves)
        {
            RegisterCombatScenes();
            RegisterConditionScenes();
            RegisterSkillsScenes();
            RegisterScavengingScenes();
            RegisterRoomLightScenes();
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
            RegisterAtmosphereScenes();
            RegisterWindowsScenes();
            RegisterFireScenes();
            RegisterPanelsScenes();
            RegisterNatureScenes();
            RegisterEffectsScenes();
            RegisterHudScenes();
            RegisterCityNightScenes();
            RegisterFleetScenes();
            RegisterCarsScenes();
            RegisterBusesScenes();
            _scenes["motion"] = MotionScene;
            _scenes["room_walk"] = WalkRooms;
            _scenes["room_routes"] = CoastalRooms;
            _scenes["room_fittings"] = gc => InspectCoastColliders(gc.Session.World.Layout);
            _scenes["apartments"] = ApartmentScene;
            _scenes["ladder"] = LadderScene;
            _scenes["ladder_motion"] = LadderMovie;
            string world = ArgumentOf(WorldFlag) ?? "coast";
            float t0 = Time.realtimeSinceStartup;
            if (!int.TryParse(ArgumentOf("-afterfall-tour-seed"), out int seed)) seed = 20261107;
            Line($"Seed {seed}");
            _boot.StartNewGame(DifficultyPreset.Survival, seed, GameMode.Survival, world == "valley" ? 1 : world == "region" ? 2 : 3, world == "coast", setup: TourRules());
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
                var there = new HashSet<EntityId>(_boot.Game.Session.World.Vehicles.Keys);
                yield return Guarded(name, scene(_boot.Game));
                Time.timeScale = 1f;
                yield return TakeCarsAway(_boot.Game, there);
                yield return UpAgain(_boot.Game);
            }
            Check(SaveFolderSnapshot() == playerSaves, $"The tour left the player's save folder untouched ({GameBootstrap.SaveDirectory})");
            Finish();
        }

        /// <summary>
        /// The cars a scene has made go with it, also when it stopped half way: the next one may set its own on the very spot,
        /// and one car made inside another is thrown into the air. The world's own cars have keys of the world and stay.
        /// </summary>
        private IEnumerator TakeCarsAway(GameController gc, HashSet<EntityId> there)
        {
            if (gc == null || !gc.Running) yield break;
            WorldState w = gc.Session.World;
            List<VehicleState> left = w.Vehicles.Values.Where(v => !there.Contains(v.Id) && MadeByTheTour(v)).ToList();
            if (left.Count == 0) yield break;
            gc.ScriptedDriving = null;
            if (gc.Player.Vehicle != null) gc.ExitVehicle(true);
            foreach (VehicleState v in left) w.RemoveVehicle(v.Id);
            Line($"The scene left {string.Join(", ", left.Select(v => v.DefId))} behind; taken away");
            yield return Seconds(0.8f);
        }

        private static bool MadeByTheTour(VehicleState v) =>
            string.IsNullOrEmpty(v.SeedKey) || v.SeedKey.StartsWith("cars:", StringComparison.Ordinal) || v.SeedKey.StartsWith("tour:", StringComparison.Ordinal);

        /// <summary>
        /// Whoever a scene has left dead (a horde needs a moment only) wakes up before the next one begins, and whoever it has left
        /// hurt is whole again: with open wounds they would bleed to death as soon as the next one lets a day go by.
        /// </summary>
        private IEnumerator UpAgain(GameController gc)
        {
            if (gc == null || !gc.Running) yield break;
            if (!gc.IsDead)
            {
                gc.Session.Player.Vitals.ResetForRespawn();
                gc.Session.Player.Condition?.ResetForRespawn();
                gc.Session.Player.Vitals.Health = 100f;
                yield break;
            }
            RemoveZombies(gc);
            OpResult up = gc.Session.Respawn();
            if (up.Ok) gc.OnRespawned();
            Line($"The survivor was dead at the end of the scene and wakes up again: {up.Message}");
            yield return Until(() => !gc.Respawning, P(120f));
        }

        /// <summary>Steps a scene and everything it waits on, turning an exception or an endless wait into a failed check.</summary>
        private IEnumerator Guarded(string name, IEnumerator scene)
        {
            _sceneEnd = Time.realtimeSinceStartup + P(SceneBudget);
            return Stepped(scene, () => Time.realtimeSinceStartup > _sceneEnd ? $"did not finish within {P(SceneBudget):0} s" : null, (steps, wrong) =>
            {
                Line($"FAIL: scene {name} {wrong}");
                return false;
            });
        }
    }
}
