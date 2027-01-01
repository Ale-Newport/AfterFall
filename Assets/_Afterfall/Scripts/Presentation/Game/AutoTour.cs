using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Industry;
using Afterfall.Domain.Items;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using Afterfall.Presentation.UI;
using Afterfall.Services;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Scripted smoke run for builds and the editor: <c>-afterfall-tour &lt;dir&gt;</c> starts a new game,
    /// visits the main screens, builds a powered settlement with a recruited colonist and crops,
    /// saves and reloads it, captures screenshots, measures frame times, writes
    /// <c>tour-report.txt</c> (including every error logged) and quits. Lines starting with
    /// "FAIL" mark checks that did not hold.
    /// <para>Building materials are granted rather than gathered (counted in the report); placement,
    /// construction, machines, power, colonists and farming run through the normal game commands.</para>
    /// </summary>
    public sealed partial class AutoTour : MonoBehaviour
    {
        public const string Flag = "-afterfall-tour";

        /// <summary>
        /// <c>-afterfall-tour-patience &lt;factor&gt;</c> stretches every real-time wait and budget of the
        /// tour. The simulation advances at most 0.25 s per frame, so on a machine without a GPU
        /// (software rendering at about 1 fps) the default budgets end before the simulation catches up.
        /// </summary>
        public const string PatienceFlag = "-afterfall-tour-patience";

        private static float _patience = 1f;

        private static float P(float seconds) => seconds * _patience;
        private GameBootstrap _boot;
        private string _dir;
        private readonly List<string> _errors = new List<string>();
        private readonly StringBuilder _report = new StringBuilder();
        private readonly SortedDictionary<string, int> _granted = new SortedDictionary<string, int>();

        /// <summary>What the reload check looks for.</summary>
        private sealed class Settlement
        {
            public Vector3 Site;
            public EntityId Colonist, Plot, Workshop, Generator;
            public Structure Gen, Shop, Lamp, Crate;
            public ColonistState Mara;
        }

        /// <summary>The tour's output folder when <c>-afterfall-tour</c> is on the command line, otherwise null.</summary>
        public static string RequestedDirectory()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, Flag);
            if (i < 0) return null;
            string dir = i + 1 < args.Length && !args[i + 1].StartsWith("-") ? args[i + 1] : Path.Combine(Application.persistentDataPath, "Tour");
            return Path.GetFullPath(dir);
        }

        public static void TryAttach(GameBootstrap boot)
        {
            string dir = RequestedDirectory();
            string[] args = Environment.GetCommandLineArgs();
            int pi = Array.IndexOf(args, PatienceFlag);
            if (pi >= 0 && pi + 1 < args.Length && float.TryParse(args[pi + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float patience))
                _patience = Mathf.Clamp(patience, 1f, 100f);
            if (dir == null) return;
            Application.runInBackground = true; // an unfocused player would pause the tour
            var tour = boot.gameObject.AddComponent<AutoTour>();
            boot.FixedTourScale = Array.IndexOf(args, "-afterfall-tour-fixed-scale") >= 0;
            tour._boot = boot;
            tour._dir = dir;
        }

        private void OnEnable() => Application.logMessageReceived += OnLog;
        private void OnDisable() => Application.logMessageReceived -= OnLog;

        private void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                _errors.Add($"{type}: {message}\n{stack}");
                Append($"{type}: {message}");
            }
        }

        private IEnumerator Tour()
        {
            string playerSaves = SaveFolderSnapshot();
            Line($"AFTERFALL tour {DateTime.Now:yyyy-MM-dd HH:mm:ss}, Unity {Application.unityVersion}, {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType}), {Screen.width}x{Screen.height}");
            yield return Seconds(2f);
            yield return Capture("01_main_menu");
            yield return MainMenuScreens();

            if (RequestedScenes() != null)
            {
                yield return RunRequestedScenes(playerSaves);
                yield break;
            }

            float t0 = Time.realtimeSinceStartup;
            _boot.StartNewGame(DifficultyPreset.Survival, 20261107, setup: TourRules());
            float timeout = t0 + P(180f);
            while ((_boot.Game == null || !_boot.Game.Running) && Time.realtimeSinceStartup < timeout) yield return null;
            GameController gc = _boot.Game;
            if (gc == null || !gc.Running)
            {
                Line("FAIL: the new game did not finish loading within 180 s");
                Finish();
                yield break;
            }
            Line($"New game ready in {Time.realtimeSinceStartup - t0:0.0} s");
            if (_patience > 1f) Line($"Tour patience: real-time budgets x{_patience:0.#}");
            gc.Session.Threats.SpawningEnabled = false;
            SteadyBody(gc);
            // Clear skies for every scene except the weather scene, so the screenshots stay comparable.
            gc.Session.Weather.Hold(WeatherKind.Clear);
            float navTimeout = Time.realtimeSinceStartup + P(60f);
            while (!gc.NavReady && Time.realtimeSinceStartup < navTimeout) yield return null;
            Line($"NavMesh ready: {gc.NavReady} after {Time.realtimeSinceStartup - t0:0.0} s");
            yield return Seconds(2f);
            yield return Capture("02_start_camp");
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-afterfall-tour-perf") >= 0) yield return PerfAttribution(gc);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-afterfall-tour-vehicle-parts") >= 0)
            {
                yield return VehiclePartsScene(gc);
                Check(SaveFolderSnapshot() == playerSaves, "Vehicle-parts tour preserved the player's saves");
                Finish();
                yield break;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-afterfall-tour-effects") >= 0)
            {
                yield return EffectLoad(gc);
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "-afterfall-tour-profiles") >= 0)
                {
                    int previous = QualitySettings.GetQualityLevel();
                    try
                    {
                        for (int i = 0; i < QualitySettings.names.Length; i++)
                        {
                            QualitySettings.SetQualityLevel(i, true);
                            yield return Seconds(2f);
                            yield return MeasureFrames($"camp graphics {QualitySettings.names[i]}", 4f);
                        }
                    }
                    finally { QualitySettings.SetQualityLevel(previous, true); }
                }
                Check(SaveFolderSnapshot() == playerSaves, "Effects tour preserved the player's saves");
                Finish();
                yield break;
            }
            bool driveOnly = Array.IndexOf(Environment.GetCommandLineArgs(), "-afterfall-tour-drive") >= 0;
            if (driveOnly || Array.IndexOf(Environment.GetCommandLineArgs(), "-afterfall-tour-cedar") >= 0 || Array.IndexOf(Environment.GetCommandLineArgs(), OnlyBasinFlag) >= 0)
            {
                yield return BasinScene(gc, driveOnly);
                Check(SaveFolderSnapshot() == playerSaves, $"The tour left the player's save folder untouched ({GameBootstrap.SaveDirectory})");
                Finish();
                yield break;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), OnlyRegionFlag) >= 0)
            {
                // Quicker still: only the 2 km region.
                yield return RegionScene(gc);
                Check(SaveFolderSnapshot() == playerSaves, $"The tour left the player's save folder untouched ({GameBootstrap.SaveDirectory})");
                Finish();
                yield break;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), OnlyExpansionFlag) >= 0)
            {
                // Quick iteration: only the world-expansion scenes.
                yield return ExpansionScenes(gc);
                Check(SaveFolderSnapshot() == playerSaves, $"The tour left the player's save folder untouched ({GameBootstrap.SaveDirectory})");
                Finish();
                yield break;
            }
            yield return MeasureFrames("start camp", 5f);
            LogRendering();
            SkipTo(gc, 12.5);
            yield return Seconds(1.5f);
            yield return Capture("02b_midday");
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-afterfall-tour-diag") >= 0)
            {
                RenderSettings.sun.shadows = LightShadows.None;
                yield return Seconds(0.5f);
                yield return Capture("02c_midday_no_shadows");
                RenderSettings.sun.shadows = LightShadows.Soft;
                SkipTo(gc, 15.5);
                yield return Seconds(1f);
                yield return Capture("02d_afternoon");
                foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off || !r.enabled) continue;
                    Vector3 size = r.bounds.size;
                    if (size.x > 60f || size.z > 60f) Line($"Large shadow caster: {r.name} ({r.GetType().Name}) size {size} layer {LayerMask.LayerToName(r.gameObject.layer)} material {r.sharedMaterial?.name}");
                }
            }

            ResourceNodeView node = FindObjectsByType<ResourceNodeView>(FindObjectsSortMode.None)
                .Where(v => v.Def.Id == "branch_pile")
                .OrderBy(v => Vector3.Distance(v.transform.position, gc.Player.transform.position))
                .FirstOrDefault();
            if (node != null)
            {
                gc.Player.Teleport(node.transform.position + new Vector3(1.4f, 0.2f, 0f));
                yield return Seconds(0.5f);
                int before = gc.Session.Player.Inventory.Count("wood");
                Vector3 pick = EntityView.PickPoint(node.transform, gc.Player.transform.position);
                float stood = Vector3.Distance(Flat(gc.Player.transform.position), Flat(pick));
                gc.HarvestTarget(node);
                Vector3 toPile = pick - gc.Player.transform.position;
                gc.CameraRig.Look(Mathf.Atan2(toPile.x, toPile.z) * Mathf.Rad2Deg - 75f, 14f);
                // The survivor steps up to the pile, squats and the hand reaches it at the pick-up's contact,
                // when the pile is taken (not on the click).
                yield return UntilContact(gc, BodyAction.PickUp);
                float handGap = Vector3.Distance(gc.Player.Rig.GripPoint(true), pick);
                float palmDown = Vector3.Angle(gc.Player.Rig.PalmDirection(true), Vector3.down);
                float walked = Vector3.Distance(Flat(gc.Player.transform.position), Flat(pick));
                yield return Capture("02e_hand_on_the_branch_pile");
                yield return Seconds(0.4f);
                Check(gc.Session.Player.Inventory.Count("wood") > before && handGap < 0.08f && palmDown < 40f,
                    $"Harvest branch pile: wood {before} -> {gc.Session.Player.Inventory.Count("wood")}; stepped from {stood:0.0} m to {walked:0.0} m, " +
                    $"the hand on the pile at the contact moment ({handGap * 100f:0} cm from it {pick.y - node.transform.position.y:0.00} m up, the palm {palmDown:0}° from down)");
            }
            else Line("FAIL: no branch pile found");

            gc.Ui.OpenInventory();
            yield return Seconds(0.5f);
            yield return Capture("03_inventory_crafting");
            gc.Ui.CloseWindow();

            gc.Ui.ToggleBuildMenu();
            yield return Seconds(0.5f);
            yield return Capture("04_build_menu");
            gc.Ui.CloseWindow();

            BuildingDefinition def = gc.Session.Content.Building("foundation") ?? gc.Session.Content.Buildings.Values.FirstOrDefault(b => b.Buildable);
            if (def != null)
            {
                gc.Build.Begin(def);
                yield return Seconds(1f);
                Line($"Placement preview for {def.Id}: has position {gc.Build.HasPosition}, valid {gc.Build.LastResult?.Valid.ToString() ?? "none"} {string.Join("; ", gc.Build.LastResult?.Reasons ?? new List<string>())}");
                yield return Capture("05_placement_ghost");
                gc.Build.Cancel();
            }

            ZombieSpawnNear(gc, 9f, "wanderer");
            ZombieSpawnNear(gc, 12f, "runner");
            // Capture as soon as the infected close in, so a slow machine (which simulates more
            // time per real second of waiting) does not let them maul the survivor first.
            float approach = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - approach < P(2.5f) && !InfectedWithin(gc, 6f)) yield return null;
            yield return Capture("06_infected");
            foreach (var z in gc.Session.World.Zombies.Values.ToList()) gc.Session.World.Zombies.Remove(z.Id);
            gc.Session.World.MarkChanged();
            Check(!gc.Session.Player.Vitals.IsDead, $"The survivor lived through the infected scene (health {gc.Session.Player.Vitals.Health:0})");

            gc.SetTactical(true);
            yield return Seconds(2f);
            yield return Capture("07_strategic_view");
            yield return MeasureFrames("strategic view", 3f);
            Vector3 far = gc.Player.transform.position + new Vector3(140f, 0f, 60f);
            gc.CameraRig.Tactical.Focus(far, 0f);
            yield return Seconds(1f);
            yield return Capture("07b_strategic_unexplored");
            Transform fog = gc.Tactical.Fog != null ? gc.Tactical.Fog.transform : null;
            Renderer fogRenderer = fog != null ? fog.GetComponent<Renderer>() : null;
            Line(fogRenderer == null ? "FAIL: no fog-of-war renderer" :
                $"Fog of war: active {fog.gameObject.activeInHierarchy}, visible {fogRenderer.isVisible}, shader {fogRenderer.sharedMaterial.shader.name}, queue {fogRenderer.sharedMaterial.renderQueue}, layer {LayerMask.LayerToName(fog.gameObject.layer)}");
            gc.SetTactical(false);

            SkipTo(gc, 9.0);
            Settlement town = null;
            yield return BuildSettlement(gc, t => town = t);
            if (town == null)
            {
                Finish();
                yield break;
            }

            yield return Defence(gc, town);
            yield return ColonyLife(gc, town);
            yield return PumpOutpost(gc, town);
            yield return PowerGrid(gc, town);
            yield return Gathering(gc, town);
            yield return FarmScene(gc, town);
            yield return ToolsScene(gc, town);
            yield return OutdoorsScene(gc, town);
            yield return MasonryScene(gc, town);
            yield return FinishesScene(gc, town);
            yield return VehicleFittingScene(gc, town);
            yield return WoundsScene(gc);
            yield return LocksScene(gc, town);
            yield return RadiosScene(gc, town);
            yield return DevicesScene(gc, town);
            yield return FurnitureScene(gc, town);
            yield return WallDecorScene(gc, town);
            yield return YardScene(gc, town);
            yield return StorageScene(gc, town);
            yield return WeatherScene(gc, town);
            yield return LampScene(gc, town);
            yield return FridgeScene(gc, town);
            yield return CookerScene(gc, town);
            yield return WashroomScene(gc, town);
            yield return AmusementScene(gc, town);
            yield return SickbayScene(gc, town);
            yield return WorkshopScene(gc, town);
            yield return RaisedBedScene(gc, town);
            yield return LivestockScene(gc, town);
            yield return GearScene(gc, town);

            SkipTo(gc, 22.0);
            Time.timeScale = 4f;
            float sleepWait = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - sleepWait < P(20f) && town.Mara.Activity != ColonistActivity.Resting) yield return null;
            Time.timeScale = 1f;
            Check(town.Mara.Activity == ColonistActivity.Resting, $"At night {town.Mara.Name} sleeps in her bed ({town.Mara.Activity}: {town.Mara.Status})");
            if (town.Mara.Activity != ColonistActivity.Resting) LogColonist(gc, town.Mara);
            StandAndLook(gc, town.Site + new Vector3(-9f, 0f, -7f), town.Site);
            yield return Seconds(2f);
            yield return Capture("21_night_at_base");
            yield return MeasureFrames("settlement at night", 3f);

            yield return DeathAndRespawn(gc);
            gc.Ui.OpenPause();
            yield return Seconds(0.5f);
            Check(gc.Session.Paused, "The pause menu pauses the simulation");
            yield return Capture("24_pause_menu");
            gc.Ui.CloseWindow();
            yield return Seconds(0.3f);
            Check(!gc.Session.Paused, "Closing the pause menu resumes the simulation");
            bool fps = gc.Settings.ShowFps;
            gc.Settings.ShowFps = true;
            yield return Seconds(1f);
            yield return Capture("25_f3_overlay");
            gc.Settings.ShowFps = fps;

            int structures = gc.Session.World.Structures.Count;
            gc.Save("tour_test");
            _boot.LoadGame("tour_test");
            float loadTimeout = Time.realtimeSinceStartup + P(120f);
            while ((_boot.Game == null || _boot.Game == gc || !_boot.Game.Running) && Time.realtimeSinceStartup < loadTimeout) yield return null;
            GameController loaded = _boot.Game;
            if (loaded == null || loaded == gc || !loaded.Running) Line("FAIL: reload did not complete");
            else
            {
                WorldState w = loaded.Session.World;
                bool sameStructures = w.Structures.Count == structures;
                bool recruited = w.Colonists.TryGetValue(town.Colonist, out ColonistState c) && c.Recruited;
                bool crops = w.Structures.TryGetValue(town.Plot, out Structure plot) && plot.Crop != null && plot.Crop.Planted;
                bool recipe = w.Structures.TryGetValue(town.Workshop, out Structure shop) && shop.Machine.RecipeId == "gears";
                bool linked = w.HasPowerLink(town.Generator, town.Workshop);
                    int colonists = w.Colonists.Values.Count(x => x.Recruited);
                bool batteries = w.Structures.Values.Any(x => x.Battery != null && x.Battery.StoredJoules > 0);
                Line($"{(sameStructures && recruited && crops && recipe && linked && colonists == 2 && batteries ? "Save and reload: OK" : "FAIL: save and reload")} " +
                     $"(structures {w.Structures.Count}/{structures}, colonists recruited {colonists}, crop planted {crops}, workshop recipe kept {recipe}, power link kept {linked}, battery charge kept {batteries})");
            }
            _boot.Saves.Store.Delete("tour_test");
            yield return Seconds(1.5f);
            if (_boot.Game != null && _boot.Game.Running) Check(_boot.Game.Maps.Overview != null, "The minimap shows the land at once after a load");
            yield return Capture("26_after_reload");
            if (_boot.Game != null && _boot.Game.Running) yield return ExpansionScenes(_boot.Game);
            Check(SaveFolderSnapshot() == playerSaves, $"The tour left the player's save folder untouched ({GameBootstrap.SaveDirectory})");
            Finish();
        }

        // ================================================================== settlement

        private IEnumerator BuildSettlement(GameController gc, Action<Settlement> done)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            float maxWeight = bag.MaxWeight;
            bag.MaxWeight = 2000f; // granted materials would otherwise exceed the carry limit
            ColonistState survivor = s.World.Colonists.Values.Where(c => !c.Recruited).OrderBy(c => c.Id).FirstOrDefault();
            if (survivor == null)
            {
                Line("FAIL: no survivor to recruit");
                yield break;
            }
            var town = new Settlement { Site = Ground(gc, survivor.Position.ToUnity() + new Vector3(-16f, 0f, 4f)), Colonist = survivor.Id };
            Line($"Settlement site near {survivor.Name} at {Fmt(town.Site)}");

            Structure bed = null, crate = null, furnace = null, gen = null, shop = null, plotA = null, plotB = null;
            yield return Construct(gc, "bed", town.Site, x => bed = x);
            yield return Construct(gc, "storage_crate", town.Site + new Vector3(4f, 0f, 0f), x => crate = x);
            yield return Construct(gc, "workbench", town.Site + new Vector3(0f, 0f, 4f), null);
            Grant(bag, "iron_ore", 6);
            yield return Seconds(1f);
            Check(s.World.Tech.IsUnlocked("metalworking"), "Iron ore at a workbench unlocks Metalworking");
            yield return Construct(gc, "furnace", town.Site + new Vector3(5f, 0f, 5f), x => furnace = x);
            if (furnace != null)
            {
                yield return Use(gc, furnace, () => s.SetMachineRecipe(furnace.Id, "smelt_iron"), "set the furnace recipe");
                yield return Deposit(gc, furnace, "iron_ore", 6, furnace.Machine.Input);
                Grant(bag, "wood", 3);
                yield return Deposit(gc, furnace, "wood", 3, furnace.Machine.Fuel);
                Time.timeScale = 4f;
                float smelt = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - smelt < P(20f) && furnace.Machine.Output.Count("iron_ingot") < 2) yield return null;
                Time.timeScale = 1f;
                Check(furnace.Machine.Output.Count("iron_ingot") >= 2, $"Furnace: {furnace.Machine.Status}, {furnace.Machine.Output.Count("iron_ingot")} ingots smelted ({Time.realtimeSinceStartup - smelt:0.0} s at 4x)");
                gc.Ui.OpenMachine(furnace.Id);
                yield return Seconds(0.5f);
                yield return Capture("09_furnace_window");
                gc.Ui.CloseWindow();
            }
            Grant(bag, "schematic_generator", 1);
            yield return Seconds(1f);
            Check(s.World.Tech.IsUnlocked("electricity"), "A generator schematic plus smelted ingots unlock Electricity");
            yield return Construct(gc, "generator", town.Site + new Vector3(-6f, 0f, 2f), x => gen = x);
            if (gen != null) yield return Construct(gc, "workshop", gen.Position.ToUnity(), x => shop = x, 3.5f);
            Structure lamp = null;
            if (shop != null) yield return Construct(gc, "lamp", shop.Position.ToUnity(), x => lamp = x, 2.5f);
            Grant(bag, "seed_potato", 1);
            yield return Seconds(1f);
            Check(s.World.Tech.IsUnlocked("agriculture"), "Seeds unlock Agriculture");
            yield return Construct(gc, "planter_bed", town.Site + new Vector3(2f, 0f, -5f), x => plotA = x);
            yield return Construct(gc, "planter_bed", town.Site + new Vector3(5f, 0f, -5f), x => plotB = x);
            if (bed == null || crate == null || furnace == null || gen == null || shop == null || lamp == null || plotA == null || plotB == null)
            {
                Line("FAIL: the settlement could not be completed");
                bag.MaxWeight = maxWeight;
                yield break;
            }
            town.Generator = gen.Id;
            town.Workshop = shop.Id;
            town.Plot = plotB.Id;
            town.Gen = gen;
            town.Shop = shop;
            town.Lamp = lamp;
            town.Crate = crate;
            town.Mara = survivor;
            Check(s.World.HasPowerLink(gen.Id, shop.Id), "The workshop connected itself to the generator");
            StandAndLook(gc, town.Site + new Vector3(-10f, 0f, -9f), town.Site + new Vector3(0f, 0f, 1f));
            yield return Seconds(1f);
            yield return Capture("08_base_built");

            // Electricity.
            yield return Use(gc, shop, () => s.SetMachineRecipe(shop.Id, "gears"), "set the workshop recipe");
            Grant(bag, "iron_ingot", 20);
            yield return Deposit(gc, shop, "iron_ingot", 20, shop.Machine.Input);
            yield return Seconds(1f);
            Check(shop.Machine.Status == MachineStatus.MissingPower, $"Workshop without generator fuel: {shop.Machine.Status} ({shop.Machine.StatusDetail})");
            Grant(bag, "charcoal", 1);
            yield return Deposit(gc, gen, "charcoal", 1, gen.Generator.Fuel);
            Time.timeScale = 4f;
            yield return Seconds(6f);
            Time.timeScale = 1f;
            Check(shop.Machine.Output.Count("gear") > 0, $"Powered workshop: {shop.Machine.Status}, {shop.Machine.Output.Count("gear")} gears machined; generator: {gen.Generator.Status}");
            gc.Ui.OpenMachine(shop.Id);
            yield return Seconds(0.5f);
            yield return Capture("10_workshop_window");
            gc.Ui.CloseWindow();

            gc.SetTactical(true);
            gc.CameraRig.Tactical.Focus(town.Site, 20f);
            gc.Tactical.Select(shop.Id);
            yield return Seconds(1.5f);
            yield return Capture("11_settlement_strategic");
            TopUp(shop, "iron_ingot", 10);
            s.ToggleEnabled(gen.Id);
            yield return Seconds(1.5f);
            Check(shop.Machine.Status == MachineStatus.MissingPower, $"Generator switched off: workshop {shop.Machine.Status} ({shop.Machine.StatusDetail})");
            yield return Capture("12_power_outage");
            s.ToggleEnabled(gen.Id);
            yield return Seconds(1.5f);
            Check(shop.Machine.Status == MachineStatus.Working, $"Generator back on: workshop {shop.Machine.Status}");
            gc.Tactical.Select(EntityId.None);
            gc.SetTactical(false);

            // A colonist: recruited, then hauling, building and farming from the crate on their own.
            LogDoorway(gc, "farm", "house", 1.4f);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-afterfall-tour-diag") >= 0) LogAllDoorways(gc);
            Vector3 hideout = survivor.Position.ToUnity();
            StandAndLook(gc, FreeSpotNear(gc, hideout, 1.6f), hideout);
            yield return Seconds(0.3f);
            OpResult joined = s.Recruit(survivor.Id);
            Check(joined.Ok, $"Recruit {survivor.Name}: {joined.Message} (survivor {Vector3.Distance(gc.Player.transform.position, hideout):0.0} m away)");
            Grant(bag, "planks", 6);
            Grant(bag, "nails", 6);
            Grant(bag, "seed_potato", 1);
            Grant(bag, "water_bottle", 3);
            yield return Deposit(gc, crate, "planks", 6, crate.Storage);
            yield return Deposit(gc, crate, "nails", 6, crate.Storage);
            yield return Deposit(gc, crate, "seed_potato", 1, crate.Storage);
            yield return Deposit(gc, crate, "water_bottle", 2, crate.Storage);
            Structure extra = PlanNear(gc, "storage_crate", town.Site + new Vector3(-3f, 0f, -3f), 0f, out string reason);
            Check(extra != null, "Planned a second crate for the colonist to build" + (extra == null ? ": " + reason : ""));
            yield return Use(gc, plotA, () => s.PlantCrop(plotA.Id), "plant by hand");
            yield return Use(gc, plotA, () => s.WaterCrop(plotA.Id), "water by hand");

            // Finish the settled machines' output queues before assigning the recruit to building and farming.
            // Both machines already demonstrated powered production above. Further gear/ingot hauling
            // competes with the construction deliveries that this part of the tour measures.
            if (shop.Enabled) s.ToggleEnabled(shop.Id);
            if (furnace != null && furnace.Enabled) s.ToggleEnabled(furnace.Id);
            Time.timeScale = 4f;
            float start = Time.realtimeSinceStartup;
            float nextLog = start;
            bool captured = false;
            while (Time.realtimeSinceStartup - start < P(45f) && !(extra != null && extra.IsComplete && plotB.Crop.Planted && plotB.Crop.Water > 0f))
            {
                if (Time.realtimeSinceStartup >= nextLog)
                {
                    nextLog += 7.5f;
                    LogColonist(gc, survivor);
                }
                if (!captured && survivor.Activity == ColonistActivity.Working)
                {
                    captured = true;
                    Time.timeScale = 1f;
                    Vector3 at = survivor.Position.ToUnity();
                    StandAndLook(gc, at + (town.Site - at).normalized * -5f + new Vector3(3f, 0f, 0f), at);
                    yield return Seconds(0.6f);
                    yield return Capture("13_colonist_at_work");
                    Time.timeScale = 4f;
                }
                yield return Seconds(0.5f);
            }
            Time.timeScale = 1f;
            Check(extra != null && extra.IsComplete, $"The colonist hauled the planks and nails and built the crate ({Time.realtimeSinceStartup - start:0} s at 4x)");
            Check(plotB.Crop.Planted && plotB.Crop.Water > 0f, $"The colonist planted and watered the second bed (water {plotB.Crop.Water:0})");
            Line($"{survivor.Name}: {survivor.Activity}, \"{survivor.Status}\"{(survivor.RecentFailures.Count > 0 ? "; recent problems: " + string.Join(" | ", survivor.RecentFailures) : "")}");

            plotB.Crop.Growth = 1f; // tour shortcut: ripen the crop so the harvest happens now
            Time.timeScale = 4f;
            start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < P(30f) && crate.Storage.Count("potato") == 0) yield return Seconds(0.5f);
            Time.timeScale = 1f;
            Check(crate.Storage.Count("potato") > 0, $"The colonist harvested the ripe bed into the crate ({crate.Storage.Count("potato")} potatoes)");

            if (!shop.Enabled) s.ToggleEnabled(shop.Id);
            if (furnace != null && !furnace.Enabled) s.ToggleEnabled(furnace.Id);

            // Comforts in the crate: a deck of cards, a toothbrush and a plate cheer the colonist (games, washing, tableware),
            // and a television does only while the settlement has power.
            foreach (string comfort in new[] { "card_deck", "toothbrush", "plate", "tv" }) Grant(crate.Storage, comfort, 1);
            gc.SetTactical(true);
            gc.CameraRig.Tactical.Focus(town.Site, 20f);
            yield return Seconds(1.5f);
            yield return Capture("14_colony_panel");
            string[] cheered = { "games for the evenings", "things to wash and groom with", "plates and cutlery" };
            Check(cheered.All(r => survivor.MoraleReasons.Any(m => m.Reason == r)),
                $"Comforts in the crate cheer {survivor.Name}: {string.Join(", ", survivor.MoraleReasons.Where(m => cheered.Contains(m.Reason)).Select(m => $"{m.Reason} {m.Points:+0;-0}"))}");
            bool powered = s.SettlementPowered();
            string screens = ComfortStats.KindOf("screens").Reason;
            bool watching = survivor.MoraleReasons.Any(m => m.Reason == screens);
            Check(watching == powered,
                $"The television in the crate cheers {survivor.Name} only with power: the settlement {(powered ? "has power" : "has no power")}, and '{screens}' is {(watching ? "" : "not ")}among the reasons");
            Check(survivor.MoraleReasons.Count > 0 && survivor.Morale > 0f && !survivor.Striking,
                $"{survivor.Name}'s morale: {survivor.Morale:0} ({MoraleRules.Describe(survivor.Morale)}), heading for {survivor.MoraleTarget:0}: {string.Join(", ", survivor.MoraleReasons.Select(m => $"{m.Reason} {m.Points:+0;-0}"))}");
            gc.SetTactical(false);
            StandAndLook(gc, plotA.Position.ToUnity() + new Vector3(-3f, 0f, -4f), (plotA.Position.ToUnity() + plotB.Position.ToUnity()) * 0.5f);
            yield return Seconds(1f);
            yield return Capture("15_crops");

            bag.MaxWeight = maxWeight;
            Line("Granted for the settlement: " + string.Join(", ", _granted.Select(kv => $"{kv.Value} {kv.Key}")));
            done(town);
        }

        private IEnumerator Construct(GameController gc, string defId, Vector3 near, Action<Structure> done, float minRadius = 0f, float maxRadius = 26f, float yaw = 0f)
        {
            Structure st = PlanNear(gc, defId, near, minRadius, out string reason, maxRadius, yaw);
            if (st == null)
            {
                Line($"FAIL: could not plan {defId} near {Fmt(near)}: {reason}");
                yield break;
            }
            StandAndLook(gc, StandSpot(gc, st), st.Position.ToUnity());
            yield return null;
            yield return null;
            // Heavy materials (bricks, sandbags) come in as many loads as the backpack carries, each delivered by working.
            Inventory bag = gc.Session.Player.Inventory;
            for (int load = 0; load < 12; load++)
            {
                List<ItemAmount> left = gc.Session.Construction.RemainingCost(st);
                if (left.Count == 0) break;
                int carried = 0;
                foreach (ItemAmount a in left)
                {
                    int n = bag.AddUpTo(a.ItemId, a.Quantity);
                    carried += n;
                    _granted.TryGetValue(a.ItemId, out int had);
                    _granted[a.ItemId] = had + n;
                }
                if (carried == 0)
                {
                    Line($"FAIL: could not carry the materials for {defId}: {string.Join(", ", left.Select(a => a.Quantity + " " + a.ItemId))}");
                    yield break;
                }
                gc.Session.BuildStep(st.Id, 0f);
            }
            int steps = 0;
            while (!st.IsComplete && steps++ < 400)
            {
                OpResult r = gc.Session.BuildStep(st.Id, 0.5f);
                if (!r.Ok)
                {
                    Line($"FAIL: building {defId}: {r.Message}");
                    yield break;
                }
                yield return null;
            }
            if (!st.IsComplete)
            {
                Line($"FAIL: {defId} still unfinished after {steps} work steps");
                yield break;
            }
            Line($"Built {gc.Session.Content.Building(defId).Name} at {Fmt(st.Position.ToUnity())} ({steps} work steps)");
            yield return null;
            done?.Invoke(st);
        }

        /// <summary>Plans a blueprint at the first valid spot on rings around <paramref name="near"/>.</summary>
        /// <summary>Diagnostics for a POI building's front door: NavMesh on both sides, a path through, colliders in the opening.</summary>
        private void LogDoorway(GameController gc, string poi, string kind, float doorOffset)
        {
            PropPlacement prop = gc.Session.World.Layout.Props.FirstOrDefault(p => p.PoiId == poi && p.Kind == kind);
            if (prop == null) return;
            Quaternion rot = Quaternion.Euler(0f, prop.Yaw, 0f);
            Vector3 origin = prop.Position.ToUnity();
            float halfZ = prop.Size.Z * 0.5f;
            Vector3 W(float x, float y, float z) => origin + rot * new Vector3(x, y, z);
            Vector3 inside = W(doorOffset, 0.2f, halfZ - 1.0f), outside = W(doorOffset, 0.2f, halfZ + 1.5f);
            bool inOk = UnityEngine.AI.NavMesh.SamplePosition(inside, out UnityEngine.AI.NavMeshHit inHit, 1f, UnityEngine.AI.NavMesh.AllAreas);
            bool outOk = UnityEngine.AI.NavMesh.SamplePosition(outside, out UnityEngine.AI.NavMeshHit outHit, 1f, UnityEngine.AI.NavMesh.AllAreas);
            string path = "n/a";
            bool connected = false;
            if (inOk && outOk)
            {
                var p = new UnityEngine.AI.NavMeshPath();
                UnityEngine.AI.NavMesh.CalculatePath(inHit.position, outHit.position, UnityEngine.AI.NavMesh.AllAreas, p);
                connected = p.status == UnityEngine.AI.NavMeshPathStatus.PathComplete;
                path = $"{p.status} via " + string.Join(" → ", p.corners.Select(c => $"({c.x:0.0}, {c.y:0.00}, {c.z:0.0})"));
                bool blocked = UnityEngine.AI.NavMesh.Raycast(inHit.position, outHit.position, out UnityEngine.AI.NavMeshHit edge, UnityEngine.AI.NavMesh.AllAreas);
                path += blocked ? $"; NavMesh edge at ({edge.position.x:0.0}, {edge.position.y:0.00}, {edge.position.z:0.0})" : "; straight line clear";
            }
            Vector3 door = W(doorOffset, 0.2f, halfZ - 0.11f);
            bool doorOk = UnityEngine.AI.NavMesh.SamplePosition(door, out UnityEngine.AI.NavMeshHit doorHit, 0.5f, UnityEngine.AI.NavMesh.AllAreas);
            path += $"; inside ({inHit.position.x:0.0}, {inHit.position.z:0.0}), outside ({outHit.position.x:0.0}, {outHit.position.z:0.0}), door ({door.x:0.0}, {door.z:0.0}) NavMesh {doorOk}";
            var hits = Physics.OverlapBox(W(doorOffset, 1.0f, halfZ - 0.11f), new Vector3(0.55f, 0.85f, 0.4f), rot, ~0, QueryTriggerInteraction.Ignore);
            Line($"{(connected ? "" : "FAIL: ")}{poi} {kind} door: floor y {origin.y:0.00}, ground outside {gc.GroundHeight(outside):0.00}; NavMesh inside {inOk} (y {inHit.position.y:0.00}), outside {outOk} (y {outHit.position.y:0.00}); path {path}; in the opening: " +
                 string.Join(", ", hits.Select(h => $"{h.name}[{LayerMask.LayerToName(h.gameObject.layer)}]")));
        }

        private void LogAllDoorways(GameController gc)
        {
            var doors = new Dictionary<string, (float Offset, float Width)>
            {
                ["house"] = (1.4f, 1.6f), ["clinic"] = (0f, 1.6f), ["shop"] = (0f, 1.6f), ["shack"] = (0f, 1.6f),
                ["garage"] = (0f, 5f), ["warehouse"] = (0f, 4f), ["barn"] = (0f, 4f)
            };
            foreach (PropPlacement prop in gc.Session.World.Layout.Props)
            {
                if (!doors.TryGetValue(prop.Kind, out var d)) continue;
                Quaternion rot = Quaternion.Euler(0f, prop.Yaw, 0f);
                Vector3 W(float x, float z) => prop.Position.ToUnity() + rot * new Vector3(x, 0.2f, z);
                float halfZ = prop.Size.Z * 0.5f;
                bool a = UnityEngine.AI.NavMesh.SamplePosition(W(d.Offset, halfZ - 1.0f), out UnityEngine.AI.NavMeshHit ih, 1f, UnityEngine.AI.NavMesh.AllAreas);
                bool b = UnityEngine.AI.NavMesh.SamplePosition(W(d.Offset, halfZ + 1.5f), out UnityEngine.AI.NavMeshHit oh, 1f, UnityEngine.AI.NavMesh.AllAreas);
                var path = new UnityEngine.AI.NavMeshPath();
                if (a && b) UnityEngine.AI.NavMesh.CalculatePath(ih.position, oh.position, UnityEngine.AI.NavMesh.AllAreas, path);
                Line($"  door of {prop.PoiId} {prop.Kind} ({d.Width} m wide): {(a && b ? path.status.ToString() : $"no NavMesh inside {a} / outside {b}")}");
            }
        }

        private void LogZombie(GameController gc, ZombieState z)
        {
            ZombieView v = gc.Sync.ZombieViewOf(z.Id);
            string agent = v == null ? "no view" : !v.OnNavMesh ? "off NavMesh" : $"path {v.Agent.pathStatus}, remaining {v.Agent.remainingDistance:0.0} m, speed {v.Agent.velocity.magnitude:0.0}";
            float toPlayer = Vector3.Distance(z.Position.ToUnity(), gc.Player.transform.position);
            Line($"  infected: {z.Mode} at {Fmt(z.Position.ToUnity())} y {z.Position.Y:0.0}, {toPlayer:0.0} m from the survivor, health {z.Health:0}, stall {z.StallTime:0.0} s, breaching {(z.BreachTarget.IsValid ? gc.Session.World.Structures.TryGetValue(z.BreachTarget, out Structure t) ? $"{t.DefId} {t.SeedKey}" : "?" : "nothing")}; {agent}");
        }

        private void LogColonist(GameController gc, ColonistState c)
        {
            ColonistView v = gc.Sync.ColonistViewOf(c.Id);
            string agent = v == null ? "no view" : !v.OnNavMesh ? $"off NavMesh (agent enabled {v.Agent.enabled})" :
                $"path {v.Agent.pathStatus}, pending {v.Agent.pathPending}, remaining {v.Agent.remainingDistance:0.0} m, speed {v.Agent.velocity.magnitude:0.0}, stopped {v.Agent.isStopped}";
            Line($"  {c.Name}: {c.Activity} \"{c.Status}\" at {Fmt(c.Position.ToUnity())} y {c.Position.Y:0.0} (ground {gc.GroundHeight(c.Position.ToUnity()):0.0}), target {(c.HasMoveTarget ? Fmt(c.MoveTarget.ToUnity()) : "none")}; {agent}");
        }

        private static bool InfectedWithin(GameController gc, float meters)
        {
            Vector3 p = gc.Player.transform.position;
            foreach (ZombieState z in gc.Session.World.Zombies.Values)
                if (!z.IsDead && Vector3.Distance(z.Position.ToUnity(), p) <= meters) return true;
            return false;
        }

        private static Structure PlanNear(GameController gc, string defId, Vector3 near, float minRadius, out string reason, float maxRadius = 26f, float yaw = 0f)
        {
            reason = "unknown building";
            BuildingDefinition def = gc.Session.Content.Building(defId);
            if (def == null) return null;
            float stepSize = maxRadius < 2f ? 0.25f : 2f;
            for (float r = minRadius; r <= maxRadius; r += stepSize)
            {
                int steps = r < 0.1f ? 1 : Mathf.CeilToInt(2f * Mathf.PI * r / stepSize);
                for (int i = 0; i < steps; i++)
                {
                    float a = i * Mathf.PI * 2f / steps;
                    OpResult res = gc.Build.PlanAt(def, near + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), yaw, out Structure st);
                    if (res.Ok) return st;
                    reason = res.Message;
                }
            }
            return null;
        }

        private IEnumerator Use(GameController gc, Structure st, Func<OpResult> action, string label)
        {
            StandAndLook(gc, StandSpot(gc, st), st.Position.ToUnity());
            yield return null;
            yield return null;
            OpResult r = action();
            if (!r.Ok) Line($"FAIL: {label}: {r.Message}");
        }

        private IEnumerator Deposit(GameController gc, Structure st, string itemId, int quantity, Inventory target)
        {
            yield return Use(gc, st, () => Transfer(gc.Session, itemId, quantity, target), $"put {quantity} {itemId} into the {st.DefId}");
        }

        private static OpResult Transfer(GameSession s, string itemId, int quantity, Inventory target)
        {
            Inventory bag = s.Player.Inventory;
            while (quantity > 0)
            {
                int slot = -1;
                for (int i = 0; i < bag.SlotCount && slot < 0; i++)
                    if (bag.GetSlot(i).ItemId == itemId) slot = i;
                if (slot < 0) return OpResult.Fail("missing", $"No {itemId} in the backpack.");
                int amount = Math.Min(quantity, bag.GetSlot(slot).Quantity);
                OpResult r = s.Transfer(bag.Id, slot, target.Id, amount);
                if (!r.Ok) return r;
                quantity -= amount;
            }
            return OpResult.Success();
        }

        /// <summary>
        /// Keeps a machine stocked before a power check, so it is still working and drawing power.
        /// A slow machine simulates more time per wait and would otherwise have used up its input.
        /// </summary>
        private void TopUp(Structure machine, string itemId, int atLeast)
        {
            int missing = atLeast - machine.Machine.Input.Count(itemId);
            if (missing <= 0) return;
            if (!machine.Machine.Input.TryAdd(itemId, missing))
            {
                Line($"FAIL: could not top up {machine.DefId} with {missing} {itemId}");
                return;
            }
            _granted.TryGetValue(itemId, out int n);
            _granted[itemId] = n + missing;
        }

        private void Grant(Inventory bag, string itemId, int quantity)
        {
            if (!bag.TryAdd(itemId, quantity))
            {
                Line($"FAIL: could not grant {quantity} {itemId}");
                return;
            }
            _granted.TryGetValue(itemId, out int n);
            _granted[itemId] = n + quantity;
        }

        /// <summary>A free spot just outside a structure's footprint, within interaction range.</summary>
        private static Vector3 StandSpot(GameController gc, Structure st)
        {
            BuildingDefinition def = gc.Session.Content.Building(st.DefId);
            return FreeSpotNear(gc, st.Position.ToUnity(), 0.5f * Mathf.Max(def.SizeX, def.SizeZ) + 1.2f, gc.Sync.StructureViewOf(st.Id));
        }

        /// <summary>
        /// A spot about <paramref name="distance"/> from <paramref name="center"/> where a person fits, at the centre's floor height:
        /// at each distance first one where the camera behind them is clear of trees, posts and walls too. With <paramref name="of"/>
        /// nothing else stands between the spot and that structure, such as the wall of the house it is in.
        /// </summary>
        private static Vector3 FreeSpotNear(GameController gc, Vector3 center, float distance, StructureView of = null, float maxRise = float.PositiveInfinity)
        {
            int solid = Layers.Mask(Layers.Structure, Layers.Prop, Layers.Resource);
            FindUprights(gc, center, distance + 12f);
            for (float d = distance; d < distance + 3f; d += 0.5f)
            {
                for (int i = 0; i < 24; i++)
                {
                    float a = i % 12 * Mathf.PI / 6f;
                    Vector3 p = center + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                    // Indoors the floor can sit above the terrain: stand on whatever is below head height.
                    p.y = Physics.Raycast(new Vector3(p.x, center.y + 1.6f, p.z), Vector3.down, out RaycastHit hit, 4f, Layers.SolidMask, QueryTriggerInteraction.Ignore) ? hit.point.y + 0.05f : gc.GroundHeight(p) + 0.05f;
                    if (p.y - center.y > maxRise) continue;
                    if (!Physics.CheckCapsule(p + Vector3.up * 0.4f, p + Vector3.up * 1.6f, 0.35f, solid, QueryTriggerInteraction.Ignore) && (of == null || InTheOpen(p, center, of))
                        && (i >= 12 || ShoulderClear(p, center))) return p;
                }
            }
            return Ground(gc, center + new Vector3(distance, 0f, 0f));
        }

        /// <summary>Whether a structure can be reached from a spot: the first thing on the straight line to it is the structure itself.</summary>
        private static bool InTheOpen(Vector3 spot, Vector3 center, StructureView of)
        {
            Vector3 to = center + Vector3.up * 0.6f;
            return !Physics.Linecast(new Vector3(spot.x, to.y, spot.z), to, out RaycastHit hit, Layers.SolidMask, QueryTriggerInteraction.Ignore) || hit.collider.GetComponentInParent<StructureView>() == of;
        }

        /// <summary>
        /// Puts the survivor somewhere with the camera behind them looking at the target. With <paramref name="room"/> they may stand
        /// up to that many metres aside, so that neither the camera nor its view is in a tree, a post or a wall.
        /// </summary>
        private static void StandAndLook(GameController gc, Vector3 position, Vector3 target, float room = 0f)
        {
            Vector3 p = room > 0f ? ClearStand(gc, position, target, room) : position;
            p.y = Mathf.Max(position.y, gc.GroundHeight(position) + 0.05f);
            gc.Player.Teleport(p);
            Vector3 d = target - p;
            gc.CameraRig.Look(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 14f);
        }

        private static Vector3 Ground(GameController gc, Vector3 p)
        {
            p.y = gc.GroundHeight(p) + 0.05f;
            return p;
        }

        private static string Fmt(Vector3 v) => $"({v.x:0}, {v.z:0})";

        private void Check(bool ok, string text) => Line(ok ? text : "FAIL: " + text);

        // ================================================================== more chapters

        private IEnumerator MainMenuScreens()
        {
            UiManager ui = _boot.Ui;
            yield return NewGamePages(ui);
            ui.ReplaceMainMenuContent(MenuScreens.LoadGame(ui));
            yield return Seconds(0.4f);
            yield return Capture("01c_load_game");
            ui.ShowMainMenu();
            ui.OpenSettings();
            yield return Seconds(0.4f);
            yield return Capture("01d_settings");
            ui.CloseWindow();
            ui.OpenHelp();
            yield return Seconds(0.4f);
            yield return Capture("01e_controls");
            ui.CloseWindow();
            yield return Seconds(0.3f);
        }

        /// <summary>A shelter snapped onto a foundation, a barricade the infected batter, repair, demolish and melee.</summary>
        private IEnumerator Defence(GameController gc, Settlement town)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            Structure foundation = null, doorway = null, roof = null, barricade = null;
            // Far enough from the base that the infected comes for the survivor, not the colonists.
            yield return Construct(gc, "foundation", town.Site + new Vector3(-6f, 0f, -45f), x => foundation = x);
            if (foundation == null) yield break;
            Vector3 c = foundation.Position.ToUnity();
            var walls = new List<Structure>();
            // The doorway faces away from the base (-Z), so infected arrive from the far side.
            foreach (Vector3 edge in new[] { new Vector3(1.4f, 0f, 0f), new Vector3(-1.4f, 0f, 0f), new Vector3(0f, 0f, 1.4f) })
                yield return Construct(gc, "wall", c + edge, x => walls.Add(x), 0f, 0.5f);
            yield return Construct(gc, "doorway", c + new Vector3(0f, 0f, -1.4f), x => doorway = x, 0f, 0.5f);
            yield return Construct(gc, "roof", c, x => roof = x, 0f, 0.5f);
            Check(walls.Count == 3 && doorway != null && roof != null, $"Shelter: {walls.Count} walls and {(doorway != null ? "a" : "no")} doorway snapped to the foundation, {(roof != null ? "a" : "no")} roof on top");
            if (doorway == null) yield break;
            Vector3 door = doorway.Position.ToUnity();
            Vector3 outward = door - c;
            outward.y = 0f;
            outward.Normalize();
            yield return Seconds(0.5f); // let the new parts carve the NavMesh
            Check(PathStatus(c + Vector3.up * 0.5f, door + outward * 3f) == UnityEngine.AI.NavMeshPathStatus.PathComplete, "Agents can walk into the shelter through the doorway");
            Vector3 along = Vector3.Cross(Vector3.up, outward), roofed = c + Vector3.up * (s.Content.Building("wall").SizeY + 0.5f);
            var corners = new[]
            {
                door + outward * 0.4f + Vector3.up, roofed + (outward + along) * 1.6f, roofed + (outward - along) * 1.6f, roofed - outward * 1.6f + along * 1.6f,
                c + (outward + along) * 1.8f + Vector3.up * 0.8f, c + (outward - along) * 1.8f + Vector3.up * 0.8f
            };
            FilmAt(gc, c + Vector3.up * 1.4f, corners, 8f, 2.1f, Bearing(outward) + 30f, 50f, "The shelter");
            yield return Seconds(0.8f);
            yield return Capture("16_shelter");
            Film(gc, false);

            yield return Construct(gc, "barricade", door + outward * 0.45f, x => barricade = x, 0f, 1.2f);
            if (barricade == null) yield break;
            yield return Seconds(0.5f);
            Check(PathStatus(c + Vector3.up * 0.5f, door + outward * 3f) != UnityEngine.AI.NavMeshPathStatus.PathComplete, "The barricade seals the doorway");

            // Hide inside, make noise and let an infected find the barricade.
            gc.Player.Teleport(c + Vector3.up * 0.45f);
            gc.CameraRig.Look(Mathf.Atan2(outward.x, outward.z) * Mathf.Rad2Deg, 8f);
            ZombieState z = s.Zombies.Spawn((door + outward * 12f).ToSim(), "wanderer", s.Rng);
            Time.timeScale = 2f;
            float start = Time.realtimeSinceStartup, nextNoise = 0f;
            var shelter = new List<Structure>(walls) { doorway, barricade };
            float nextLog = start;
            while (Time.realtimeSinceStartup - start < P(40f) && shelter.All(x => x.Health >= s.Content.Building(x.DefId).MaxHealth) && !z.IsDead)
            {
                if (Time.realtimeSinceStartup >= nextNoise)
                {
                    nextNoise = Time.realtimeSinceStartup + P(2f);
                    s.EmitNoise(s.Player.Position, 30f, "tour");
                }
                if (Time.realtimeSinceStartup >= nextLog)
                {
                    nextLog += 4f;
                    LogZombie(gc, z);
                }
                yield return null;
            }
            Time.timeScale = 1f;
            Structure hit = shelter.FirstOrDefault(x => x.Health < s.Content.Building(x.DefId).MaxHealth);
            Check(hit != null, $"The infected battered the shelter ({(hit != null ? $"{s.Content.Building(hit.DefId).Name} {hit.Health:0}/{s.Content.Building(hit.DefId).MaxHealth:0}" : "nothing damaged")}, infected {z.Mode})");
            if (hit != null) yield return Battered(gc, z, shelter, "17_breach");
            hit = shelter.FirstOrDefault(x => x.Health < s.Content.Building(x.DefId).MaxHealth);

            Grant(bag, "hammer", 1);
            Structure damaged = hit ?? barricade;
            foreach (ItemAmount a in s.Construction.RepairCost(damaged)) Grant(bag, a.ItemId, a.Quantity);
            OpResult repaired = s.Repair(damaged.Id);
            Check(repaired.Ok && damaged.Health >= s.Content.Building(damaged.DefId).MaxHealth, "Repair with a hammer: " + repaired.Message);
            int wood = bag.Count("wood");
            OpResult demolished = s.Demolish(barricade.Id);
            Check(demolished.Ok && !s.World.Structures.ContainsKey(barricade.Id), $"Demolish the barricade: {demolished.Message} (wood {wood} -> {bag.Count("wood")})");

            Grant(bag, "stone_axe", 1);
            for (int i = 0; i < PlayerState.HotbarSize; i++)
                if (bag.GetSlot(i).ItemId == "stone_axe") s.SelectHotbar(i);
            int swings = 0;
            start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < P(30f) && !z.IsDead)
            {
                if (Vector3.Distance(z.Position.ToUnity(), gc.Player.transform.position) < 2.6f && s.MeleeAttack(new[] { z.Id }).Code == "ok") swings++;
                else if (Time.realtimeSinceStartup >= nextNoise)
                {
                    nextNoise = Time.realtimeSinceStartup + P(2f);
                    s.EmitNoise(s.Player.Position, 30f, "tour");
                }
                yield return null;
            }
            Check(z.IsDead, $"Killed the infected with a stone axe after it came through the doorway ({swings} swings, survivor health {s.Player.Vitals.Health:0})");
            RemoveZombies(gc);
            s.Player.Vitals.Health = s.Player.Vitals.MaxHealth;
        }

        /// <summary>Fleeing, eating, a second survivor walking across the valley.</summary>
        private IEnumerator ColonyLife(GameController gc, Settlement town)
        {
            GameSession s = gc.Session;
            ColonistState mara = town.Mara;
            Vector3 at = mara.Position.ToUnity();
            Vector3 away = at - town.Site;
            away.y = 0f;
            Vector3 spawn = at + (away.sqrMagnitude > 0.01f ? away.normalized : Vector3.right) * 7f;
            ZombieState z = s.Zombies.Spawn(Ground(gc, spawn).ToSim(), "wanderer", s.Rng);
            z.Yaw = Mathf.Atan2(at.x - spawn.x, at.z - spawn.z) * Mathf.Rad2Deg; // looking her way, so it sees her
            float start = Time.realtimeSinceStartup, nextLog = start;
            bool fled = false;
            while (Time.realtimeSinceStartup - start < P(15f) && !fled && mara.Vitals.Health > 50f)
            {
                fled = mara.Status.StartsWith("Fleeing");
                if (Time.realtimeSinceStartup >= nextLog)
                {
                    nextLog += 1f;
                    LogZombie(gc, z);
                    LogColonist(gc, mara);
                }
                yield return null;
            }
            Check(fled, $"{mara.Name} flees from an infected that comes for her (infected {z.Mode}, her health {mara.Vitals.Health:0})");
            RemoveZombies(gc);
            yield return Seconds(1f);

            int potatoes = town.Crate.Storage.Count("potato");
            // A bowl of stew in the crate: the most filling food there, so she eats it and keeps the bowl.
            town.Crate.Storage.TryAdd("stew_bowl", 1);
            int bowls = mara.Carry.Count("bowl") + town.Crate.Storage.Count("bowl");
            mara.Vitals.Hunger = 20f; // tour shortcut: a hungry colonist
            Time.timeScale = 4f;
            start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < P(20f) && mara.Vitals.Hunger < 30f) yield return null;
            Time.timeScale = 1f;
            Check(mara.Vitals.Hunger >= 30f, $"{mara.Name} ate from the crate when hungry (hunger 20 -> {mara.Vitals.Hunger:0}, potatoes {potatoes} -> {town.Crate.Storage.Count("potato")})");
            yield return Seconds(1f);
            int kept = mara.Carry.Count("bowl") + town.Crate.Storage.Count("bowl");
            Check(town.Crate.Storage.Count("stew_bowl") == 0 && kept == bowls + 1 && mara.MoraleReasons.Exists(m => m.Reason == "a hot meal"),
                $"{mara.Name} ate the bowl of stew, a hot meal, and kept the bowl ({bowls} -> {kept} bowls)");

            Structure bed2 = null;
            yield return Construct(gc, "bed", town.Site + new Vector3(-3f, 0f, 2f), x => bed2 = x);
            ColonistState eli = s.World.Colonists.Values.FirstOrDefault(c => !c.Recruited);
            if (eli == null || bed2 == null)
            {
                Line("FAIL: no second survivor or bed");
                yield break;
            }
            Vector3 hideout = eli.Position.ToUnity();
            StandAndLook(gc, FreeSpotNear(gc, hideout, 1.6f), hideout);
            yield return Seconds(0.3f);
            OpResult joined = s.Recruit(eli.Id);
            Check(joined.Ok, $"Recruit {eli.Name}: {joined.Message}");
            float distance = Vector3.Distance(Flat(hideout), Flat(town.Site));
            Time.timeScale = 4f;
            start = Time.realtimeSinceStartup;
            nextLog = start;
            while (Time.realtimeSinceStartup - start < P(60f) && Vector3.Distance(Flat(eli.Position.ToUnity()), Flat(town.Site)) > 25f)
            {
                if (Time.realtimeSinceStartup >= nextLog)
                {
                    nextLog += 15f;
                    LogColonist(gc, eli);
                }
                yield return null;
            }
            Time.timeScale = 1f;
            Check(Vector3.Distance(Flat(eli.Position.ToUnity()), Flat(town.Site)) <= 25f, $"{eli.Name} walked {distance:0} m across the valley to the settlement ({Time.realtimeSinceStartup - start:0} s at 4x)");
            gc.SetTactical(true);
            gc.CameraRig.Tactical.Focus(town.Site, 20f);
            yield return Seconds(1.5f);
            yield return Capture("18_two_colonists");
            gc.SetTactical(false);
        }

        /// <summary>The next blow that lands on the shelter: whoever strikes it and the part that takes it, from beside them.</summary>
        private IEnumerator Battered(GameController gc, ZombieState z, List<Structure> shelter, string capture)
        {
            GameSession s = gc.Session;
            float Standing() => shelter.Sum(x => x.Health);
            void FilmBlow()
            {
                Vector3 from = z.Position.ToUnity(), part = shelter.OrderBy(x => Vec3.DistanceXZ(x.Position, z.Position)).First().Position.ToUnity();
                Vector3 back = Flat(from - part).normalized, chest = Vector3.up * 1.3f;
                FilmAt(gc, Vector3.Lerp(from, part, 0.4f) + chest, new[] { from + chest, part + back * 0.6f + chest, part + back * 0.6f + Vector3.up * 0.5f }, 4.4f, 1.7f, Bearing(back) + 65f, 50f, "The infected at the shelter");
            }

            FilmBlow();
            float stood = Standing(), until = Time.realtimeSinceStartup + P(12f), noise = 0f;
            while (Standing() >= stood && !z.IsDead && Time.realtimeSinceStartup < until)
            {
                if (Time.realtimeSinceStartup >= noise)
                {
                    noise = Time.realtimeSinceStartup + P(2f);
                    s.EmitNoise(s.Player.Position, 30f, "tour");
                }
                yield return null;
            }
            // It may have moved on to another part of it.
            FilmBlow();
            yield return Still(capture);
            Film(gc, false);
        }

        /// <summary>A generator and an electric pump on the lake shore filling bottles and irrigating a bed.</summary>
        private IEnumerator PumpOutpost(GameController gc, Settlement town)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            WorldLayout layout = s.World.Layout;
            Vector3 lake = layout.LakeCenter.ToUnity();
            Vector3 toTown = Flat(town.Site - lake).normalized;
            Vector3 shore = Ground(gc, lake + toTown * (layout.LakeRadius + 2f));
            Check(s.World.Tech.IsUnlocked("water_works"), "Machining gears unlocked Water Works");
            Structure pump = null, gen = null, plot = null;
            yield return Construct(gc, "water_pump", shore, x => pump = x);
            if (pump == null) yield break;
            yield return Construct(gc, "generator", pump.Position.ToUnity(), x => gen = x, 3f, 6f);
            yield return Construct(gc, "planter_bed", pump.Position.ToUnity(), x => plot = x, 4f, 9f);
            if (gen == null || plot == null) yield break;
            Check(s.World.HasPowerLink(gen.Id, pump.Id), "The pump connected itself to its generator");
            yield return Use(gc, pump, () => s.SetMachineRecipe(pump.Id, "pump_water"), "set the pump recipe");
            Grant(bag, "empty_bottle", 4);
            yield return Deposit(gc, pump, "empty_bottle", 4, pump.Machine.Input);
            Grant(bag, "fuel_can", 1);
            yield return Deposit(gc, gen, "fuel_can", 1, gen.Generator.Fuel);
            Grant(bag, "seed_potato", 1);
            yield return Use(gc, plot, () => s.PlantCrop(plot.Id), "plant at the pump");
            Time.timeScale = 4f;
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < P(15f) && (pump.Machine.Output.Count("water_bottle") == 0 || !plot.Crop.Irrigated)) yield return null;
            Time.timeScale = 1f;
            Check(pump.Machine.Output.Count("water_bottle") > 0, $"The powered pump filled {pump.Machine.Output.Count("water_bottle")} bottles ({UiKit.StatusText(pump.Machine)})");
            Check(plot.Crop.Irrigated && plot.Crop.Water >= 99f, $"The pump irrigates the planter bed {Vector3.Distance(Flat(pump.Position.ToUnity()), Flat(plot.Position.ToUnity())):0.0} m away (water {plot.Crop.Water:0})");
            // All three of them, with the lake behind them if there is a clear view from the land.
            Vector3[] outpost = { Over(gc, pump), Over(gc, gen), Over(gc, plot) };
            Vector3 amid = (outpost[0] + outpost[1] + outpost[2]) / 3f;
            float wide = outpost.Max(p => Flat(p - amid).magnitude);
            FilmAt(gc, amid, outpost, 4.5f + wide * 1.5f, 2.3f, Bearing(toTown), 52f, "The pump outpost");
            yield return Seconds(1f);
            yield return Capture("19_pump_outpost");
            Film(gc, false);

            // A bottle filled at the lake from the backpack (kneeling at the water), then treated with a tablet: safe
            // water without a fire.
            // An empty canteen (or, without one, the first empty vessel of its size).
            string vessel = s.Content.Items.Contains("canteen") ? "canteen" : null;
            if (vessel == null)
                foreach (ItemDefinition d in s.Content.Items.All)
                    if (d.Fluid != null && d.Tool == null && string.IsNullOrEmpty(d.Fluid.StartsWith) && d.Fluid.AcceptsGroup("water")
                        && d.Fluid.CapacityMl >= 500 && d.Fluid.CapacityMl <= 1000 && (vessel == null || string.CompareOrdinal(d.Id, vessel) < 0)) vessel = d.Id;
            // The water's edge on that bearing: the shore shelves, so the water ends inside the lake's nominal radius.
            Vector3 side = Quaternion.Euler(0f, 25f, 0f) * toTown;
            float waterEnds = layout.LakeRadius;
            for (float r = 0f; r <= layout.LakeRadius + 2f; r += 0.25f)
                if (!layout.IsWater(layout.LakeCenter.X + side.x * r, layout.LakeCenter.Z + side.z * r))
                {
                    waterEnds = r;
                    break;
                }
            Vector3 edge = Ground(gc, lake + side * (waterEnds + 0.8f));
            Grant(bag, vessel, 1);
            Grant(bag, "water_purification_tablets", 1);
            int bottle = SlotOf(bag, vessel);
            yield return AtTheShore(gc, edge, lake, vessel);
            s.Player.NextActionTime = 0;
            OpResult treat = s.ItemUse.Purify(SlotOf(bag, "water_purification_tablets"));
            Check(treat.Ok && FluidRules.FluidOf(bag.GetSlot(bottle)) == "water", $"Tablets made the lake water safe without a fire: {treat.Message}");
            bag.TryRemove(vessel, 1);
            bag.TryRemove("water_purification_tablets", 1);
        }

        /// <summary>Poles and cables, a battery bank, three workshops and a lamp shed at night on battery power.</summary>
        private IEnumerator PowerGrid(GameController gc, Settlement town)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            Structure gen = town.Gen;
            Vector3 g = gen.Position.ToUnity();
            Structure pole = null, farLamp = null, battery = null;
            yield return Construct(gc, "power_pole", g + new Vector3(-9f, 0f, 0f), x => pole = x, 0f, 4f);
            if (pole != null) yield return Construct(gc, "lamp", pole.Position.ToUnity() + new Vector3(-9f, 0f, 0f), x => farLamp = x, 0f, 4f);
            if (pole == null || farLamp == null) yield break;
            yield return Seconds(0.5f);
            Check(SameGrid(s, gen, farLamp), $"A power pole carries the generator's grid to a lamp {Vector3.Distance(g, farLamp.Position.ToUnity()):0} m away");
            OpResult cut = s.DisconnectPower(pole.Id, farLamp.Id);
            yield return Seconds(0.5f);
            Check(cut.Ok && !SameGrid(s, gen, farLamp), "Cutting the cable isolates the lamp: " + cut.Message);
            OpResult linked = s.ConnectPower(pole.Id, farLamp.Id);
            yield return Seconds(0.5f);
            Check(linked.Ok && SameGrid(s, gen, farLamp), "Reconnecting the cable: " + linked.Message);

            yield return Construct(gc, "battery_bank", g, x => battery = x, 2.5f, 7f);
            var shops = new List<Structure> { town.Shop };
            for (int i = 0; i < 2; i++) yield return Construct(gc, "workshop", g, x => shops.Add(x), 3.5f, 8f);
            if (battery == null || shops.Count < 3) yield break;
            yield return Seconds(0.5f); // the grid is recomputed on the next power tick
            Check(SameGrid(s, gen, battery) && shops.All(x => SameGrid(s, gen, x)), "The battery bank and three workshops share the generator's grid");
            foreach (Structure shop in shops)
            {
                yield return Use(gc, shop, () => s.SetMachineRecipe(shop.Id, "gears"), "set a workshop recipe");
                Grant(bag, "iron_ingot", 20);
                yield return Deposit(gc, shop, "iron_ingot", 20, shop.Machine.Input);
            }
            Grant(bag, "fuel_can", 2);
            yield return Deposit(gc, gen, "fuel_can", 2, gen.Generator.Fuel);
            Time.timeScale = 4f;
            yield return Seconds(12f);
            Time.timeScale = 1f;
            Check(battery.Battery.StoredJoules > 1000.0, $"Surplus generator power charged the battery ({battery.Battery.StoredJoules / 1000.0:0} kJ)");

            SkipTo(gc, 21.0);
            yield return Seconds(1f);
            foreach (Structure shop in shops) TopUp(shop, "iron_ingot", 10);
            s.ToggleEnabled(gen.Id);
            yield return Seconds(1.5f);
            bool shopsRun = shops.All(x => x.Power.Powered);
            bool lampShed = town.Lamp.Power.Reason.StartsWith("Insufficient power");
            Check(shopsRun && lampShed, $"Generator off at night: the battery runs the three workshops ({shops.Count(x => x.Power.Powered)}/3 powered) and the lamp is shed first ({town.Lamp.Power.Reason})");
            gc.SetTactical(true);
            gc.CameraRig.Tactical.Focus(g, 20f);
            gc.Tactical.Select(town.Lamp.Id);
            yield return Seconds(1.5f);
            yield return Capture("20_power_shedding");
            s.ToggleEnabled(gen.Id);
            yield return Seconds(1.5f);
            // "Powered" here means nothing is denied power: a workshop that has used up its ingots
            // goes idle and draws nothing, which is fine (slow machines simulate more time per wait).
            string shopStates = string.Join(", ", shops.Select(x => $"{x.Machine.Status}/{x.Power.Reason}"));
            Check(town.Lamp.Power.Powered && shops.All(x => x.Power.Powered || x.Machine.Status != MachineStatus.MissingPower),
                $"Generator back on: everything powered (workshops: {shopStates}; lamp: {town.Lamp.Power.Reason}; generator enabled {gen.Enabled}, {gen.Generator.Status}, fuel {Units(gen.Generator.Fuel)} items, buffer {gen.Generator.BufferJoules / 1000:0} kJ)");
            gc.Tactical.Select(EntityId.None);
            gc.SetTactical(false);
        }

        /// <summary>
        /// Marks a gathering area over trees near the settlement in the strategic view, puts a stone axe in
        /// the crate, and watches a colonist fetch it, chop, and bring the logs and the axe back.
        /// </summary>
        private IEnumerator Gathering(GameController gc, Settlement town)
        {
            GameSession s = gc.Session;
            SkipTo(gc, 10.0);
            Vec3 site = town.Site.ToSim();
            ResourceNodeState tree = s.World.ResourceNodes.Values
                .Where(n => n.DefId.StartsWith("tree_") && !n.Depleted && s.World.Exploration.IsRevealed(n.Position.X, n.Position.Z))
                .OrderBy(n => Vec3.DistanceXZ(n.Position, site)).FirstOrDefault();
            if (tree == null)
            {
                Line("FAIL: no explored tree near the settlement to gather");
                yield break;
            }
            OpResult marked = s.AddWorkZone(tree.Position, 10f, out WorkZone zone);
            if (!marked.Ok)
            {
                Line("FAIL: marking a gathering area: " + marked.Message);
                yield break;
            }
            s.SetZoneGather(zone.Id, GatherKinds.Stone | GatherKinds.Fiber | GatherKinds.Food, false);
            Inventory bag = s.Player.Inventory;
            Grant(bag, "stone_axe", 1);
            yield return Deposit(gc, town.Crate, "stone_axe", 1, town.Crate.Storage);
            int woodBefore = town.Crate.Storage.Count("wood");
            gc.SetTactical(true);
            gc.CameraRig.Tactical.Focus(zone.Center.ToUnity(), 0f);
            yield return Seconds(2.5f);
            yield return Capture("20b_gathering_area");
            gc.SetTactical(false);

            Time.timeScale = 4f;
            ColonistState worker = null;
            bool shot = false;
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < P(40f) && !(town.Crate.Storage.Count("wood") > woodBefore && town.Crate.Storage.Count("stone_axe") == 1))
            {
                worker = worker ?? s.World.Colonists.Values.FirstOrDefault(c => c.Recruited && c.CurrentJob.IsValid && s.World.Jobs.TryGetValue(c.CurrentJob, out Job j) && j.Type == JobType.Gather && j.Stage == HaulStage.ToDestination);
                if (!shot && worker != null && worker.Activity == ColonistActivity.Working)
                {
                    shot = true;
                    Time.timeScale = 1f;
                    // From above: the trees around a gatherer hide them from a shoulder camera.
                    gc.SetTactical(true);
                    gc.CameraRig.Tactical.Focus(worker.Position.ToUnity(), 18f);
                    yield return Seconds(1.5f);
                    yield return Capture("20c_gatherer_at_work");
                    gc.SetTactical(false);
                    Time.timeScale = 4f;
                }
                yield return null;
            }
            Time.timeScale = 1f;
            // The survivor keeps their own stone axe; count the settlement's (storage and colonists' packs).
            int units = s.World.AllInventories.Where(inv => inv != bag).Sum(inv => inv.Count("stone_axe"));
            Check(town.Crate.Storage.Count("wood") > woodBefore && town.Crate.Storage.Count("stone_axe") == 1 && units == 1,
                $"{worker?.Name ?? "A colonist"} fetched the axe, chopped in the gathering area and brought logs ({woodBefore} -> {town.Crate.Storage.Count("wood")}) and the axe back to the crate ({units} in the settlement)");
            s.RemoveWorkZone(zone.Id);
        }

        /// <summary>
        /// Rain over the settlement, a thunderstorm whose lightning breaks an exposed conductor (repaired
        /// with a hammer) until a lightning rod takes the strikes, then a cold snap that a campfire beats.
        /// </summary>
        private IEnumerator WeatherScene(GameController gc, Settlement town)
        {
            GameSession s = gc.Session;
            WeatherSystem weather = s.Weather;
            Inventory bag = s.Player.Inventory;
            weather.Enabled = true;
            SkipTo(gc, 14.0);

            weather.ForceFront(WeatherKind.Rain, 3, true);
            s.World.Structures.TryGetValue(town.Plot, out Structure plot);
            if (plot?.Crop != null) plot.Crop.Water = 0f;
            StandAndLook(gc, town.Site + new Vector3(-9f, 0f, -7f), town.Site);
            yield return Seconds(3f);
            yield return Capture("21a_rain");
            yield return MeasureFrames("rain at the settlement", 3f);
            Check(s.WeatherNow.Rain > 0.5f && (plot?.Crop == null || plot.Crop.Water > 0f),
                $"Rain falls ({s.WeatherNow.Rain:0.00}) and waters the planter bed in the open (soil water {plot?.Crop?.Water ?? -1f:0.0})");

            // An umbrella held up in the rain keeps its chill off the survivor.
            int handBefore = s.Player.SelectedHotbar;
            int umbrellaHand = PlayerState.HotbarSize - 1;
            if (!bag.GetSlot(umbrellaHand).IsEmpty) bag.MoveSlot(umbrellaHand, bag.FirstEmptySlot());
            s.Player.SelectedHotbar = umbrellaHand;
            yield return Seconds(0.6f);
            float bare = s.Player.FeltTemperatureC;
            Grant(bag, "umbrella", 1);
            int umbrellaAt = SlotOf(bag, "umbrella");
            if (umbrellaAt >= 0 && umbrellaAt != umbrellaHand) bag.MoveSlot(umbrellaAt, umbrellaHand);
            yield return Seconds(0.6f);
            float under = s.Player.FeltTemperatureC;
            StandAndLook(gc, town.Site + new Vector3(-9f, 0f, -7f), town.Site);
            yield return Seconds(0.3f);
            yield return Capture("21a2_an_umbrella_in_the_rain");
            bool overhead = gc.Player.Rig.HoldsUmbrellaUp && gc.Player.Rig.Hand.position.y > gc.Player.transform.position.y + 1.1f;
            Check(!s.Player.Sheltered && under > bare && overhead,
                $"An umbrella held up in the rain keeps its chill off: {bare:0.0} °C felt without it, {under:0.0} °C under it" +
                (overhead ? ", held open over the head" : $" (not held open overhead: the hand {gc.Player.Rig.Hand.position.y - gc.Player.transform.position.y:0.00} m up)"));
            bag.TryRemove("umbrella", 1);
            s.Player.SelectedHotbar = handBefore;

            weather.ForceFront(WeatherKind.Storm, 3, true);
            // Watch the grid's conductors from a distance, so a strike on them is in the picture.
            Vector3 g = town.Gen.Position.ToUnity();
            StandAndLook(gc, g + new Vector3(-6f, 0f, -24f), g + Vector3.up * 3f);
            yield return Seconds(1f);
            LightningStruck first = null;
            Structure struck = null;
            for (int i = 0; i < 150 && struck == null; i++)
            {
                LightningStruck e = weather.Strike();
                if (e.StructureId.IsValid && !e.AbsorbedByRod)
                {
                    Structure target = s.World.Structures[e.StructureId];
                    if (first == null)
                    {
                        first = e;
                        yield return FilmStroke(gc, e, "21b_lightning_strike");
                        BuildingDefinition d = s.Content.Building(target.DefId);
                        Check(target.Health >= d.MaxHealth * (1f - WeatherTuning.StrikeDamageFraction) - 0.5f,
                            $"A first strike damages the exposed {d.Name} ({target.Health:0}/{d.MaxHealth:0})");
                    }
                    if (s.Content.Building(target.DefId).IsBroken(target.Health)) struck = target;
                }
                yield return Seconds(0.12f);
            }
            if (struck == null)
            {
                Line("FAIL: no lightning strike broke anything in the settlement in 150 tries");
                weather.Hold(WeatherKind.Clear);
                yield break;
            }
            BuildingDefinition struckDef = s.Content.Building(struck.DefId);
            yield return Seconds(1f);
            Check(struckDef.IsBroken(struck.Health) && s.World.Structures.ContainsKey(struck.Id),
                $"A second strike broke the exposed {struckDef.Name} without destroying it ({struck.Health:0}/{struckDef.MaxHealth:0}; {struck.Power?.Reason ?? struck.Generator?.Status})");
            if (bag.Count("hammer") == 0) Grant(bag, "hammer", 1);
            foreach (ItemAmount a in s.Construction.RepairCost(struck)) Grant(bag, a.ItemId, a.Quantity);
            yield return Use(gc, struck, () => s.Repair(struck.Id), $"repair the {struckDef.Name}");
            yield return Seconds(1f);
            Check(!struckDef.IsBroken(struck.Health) && (struck.Power == null || !struck.Power.Reason.StartsWith("Broken")),
                $"Repaired with a hammer, the {struckDef.Name} works again ({struck.Health:0}/{struckDef.MaxHealth:0}; {struck.Power?.Reason})");

            Structure rod = null;
            yield return Construct(gc, "lightning_rod", struck.Position.ToUnity(), x => rod = x, 2f, 6f);
            if (rod != null)
            {
                float radius = s.Content.Building("lightning_rod").LightningRod.Radius;
                int toRod = 0, unprotected = 0;
                bool filmed = false;
                for (int i = 0; i < 25; i++)
                {
                    LightningStruck e = weather.Strike();
                    if (e.StructureId.IsValid && e.AbsorbedByRod) toRod++;
                    else if (e.StructureId.IsValid && Vec3.DistanceXZ(s.World.Structures[e.StructureId].Position, rod.Position) <= radius) unprotected++;
                    if (e.StructureId == rod.Id && !filmed)
                    {
                        filmed = true;
                        yield return FilmStroke(gc, e, "21c_lightning_rod");
                    }
                    yield return Seconds(0.15f);
                }
                Check(toRod > 0 && unprotected == 0, $"The lightning rod took {toRod} strikes; {unprotected} hit structures within its {radius:0} m");
            }

            weather.ForceFront(WeatherKind.Clear, 8, true);
            weather.ForceColdSnap(8);
            SkipTo(gc, 19.5);
            Vector3 camp = FreeSpotNear(gc, town.Site + new Vector3(8f, 0f, -10f), 0f);
            StandAndLook(gc, camp, town.Site);
            yield return Seconds(1f);
            float outdoors = s.Player.FeltTemperatureC;
            Check(s.WeatherNow.ColdSnap > 0.9f && outdoors < 0f, $"A cold snap brings frost ({s.WeatherNow.OutdoorC:0} °C, the survivor feels {outdoors:0} °C in the open)");
            Structure fire = null;
            yield return Construct(gc, "campfire", camp, x => fire = x, 1.5f, 4f);
            if (fire != null)
            {
                Grant(bag, "wood", 6);
                yield return Deposit(gc, fire, "wood", 6, fire.Heater.Fuel);
                StandAndLook(gc, fire.Position.ToUnity() + new Vector3(1.3f, 0f, 0.6f), fire.Position.ToUnity());
                Check(!fire.Enabled && !fire.Heater.Lit, $"The new campfire is laid with wood but not lit: it takes a flame ({fire.Heater.Status})");
                // Lit by hand: the survivor crouches and strikes a match (a match can go out; strike again).
                int boxes = bag.Count("matchbox");
                Grant(bag, "matchbox", 1);
                bool kneeled = false;
                for (int tries = 0; tries < 6 && !fire.Enabled; tries++)
                {
                    OpResult strike = gc.LightFire(fire.Id);
                    if (!strike.Ok && strike.Code != "busy") Line("Lighting the campfire: " + strike.Message);
                    if (strike.Ok && !kneeled)
                    {
                        yield return HandsAtTheFire(gc, fire.Position.ToUnity(), "21c2_lighting_the_campfire");
                        kneeled = true;
                    }
                    // Up to the fire, down and struck: then it burns, or the match went out.
                    yield return Until(() => gc.Player.Rig.Action == BodyAction.None, 5f);
                    yield return Seconds(0.3f);
                }
                Check(fire.Enabled, $"The survivor crouched and lit the campfire with matches ({bag.Count("matchbox")} box left)");
                // The box goes back so the backpack is as the later scenes expect.
                for (int i = 0; i < bag.SlotCount && bag.Count("matchbox") > boxes; i++)
                    if (bag.GetSlot(i).ItemId == "matchbox") bag.TakeFromSlot(i, 1);
                yield return Seconds(1.5f);
                Check(fire.Heater.Lit && s.Player.FeltTemperatureC > 10f, $"The campfire burns ({fire.Heater.Status}) and warms the survivor to {s.Player.FeltTemperatureC:0} °C");
                // Recipe outputs can wait indefinitely in a full backpack. Stow the settlement gear before cooking.
                var kitchenGear = MakeRoom(s, bag, town.Crate.Storage, 12f, 12);
                Grant(bag, "potato", 1);
                OpResult cook = s.Craft("bake_potato");
                // The recipe takes 6 s of game time; wait for it rather than for a fixed real time.
                float bake = Time.realtimeSinceStartup + P(90f);
                while (cook.Ok && s.Player.Crafting.Jobs.Count > 0 && Time.realtimeSinceStartup < bake && bag.Count("baked_potato") == 0) yield return null;
                Check(cook.Ok && bag.Count("baked_potato") > 0, $"A potato bakes over the fire ({cook.Message})");
                yield return KitchenScene(gc, fire);
                foreach (ItemAmount item in kitchenGear) InventoryTransfers.TryTransfer(town.Crate.Storage, bag, item.ItemId, item.Quantity);
                SkipTo(gc, 21.0);
                StandAndLook(gc, fire.Position.ToUnity() + new Vector3(-4f, 0f, -3f), fire.Position.ToUnity());
                yield return Seconds(1.5f);
                yield return Capture("21d_cold_snap_campfire");
            }
            weather.Hold(WeatherKind.Clear);
        }

        private IEnumerator DeathAndRespawn(GameController gc)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            int carried = Units(bag);
            s.DamagePlayer(1000f, "the tour");
            yield return Seconds(1.5f);
            Check(gc.IsDead, "The survivor died");
            yield return Capture("22_death_screen");
            WorldDrop drop = s.World.Drops.Values.FirstOrDefault(d => d.IsBelongings);
            Check(drop != null && Units(drop.Contents) == carried && Units(bag) == 0, $"All {carried} carried items were dropped where the survivor fell");
            OpResult respawned = s.Respawn();
            if (respawned.Ok) gc.OnRespawned();
            Check(respawned.Ok, "Respawn: " + respawned.Message);
            for (float until = Time.realtimeSinceStartup + P(60f); gc.Respawning && Time.realtimeSinceStartup < until;) yield return null;
            yield return Seconds(1.5f);
            if (drop == null) yield break;
            Vector3 dropAt = drop.Position.ToUnity();
            Vector3 p = gc.Player.transform.position;
            var onMap = new List<UI.MapSymbol>();
            UI.MapSymbols.Collect(gc, false, onMap);
            Check(onMap.Any(x => x.Kind == UI.MapSymbolKind.Belongings && x.Ref == drop.Id), "The map and the minimap mark where the belongings lie");
            gc.CameraRig.Look(Mathf.Atan2(dropAt.x - p.x, dropAt.z - p.z) * Mathf.Rad2Deg, 4f);
            yield return Seconds(1f);
            yield return Capture("23_belongings_beacon");
            Line($"Respawned {Vector3.Distance(Flat(p), Flat(dropAt)):0} m from the belongings");
            StandAndLook(gc, FreeSpotNear(gc, dropAt, 1.2f), dropAt);
            yield return Seconds(0.3f);
            OpResult picked = s.PickUpDrop(drop.Id);
            Check(picked.Ok && Units(bag) == carried, $"Recovered the belongings: {picked.Message}");
        }

        private static UnityEngine.AI.NavMeshPathStatus PathStatus(Vector3 from, Vector3 to)
        {
            if (!UnityEngine.AI.NavMesh.SamplePosition(from, out UnityEngine.AI.NavMeshHit a, 1.5f, UnityEngine.AI.NavMesh.AllAreas) ||
                !UnityEngine.AI.NavMesh.SamplePosition(to, out UnityEngine.AI.NavMeshHit b, 1.5f, UnityEngine.AI.NavMesh.AllAreas))
                return UnityEngine.AI.NavMeshPathStatus.PathInvalid;
            var path = new UnityEngine.AI.NavMeshPath();
            UnityEngine.AI.NavMesh.CalculatePath(a.position, b.position, UnityEngine.AI.NavMesh.AllAreas, path);
            return path.status;
        }

        private static bool SameGrid(GameSession s, Structure a, Structure b)
        {
            var net = s.Power.NetworkOf(a.Id);
            return net != null && net.Members.Contains(b.Id);
        }

        private static void RemoveZombies(GameController gc)
        {
            foreach (EntityId id in gc.Session.World.Zombies.Keys.ToList()) gc.Session.World.Zombies.Remove(id);
            gc.Session.World.MarkChanged();
        }

        private static int Units(Inventory inv)
        {
            int n = 0;
            for (int i = 0; i < inv.SlotCount; i++) n += inv.GetSlot(i).Quantity;
            return n;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private static string SaveFolderSnapshot()
        {
            if (!Directory.Exists(GameBootstrap.SaveDirectory)) return "";
            return string.Join("|", Directory.GetFiles(GameBootstrap.SaveDirectory).OrderBy(f => f, StringComparer.Ordinal)
                .Select(f => $"{Path.GetFileName(f)}@{File.GetLastWriteTimeUtc(f).Ticks}"));
        }

        // ================================================================== helpers

        private static void SkipTo(GameController gc, double hour)
        {
            SimulationClock clock = gc.Session.World.Clock;
            clock.Advance((hour / 24.0 - clock.TimeOfDay01 + 1.0) % 1.0 * clock.DayLengthSeconds);
        }

        private void LogRendering()
        {
            var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            object Prop(string name) => rp?.GetType().GetProperty(name)?.GetValue(rp);
            Light sun = RenderSettings.sun;
            Line($"Quality '{QualitySettings.names[QualitySettings.GetQualityLevel()]}', pipeline '{rp?.name}', main light shadows {Prop("supportsMainLightShadows")}, " +
                 $"shadow distance {Prop("shadowDistance")}, cascades {Prop("shadowCascadeCount")}, atlas {Prop("mainLightShadowmapResolution")}, " +
                 $"render scale {Prop("renderScale")}, VSync {QualitySettings.vSyncCount}, target {GameCadence.Target}");
            Line($"Engine timer target {Application.targetFrameRate}, gameplay limit {GameCadence.Target}");
            Line($"Adaptive 3D scaling active {_boot.AdaptiveScaleActive}, forced fixed {_boot.FixedTourScale}");
            Line($"Incremental GC {UnityEngine.Scripting.GarbageCollector.isIncremental}, slice " +
                 $"{UnityEngine.Scripting.GarbageCollector.incrementalTimeSliceNanoseconds} ns");
            Line(sun == null ? "No RenderSettings.sun" : $"Sun: enabled {sun.enabled}, intensity {sun.intensity:0.00}, shadows {sun.shadows}, rotation {sun.transform.eulerAngles}");
        }

        private void ZombieSpawnNear(GameController gc, float distance, string archetype)
        {
            Vector3 p = gc.Player.transform.position + gc.Player.transform.forward * distance;
            p.y = gc.GroundHeight(p);
            gc.Session.Zombies.Spawn(p.ToSim(), archetype, gc.Session.Rng);
        }

        private IEnumerator EffectLoad(GameController gc)
        {
            SkipTo(gc, 15.5);
            yield return Seconds(2f);
            Transform camera = gc.CameraRig.Camera.transform;
            Vector3 centre = camera.position + camera.forward * 3f;
            yield return MeasureFrames("quiet camp before effects", 4f);
            int initial = Effekseer.EffekseerSystem.restInstanceCount;
            Check(WorldEffects.Smoke(centre, camera.position, 1f) && WorldEffects.Sparks(centre, camera.position),
                "Smoke was let go, and embers acquired a handle from the particle pool");
            Check(!WorldEffects.Smoke(centre + Vector3.up * 120f, camera.position, 1f),
                "No smoke is made where nobody can see it");
            yield return Seconds(0.22f);
            yield return Capture("02e_smoke_and_embers");
            int accepted = 0;
            float next = 0f;
            yield return MeasureFrames("camp with repeated pooled effects", 4f, () =>
            {
                if (Time.unscaledTime < next) return;
                next = Time.unscaledTime + 0.1f;
                for (int i = -2; i <= 2; i++)
                {
                    Vector3 source = centre + camera.right * (i * 0.7f);
                    if (WorldEffects.Smoke(source, camera.position, 1f)) accepted++;
                    if (WorldEffects.Sparks(source, camera.position)) accepted++;
                }
            });
            Line($"Effects stress accepted {accepted} bursts in four seconds, {Effekseer.EffekseerSystem.restInstanceCount} free particle instances after emission");
            yield return Seconds(3f);
            int recovered = Effekseer.EffekseerSystem.restInstanceCount;
            Check(accepted > 0 && recovered >= initial, $"Particle capacity recovered from the stress run ({initial} before, {recovered} free after)");
        }

        private List<float> _wallFrames;
        private double _lastWallFrame, _lateFrame;
        private float _longestUpdate, _longestRemainder, _peakStreaming, _frameStreaming;
        private int _at85, _at75;
        private int _collectionAtUpdate, _lateCollections, _lateUpdates, _lateStreaming, _focusedSamples;
        private double _longest, _updatePart, _beforeClock, _loopGap, _waitPart, _requestedPart, _afterClock;
        private int _worstIndex, _sharing;
        private bool _timed, _collected;

        // Check every possible run of 60 consecutive intervals, including
        // those straddling a whole second. Zero means the sample is too short.
        internal static double SlowestSixty(List<float> frames)
        {
            double sum = 0, longest = 0;
            for (int i = 0; i < frames.Count; i++)
            {
                sum += frames[i];
                if (i >= 60) sum -= frames[i - 60];
                if (i >= 59 && sum > longest) longest = sum;
            }
            return longest;
        }

        private void LateUpdate()
        {
            if (_wallFrames == null) return;
            _lateFrame = Time.realtimeSinceStartupAsDouble;
            _frameStreaming = _boot.Game != null ? _boot.Game.StreamingThisFrameMs : 0f;
            _peakStreaming = Mathf.Max(_peakStreaming, _frameStreaming);
        }

        private void BeginFrameSample(List<float> samples)
        {
            _wallFrames = samples;
            _lastWallFrame = double.NaN;
            _longestUpdate = _longestRemainder = _peakStreaming = _frameStreaming = 0;
            _lateCollections = _lateUpdates = _lateStreaming = _focusedSamples = 0;
            _at85 = _at75 = 0;
            _longest = 0;
            _sharing = 0;
        }

        private void Update()
        {
            if (_wallFrames == null) return;
            double now = Time.realtimeSinceStartupAsDouble;
            int collections = GC.CollectionCount(0);
            if (!double.IsNaN(_lastWallFrame))
            {
                float duration = (float)((now - _lastWallFrame) * 1000.0);
                _wallFrames.Add(duration);
                if (GameCadence.SharedInterval) _sharing++;
                if (duration > _longest)
                {
                    _longest = duration;
                    _worstIndex = _wallFrames.Count;
                    _updatePart = (_lateFrame - _lastWallFrame) * 1000;
                    _collected = collections != _collectionAtUpdate;
                    _timed = GameCadence.Entered >= _lateFrame && GameCadence.Released <= now;
                    if (_timed)
                    {
                        _beforeClock = (GameCadence.Entered - _lateFrame) * 1000;
                        _loopGap = GameCadence.LoopEnd >= _lateFrame && GameCadence.LoopEnd <= GameCadence.Entered
                            ? (GameCadence.Entered - GameCadence.LoopEnd) * 1000 : -1;
                        _waitPart = (GameCadence.Released - GameCadence.Entered) * 1000;
                        _requestedPart = GameCadence.RequestedMs;
                        _afterClock = (now - GameCadence.Released) * 1000;
                    }
                }
                if (Application.isFocused) _focusedSamples++;
                if (_boot.RenderScaleFactor == .75f) _at75++;
                else if (_boot.RenderScaleFactor == .85f) _at85++;
                // Attribute the slow frame itself. Independent peaks may be hundreds
                // of frames apart. Correlated events can overlap and do not imply cause.
                if (duration > 25f)
                {
                    if (collections != _collectionAtUpdate) _lateCollections++;
                    if (_lateFrame - _lastWallFrame >= now - _lateFrame) _lateUpdates++;
                    if (_frameStreaming >= 2f) _lateStreaming++;
                }
                _longestUpdate = Mathf.Max(_longestUpdate, (float)((_lateFrame - _lastWallFrame) * 1000.0));
                _longestRemainder = Mathf.Max(_longestRemainder, (float)((now - _lateFrame) * 1000.0));
            }
            _collectionAtUpdate = collections;
            _lastWallFrame = now;
        }

        private IEnumerator MeasureFrames(string label, float seconds, Action frameAction = null)
        {
            // Reserve enough room for the long observation before timing starts.
            int capacity = Mathf.Clamp(Mathf.CeilToInt(seconds * 180f), 1024, 32768);
            var ms = new List<float>(capacity);
            var cpu = new List<double>(capacity);
            var gpu = new List<double>(capacity);
            var main = new List<double>(capacity);
            var drawSamples = new List<long>(capacity);
            var triangleSamples = new List<long>(capacity);
            var timing = new FrameTiming[1];
            using var draws = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Draw Calls Count");
            using var triangles = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Triangles Count");
            using var gcAlloc = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame");
            using var gfx = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "Gfx Used Memory");
            int collections = GC.CollectionCount(0);
            long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
            float start = Time.realtimeSinceStartup, end = start + seconds;
            BeginFrameSample(ms);
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                frameAction?.Invoke();
                // Some render counters read zero or twice the usual count on one
                // frame. Keep the end reading and report medians across the sample.
                if (draws.Valid && draws.Count > 0 && draws.LastValue > 0) drawSamples.Add(draws.LastValue);
                if (triangles.Valid && triangles.Count > 0 && triangles.LastValue > 0) triangleSamples.Add(triangles.LastValue);
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, timing) == 1)
                {
                    if (timing[0].cpuFrameTime > 0) cpu.Add(timing[0].cpuFrameTime);
                    if (timing[0].gpuFrameTime > 0) gpu.Add(timing[0].gpuFrameTime);
                    if (timing[0].cpuMainThreadFrameTime > 0) main.Add(timing[0].cpuMainThreadFrameTime);
                }
            }
            _wallFrames = null;
            int collected = GC.CollectionCount(0) - collections;
            double frameEnd = Time.realtimeSinceStartupAsDouble;
            double longestRun = SlowestSixty(ms);
            ms.Sort();
            if (ms.Count == 0) yield break;
            if (longestRun > 0) Line($"Slowest 60 at {label}: {longestRun:F2} ms");
            Line($"Render pressure at {label}: {_sharing} of {ms.Count} intervals at the 80 fps limit");
            string parts = _timed ? $"before timer {_beforeClock:F2}, wait {_waitPart:F2} (requested {_requestedPart:F2}), after timer {_afterClock:F2}" : "timer unavailable";
            Line($"Worst interval at {label} (ms): #{_worstIndex}, total {_longest:F2}, update {_updatePart:F2}, {parts}, collection {_collected}, precise timer {GameCadence.Precise}");
            if (_timed && _loopGap >= 0)
                Line($"Before timer at {label} (ms): engine tail {_beforeClock - _loopGap:F2}, between loops {_loopGap:F2}, timer interruptions since launch {GameCadence.TimerInterruptions}");
            Line($"Frame peaks at {label} · Update to LateUpdate {_longestUpdate:F2} ms, LateUpdate to next Update {_longestRemainder:F2} ms");
            // Each interval spans two Update calls, including frames spent waiting on the render thread.
            float fps = ms.Count / Mathf.Max(0.001f, (float)frameEnd - start);
            Line($"Wall frame time at {label}: avg {ms.Average():0.0} ms, p95 {ms[(int)(ms.Count * 0.95f)]:0.0} ms, p50 {ms[ms.Count / 2]:0.0} ms, p99 {ms[(int)(ms.Count * 0.99f)]:0.0} ms, worst {ms[ms.Count - 1]:0.0} ms over {ms.Count} frames ({fps:0} fps by the clock)");
            string Counter(Unity.Profiling.ProfilerRecorder counter) => counter.Valid && counter.Count > 0 ? counter.LastValue.ToString() : "unavailable";
            long mainBytes = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;
            string allocation = mainBytes > 0 ? $"{mainBytes / Mathf.Max(1, ms.Count)} bytes/frame" : "unavailable";
            Line($"Frame budgets at {label}: over 16.67 ms {ms.Count(x => x > 1000f / 60)}, over 25 ms {ms.Count(x => x > 25)}, over 50 ms {ms.Count(x => x > 50)}, collections {collected}, peak scenery {_peakStreaming:F2} ms, peak GPU {(gpu.Count > 0 ? gpu.Max().ToString("F2") : "unavailable")} ms");
            Line($"Focused at {label}: {_focusedSamples} of {ms.Count} sampled frames");
            Line($"3D scale at {label}: full {ms.Count - _at85 - _at75}, 85% {_at85}, 75% {_at75}");
            Line($"Slow frames at {label} (>25 ms): collection count changed {_lateCollections}, " +
                 $"majority between Update and LateUpdate {_lateUpdates}, scenery at least 2 ms {_lateStreaming}");
            gpu.Sort();
            string gpu95 = gpu.Count > 0 ? gpu[(int)(gpu.Count * .95f)].ToString("F2") : "unavailable";
            string Median(List<long> values)
            {
                if (values.Count == 0) return "unavailable";
                values.Sort();
                return values[values.Count / 2].ToString();
            }
            Line($"Render samples at {label}: GPU p95 {gpu95} ms of {gpu.Count}, median draws {Median(drawSamples)} of {drawSamples.Count}, median triangles {Median(triangleSamples)} of {triangleSamples.Count}");
            ulong textureBytes = Texture.currentTextureMemory;
            long driverBytes = UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver();
            string driver = driverBytes > 0 ? $"{driverBytes / 1048576} MiB" : "unavailable";
            Line($"Memory at {label}: main-thread managed allocation {allocation}, current textures {textureBytes / 1048576} MiB, graphics driver {driver}");
            Line($"Last frame at {label}: draw calls {Counter(draws)}, triangles {Counter(triangles)}, GC bytes {Counter(gcAlloc)}, graphics bytes {Counter(gfx)}");
            var bodies = FindObjectsByType<Rigidbody>(FindObjectsSortMode.None);
            var agents = FindObjectsByType<UnityEngine.AI.NavMeshAgent>(FindObjectsSortMode.None);
            var session = _boot.Game?.Session;
            if (session != null)
            {
                double simulation = session.Scheduler.Entries.Sum(e => e.AverageTickMs / e.Interval);
                Line($"Systems at {label}: {bodies.Count(b => !b.isKinematic && !b.IsSleeping())} awake bodies, {agents.Length} active agent components, simulation {simulation:0.00} ms per simulated second");
            }
            string Mean(List<double> samples) => samples.Count > 0 ? samples.Average().ToString("0.00") : "unavailable";
            Line($"Timing at {label} (ms): CPU {Mean(cpu)}, main thread {Mean(main)}, GPU {Mean(gpu)}; " +
                $"Unity allocated {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576} MiB");
        }

        /// <summary>Waits until the survivor's <paramref name="action"/> reaches its contact moment: the steps up to it take 2.5 s at most.</summary>
        private static IEnumerator UntilContact(GameController gc, BodyAction action)
        {
            float until = Time.realtimeSinceStartup + P(6f);
            while (Time.realtimeSinceStartup < until && !(gc.Player.Rig.Action == action && gc.Player.Rig.ActionProgress >= BodyActions.Contact(action)))
                yield return null;
        }

        /// <summary>Waits until the survivor sits in a vehicle (seated at the get-in action's contact, in game time, so a slow frame can push it past a fixed wait).</summary>
        private static IEnumerator UntilSeated(GameController gc)
        {
            float until = Time.realtimeSinceStartup + P(4f);
            while (Time.realtimeSinceStartup < until && gc.Player.Vehicle == null) yield return null;
            yield return null;
        }

        /// <summary>
        /// Waits until <paramref name="done"/> holds or <paramref name="s"/> seconds (times the patience) have gone by: for
        /// work timed by the game clock, which falls behind the real one when frames are slow.
        /// </summary>
        private static IEnumerator Until(System.Func<bool> done, float s)
        {
            float end = Time.realtimeSinceStartup + P(s);
            while (!done() && Time.realtimeSinceStartup < end) yield return null;
        }

        private static IEnumerator Seconds(float s)
        {
            float end = Time.realtimeSinceStartup + P(s);
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        private IEnumerator Capture(string name)
        {
            string path = Path.Combine(_dir, name + ".png");
            ScreenCapture.CaptureScreenshot(path);
            yield return null;
            yield return null;
            Line("Captured " + name);
        }

        private void Line(string text)
        {
            Debug.Log("[Tour] " + text);
            _report.AppendLine(text);
            _spokeAt = Time.realtimeSinceStartup;
            Append(text);
        }

        private void Finish()
        {
            _finished = true;
            Line($"Errors logged: {_errors.Count}");
            foreach (string e in _errors) _report.AppendLine(e);
            File.WriteAllText(ReportPath, _report.ToString());
            _boot.Quit();
        }
    }
}
