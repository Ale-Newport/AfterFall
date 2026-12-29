using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Afterfall.Core;
using Afterfall.Domain.Animals;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Survival;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Presentation.UI;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Scene "windows_ui": every window and page of the game as it looks in use, each checked at three sizes of the screen and
    /// four interface scales for things cut off, squeezed or lying over each other (<see cref="PanelProbe"/>), then again with a
    /// gamepad, whose line of help stands under it, and photographed once at 1600 x 900; the fullest ones also at 1280 x 720 with
    /// the largest interface, and with the gamepad. The item with the longest description of the catalogue is in the backpack, so
    /// every window with a note has that one to say.
    /// </summary>
    public sealed partial class AutoTour
    {
        private static readonly (int Width, int Height)[] PanelScreens = { (1600, 900), (1920, 1080), (1280, 720) };
        private static readonly float[] PanelScales = { 0.8f, 1f, 1.3f, 1.6f };

        /// <summary>The sizes that are looked at with the gamepad: the least room there is, and the ordinary one.</summary>
        private static readonly (int Width, int Height, float Scale)[] PanelPadSizes = { (1280, 720, 1.6f), (1600, 900, 1f) };
        private static readonly Regex AnyNumber = new Regex("[0-9]+");

        private readonly List<(string Name, double Milliseconds)> _panelCosts = new List<(string, double)>();
        /// <summary>The largest empty band a window may have at the ordinary size, of its height.</summary>
        private const float MostBare = 0.25f;

        private int _panelsSound, _panelsAll, _panelShot;
        private Gamepad _panelPad;

        partial void RegisterPanelsScenes() => _scenes["windows_ui"] = PanelsScene;

        /// <summary>
        /// Opens a window and goes through all sizes. <paramref name="full"/> also takes the picture with the least room there is.
        /// </summary>
        private IEnumerator Panel(string name, Action open, bool full = false, Func<UiManager, IEnumerable<VisualElement>> parts = null)
        {
            UiManager ui = _boot.Ui;
            _sceneEnd = Mathf.Max(_sceneEnd, Time.realtimeSinceStartup + P(90f));
            try
            {
                open();
            }
            catch (Exception e)
            {
                Line($"FAIL: {name} cannot be opened: {e.Message}");
                yield break;
            }
            yield return Seconds(0.35f);
            // The pointer over the item there is most to say about.
            VisualElement opened = ui.CurrentWindow?.Root;
            ItemSlot talked = opened?.Query<ItemSlot>().ToList().OrderByDescending(x => x.About.Length).FirstOrDefault();
            if (talked != null && ui.CurrentWindow is WindowBase noted && noted.Note != null) ui.ShowItem(talked, talked.worldBound.center);
            if (parts == null) parts = u => u.CurrentWindow != null ? new[] { u.CurrentWindow.Root } : Enumerable.Empty<VisualElement>();
            string file = $"ui{++_panelShot:00}_" + Regex.Replace(name.ToLowerInvariant(), "[^a-z0-9]+", "_").Trim('_');
            var found = new Dictionary<string, (string First, List<string> At)>();
            int places = 0, sound = 0;
            IEnumerator Look(string at)
            {
                // One frame lays it out, the next puts the readouts and lists around it in their places.
                for (int i = 0; i < 4; i++) yield return null;
                List<string> wrong = PanelFaults(ui, parts);
                if (wrong.Count > 0)
                {
                    // A message that comes or goes in this very frame is still on its way: what is wrong stays wrong.
                    for (int i = 0; i < 6; i++) yield return null;
                    wrong = PanelFaults(ui, parts);
                }
                places++;
                if (wrong.Count == 0) sound++;
                foreach (string w in wrong)
                {
                    string kind = AnyNumber.Replace(w, "#");
                    if (!found.TryGetValue(kind, out var seen)) found.Add(kind, seen = (w, new List<string>()));
                    if (!seen.At.Contains(at)) seen.At.Add(at);
                }
            }
            foreach ((int width, int height) in PanelScreens)
            {
                yield return PanelScreen(width, height);
                foreach (float scale in PanelScales)
                {
                    ui.ApplyScale(scale);
                    yield return Look($"{height}/{scale:0.0}");
                    if (height == 900 && scale == 1f)
                        foreach (VisualElement part in parts(ui))
                            if (part?.panel != null && (part.ClassListContains("window") || part.ClassListContains("newgame")) && PanelProbe.Bare(part) is float bare && bare > MostBare)
                                found["empty"] = ($"{bare * 100f:0} % of its height is one empty band", new List<string> { "900/1.0" });
                    if (height == 900 && scale == 1f) yield return Capture(file);
                    if (full && height == 720 && scale == 1.6f) yield return Capture(file + "_large");
                }
            }
            yield return PanelPad(true);
            foreach ((int width, int height, float scale) in PanelPadSizes)
            {
                yield return PanelScreen(width, height);
                ui.ApplyScale(scale);
                // On the same item as the pointer before: with the gamepad the note speaks of the slot that has the focus.
                talked?.Focus();
                yield return null;
                if (!_boot.Input.UsingPad) yield return PanelPad(true);
                yield return Look($"{height}/{scale:0.0} gamepad");
                if (full) yield return Capture(file + (scale > 1f ? "_pad_large" : "_pad"));
            }
            yield return PanelPad(false);
            yield return PanelScreen(1600, 900);
            ui.ApplyScale(_boot.Settings.UiScale);
            yield return null;
            if (ui.CurrentWindow != null)
            {
                // An open window is refreshed ten times a second.
                var watch = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 20 && ui.CurrentWindow != null; i++) ui.CurrentWindow.Refresh();
                _panelCosts.Add((name, watch.Elapsed.TotalMilliseconds / 20));
            }
            _panelsAll++;
            if (found.Count == 0)
            {
                _panelsSound++;
                Line($"{name}: sound at all {places} sizes");
                yield break;
            }
            Line($"FAIL: {name}: {found.Count} faults, sound at {sound} of {places} sizes");
            foreach (var f in found.OrderByDescending(f => f.Value.At.Count).Take(14)) Line($"    {f.Value.First} [{string.Join(" ", f.Value.At)}]");
            if (found.Count > 14) Line($"    and {found.Count - 14} more");
        }

        /// <summary>What the check finds in this frame, in the window and in what stands beside it.</summary>
        private List<string> PanelFaults(UiManager ui, Func<UiManager, IEnumerable<VisualElement>> parts)
        {
            var wrong = new List<string>();
            int shown = 0;
            foreach (VisualElement part in parts(ui))
            {
                if (part?.panel == null || !(part.worldBound.width > 1f)) continue;
                shown++;
                wrong.AddRange(PanelProbe.Check(part));
                wrong.AddRange(PanelProbe.Under(part, ui.Toasts));
                wrong.AddRange(PanelProbe.Under(part, ui.PadLine));
                if (_boot.Input.UsingPad) wrong.AddRange(PanelProbe.ForTheMouse(part));
                if (_boot.Input.UsingPad && ui.PointerRestsOn(part)) wrong.Add("the pointer that was left lying lights up what is under it");
                // Only the survivor's own backpack has stacks that are used on the spot; elsewhere the line must not offer it.
                if (_boot.Input.UsingPad && ui.CurrentWindow != null && !(ui.CurrentWindow is InventoryWindow) && ui.PadLine is Label line && line.text.Contains("use or equip"))
                    wrong.Add($"the line of the gamepad offers to use a stack that would be moved: '{line.text}'");
                if (part != ui.CurrentWindow?.Root && !part.ClassListContains("panel")) continue;
                wrong.AddRange(PanelProbe.Beside(ui.HudLayer, part));
                wrong.AddRange(PanelProbe.Beside(ui.Toasts, part));
                if (part != ui.CurrentWindow?.Root) continue;
                wrong.AddRange(ui.OutOfReach());
                string frame = ui.RingFault();
                if (frame.Length > 0) wrong.Add(frame);
            }
            wrong.AddRange(WordFaults(ui));
            if (_boot.Game != null && _boot.Game.Running) wrong.AddRange(PanelProbe.Apart(ui.HudLayer, ui.Toasts, ui.PadLine));
            if (shown == 0) wrong.Add("nothing is open");
            return wrong;
        }

        /// <summary>What a window owes its reader: a narrow one its whole title, every slider what it is set to, and no name on the map runs out of it.</summary>
        private static IEnumerable<string> WordFaults(UiManager ui)
        {
            VisualElement root = ui.CurrentWindow?.Root;
            if (root == null) yield break;
            if (root.ClassListContains("window--menu") && root.Q<Label>(className: "title") is Label title
                && title.MeasureTextSize(title.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x > title.contentRect.width + 1f)
                yield return $"the title '{title.text}' is cut off";
            if (ui.CurrentWindow is SettingsWindow)
                foreach (Slider slider in root.Query<Slider>().ToList())
                    if (!string.IsNullOrEmpty(slider.label) && string.IsNullOrEmpty(slider.Q<Label>(className: "slider-value")?.text)) yield return $"the slider '{slider.label}' does not say what it is set to";
            VisualElement view = root.Q(className: "map-viewport");
            if (view == null) yield break;
            foreach (Label name in view.Query<Label>(className: "map-sym-label").ToList())
            {
                Rect at = name.worldBound, all = view.worldBound;
                float sign = name.parent.worldBound.x;
                if (name.resolvedStyle.display == DisplayStyle.None || sign < all.xMin || sign > all.xMax) continue;
                if (at.xMin < all.xMin - 3f || at.xMax > all.xMax + 3f) yield return $"the name '{name.text}' runs out of the map at its side";
                float height = name.parent.worldBound.y;
                if (height >= all.yMin && height <= all.yMax && (at.yMin < all.yMin - 3f || at.yMax > all.yMax + 3f)) yield return $"the name '{name.text}' runs out of the map at its upper or lower edge";
            }
        }

        /// <summary>Takes up the gamepad, or puts it down for the keyboard: a button and a key that do nothing in a window.</summary>
        private IEnumerator PanelPad(bool use)
        {
            for (int i = 0; i < 8 && _panelPad != null && _boot.Input.UsingPad != use; i++)
            {
                if (use) InputSystem.QueueStateEvent(_panelPad, new GamepadState().WithButton(GamepadButton.LeftStick));
                else if (Keyboard.current != null) InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.ScrollLock));
                yield return Seconds(0.1f);
                InputSystem.QueueStateEvent(_panelPad, new GamepadState());
                if (Keyboard.current != null) InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
                yield return Seconds(0.1f);
            }
            if (_boot.Input.UsingPad != use) Line(use ? "FAIL: the gamepad is not taken up" : "FAIL: the keyboard is not taken up again");
        }

        /// <summary>The rows of a machine's list stay where they are while the pad goes down them and the machine works.</summary>
        private IEnumerator PanelRecipesWithPad(UiManager ui)
        {
            ListView list = ui.CurrentWindow?.Root.Q<ListView>();
            if (list == null)
            {
                Line("FAIL: the machine shows no list of recipes");
                yield break;
            }
            yield return PanelPad(true);
            list.Focus();
            list.SetSelection(0);
            yield return null;
            const int Down = 7;
            var went = new List<int>();
            for (int i = 0; i < Down; i++)
            {
                InputSystem.QueueStateEvent(_panelPad, new GamepadState().WithButton(GamepadButton.DpadDown));
                yield return Seconds(0.1f);
                InputSystem.QueueStateEvent(_panelPad, new GamepadState());
                yield return Seconds(0.35f);
                went.Add(list.selectedIndex);
            }
            bool stepped = true;
            for (int i = 0; i < Down; i++) stepped &= went[i] == Mathf.Min(i + 1, list.itemsSource.Count - 1);
            Check(stepped, $"The D-pad goes down the recipes of a machine at work one by one (rows {string.Join(", ", went)})");
            yield return Capture("ui_recipes_with_the_pad");
            yield return PanelPad(false);
        }

        private static IEnumerator PanelScreen(int width, int height)
        {
            if (Screen.width == width && Screen.height == height) yield break;
            Screen.SetResolution(width, height, false);
            for (float until = Time.realtimeSinceStartup + 5f; (Screen.width != width || Screen.height != height) && Time.realtimeSinceStartup < until;) yield return null;
            yield return null;
        }

        private IEnumerator PanelsScene(GameController gc)
        {
            InputSettings.BackgroundBehavior background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            _panelPad = InputSystem.AddDevice<Gamepad>("Tour gamepad");
            try
            {
                yield return AllPanels(gc);
            }
            finally
            {
                InputSystem.RemoveDevice(_panelPad);
                _panelPad = null;
                InputSystem.settings.backgroundBehavior = background;
            }
        }

        private IEnumerator AllPanels(GameController gc)
        {
            GameSession s = gc.Session;
            WorldState w = s.World;
            UiManager ui = gc.Ui;
            Inventory bag = s.Player.Inventory;
            SteadyBody(gc);
            RemoveZombies(gc);
            SkipTo(gc, 11);
            float maxWeight = bag.MaxWeight;
            // What the notes and the names of the slots must hold: the longest there is to say of any item, and the longest name.
            string wordy = s.Content.Items.All.OrderByDescending(i => i.Description.Length).First().Id, named = s.Content.Items.All.OrderByDescending(i => i.Name.Length).First().Id;
            bag.MaxWeight = 2000f;
            // A backpack as it is after a week: full, of all sorts.
            foreach ((string item, int n) in new[]
            {
                ("hammer", 1), ("crowbar", 1), ("metal_axe", 1), ("bandage", 4), ("canned_food", 5), ("water_bottle", 2), ("matchbox", 1), ("pistol", 1), (wordy, 1), (named, 1),
                ("iron_ore", 4), ("wood", 5), ("charcoal", 6), ("cloth", 12), ("planks", 8), ("nails", 48), ("rope", 2), ("iron_ingot", 3), ("gear", 6), ("copper_wire", 9),
                ("normal_brake", 1), ("jerrycan_empty", 1)
            })
            {
                int more = n - bag.Count(item);
                if (bag.AddUpTo(item, more) < more) Line($"The backpack takes no more {item}");
            }
            bag.MaxWeight = maxWeight;
            var body = s.Player.Vitals;
            body.Wounds.Add(new Wound { Kind = WoundKind.Bite, Place = "right forearm", Bleeding = true });
            body.Wounds.Add(new Wound { Kind = WoundKind.Scratch, Place = "left shin" });

            // ---- before the developer tools
            yield return Panel("Creative locked", () => ui.ToggleCreativePanel());
            ui.CloseWindow();
            s.Creative.EnableDeveloperTools();

            // ---- a place to work: all of it built at once
            s.Creative.SetMode(GameMode.Creative);
            Vector3 here = gc.Player.transform.position;
            OpenGround(gc, here, out Vector3 spot, out Vector3 ahead);
            StandAndLook(gc, spot, spot + ahead * 4f);
            yield return Seconds(0.5f);
            var built = new Dictionary<string, Structure>();
            foreach (string id in new[] { "storage_crate", "furnace", "workshop", "campfire", "generator", "battery_bank", "bed" })
            {
                Structure made = PlanNear(gc, id, spot, 2f, out string why, 30f);
                if (made == null || !made.IsComplete) Line($"FAIL: no {id} to look at: {(made == null ? why : "it is not finished")}");
                else built[id] = made;
                yield return null;
            }
            s.Creative.SetMode(GameMode.Survival);
            yield return Seconds(0.5f);
            IEnumerator Near(Structure at)
            {
                StandAndLook(gc, StandSpot(gc, at), at.Position.ToUnity());
                yield return null;
                yield return null;
            }

            // ---- machines
            if (built.TryGetValue("furnace", out Structure furnace))
            {
                yield return Near(furnace);
                yield return Panel("Furnace no recipe", () => ui.OpenMachine(furnace.Id));
                s.SetMachineRecipe(furnace.Id, "smelt_iron");
                furnace.Machine.Input.TryAdd("iron_ore", 8);
                furnace.Machine.Fuel.TryAdd("charcoal", 5);
                furnace.Machine.Output.TryAdd("iron_ingot", 2);
                yield return Panel("Furnace at work", () => ui.OpenMachine(furnace.Id), true);
                yield return PanelRecipesWithPad(ui);
                ui.CloseWindow();
            }
            if (built.TryGetValue("workshop", out Structure shop))
            {
                yield return Near(shop);
                s.SetMachineRecipe(shop.Id, "gears");
                shop.Machine.Input.TryAdd("iron_ingot", 9);
                shop.Machine.Output.TryAdd("gear", 12);
                yield return Panel("Workshop", () => ui.OpenMachine(shop.Id), true);
                ui.CloseWindow();
            }
            if (built.TryGetValue("campfire", out Structure fire))
            {
                yield return Near(fire);
                fire.Heater.Fuel.TryAdd("wood", 3);
                yield return Panel("Campfire", () => ui.OpenMachine(fire.Id), true);
                ui.CloseWindow();
            }
            if (built.TryGetValue("generator", out Structure generator))
            {
                yield return Near(generator);
                generator.Generator.Fuel.TryAdd("charcoal", 4);
                yield return Panel("Generator", () => ui.OpenMachine(generator.Id));
                ui.CloseWindow();
            }
            if (built.TryGetValue("battery_bank", out Structure battery))
            {
                yield return Near(battery);
                yield return Panel("Battery", () => ui.OpenMachine(battery.Id));
                ui.CloseWindow();
            }

            // ---- containers
            if (built.TryGetValue("storage_crate", out Structure crate))
            {
                yield return Near(crate);
                foreach ((string item, int n) in new[] { ("planks", 40), ("stone", 24), ("nails", 100), ("rope", 6), ("cloth", 20), ("canned_food", 8), ("iron_ingot", 12), ("fiber", 50), ("copper_ore", 10) }) crate.Storage.TryAdd(item, n);
                yield return Panel("Storage crate", () => ui.OpenContainer(crate.Storage.Id, "Storage Crate"), true);
                yield return Panel("Nearby", () => ui.ToggleNearby(), true);
                ui.CloseWindow();
            }
            foreach ((string def, string picture) in new[] { ("loot_fridge", "Fridge"), ("loot_shelf", "Shop shelf"), ("loot_counter", "Shop counter") })
            {
                Vec3 from = s.Player.Position;
                Structure found = w.Structures.Values.Where(x => x.DefId == def && x.Storage != null && !x.StorageLocked).OrderBy(x => Vec3.DistanceXZ(x.Position, from)).FirstOrDefault();
                bool brought = found == null;
                if (brought)
                {
                    // None stands anywhere near: one is put down here.
                    found = StructureFactory.Create(w, s.Content.Building(def), Ground(gc, spot + ahead * 2f).ToSim(), 0f, StructureState.Complete);
                    StructureFactory.InitializeComponents(w, s.Content, found);
                    w.AddStructure(found);
                }
                StandAndLook(gc, StandSpot(gc, found), found.Position.ToUnity());
                yield return Seconds(1f);
                foreach ((string item, int n) in new[] { ("canned_food", 3), ("water_bottle", 2), ("bandage", 1) }) found.Storage.TryAdd(item, n);
                // Under the name the game itself gives it.
                yield return Panel(picture, () => ui.OpenContainer(found.Storage.Id, s.Content.Building(def).Name));
                ui.CloseWindow();
                if (brought) w.RemoveStructure(found.Id);
            }
            StandAndLook(gc, spot, spot + ahead * 4f);
            yield return Seconds(1f);

            // ---- a car and a pump
            VehicleView view = null;
            yield return RunsCar(gc, v => view = v);
            if (view != null)
            {
                VehicleState car = s.Vehicles.Get(view.Id);
                StandAndLook(gc, Ground(gc, view.transform.position - view.transform.right * 2.2f), view.transform.position + Vector3.up);
                yield return Seconds(0.5f);
                // Its key in the ignition is not one that locks it from outside, and is not called missing.
                bool keyIn = car.KeyInIgnition;
                car.KeyInIgnition = true;
                yield return Panel("Vehicle", () => gc.OpenVehicle(view));
                List<string> said = ui.CurrentWindow?.Root.Query<Button>().ToList().Select(b => b.text).ToList() ?? new List<string>();
                Check(car.Locked || s.Vehicles.Def(car).Doors == 0 || said.Any(t => t.Contains("in the ignition") || t == "Lock with the key"), $"The lock says where the key is: {string.Join(" | ", said.Where(t => t.Contains("key")))}");
                car.KeyInIgnition = keyIn;
                yield return Panel("Vehicle parts", () => gc.OpenVehicle(view, VehicleWindow.Mode.Parts));
                // With brakes and springs it was not built with, which is said.
                foreach ((string slot, string part) in new[] { (VehicleFitRules.Brakes, "old_brake"), (VehicleFitRules.Suspension, "modern_suspension") }) car.Fitted[slot] = part;
                yield return Panel("Vehicle special parts", () => gc.OpenVehicle(view, VehicleWindow.Mode.Parts));
                car.Fitted.Remove(VehicleFitRules.Brakes);
                car.Fitted.Remove(VehicleFitRules.Suspension);
                float engine = car.Engine, tyres = car.Tyres;
                car.Engine = 58f;
                car.Tyres = 41f;
                yield return Panel("Vehicle engine", () => gc.OpenVehicle(view, VehicleWindow.Mode.Engine));
                yield return Panel("Vehicle worn", () => gc.OpenVehicle(view));
                car.Engine = engine;
                car.Tyres = tyres;
                s.Vehicles.SetDoor(car.Id, 0, true);
                s.Vehicles.SetGlovebox(car.Id, true);
                car.Glovebox?.TryAdd("bandage", 2);
                yield return Panel("Glovebox", () => gc.OpenVehicle(view, VehicleWindow.Mode.Glovebox));
                StandAndLook(gc, Ground(gc, view.transform.position - view.transform.forward * 3.1f), view.transform.position + Vector3.up * 0.8f);
                yield return Seconds(0.5f);
                s.Vehicles.SetTrunk(car.Id, true);
                car.Storage?.TryAdd("rope", 2);
                yield return Panel("Trunk", () => gc.OpenVehicle(view, VehicleWindow.Mode.Cargo), true);
                ui.CloseWindow();
                var pump = new ResourceNodeState { Id = w.Ids.Allocate(), DefId = FuelRules.PumpNode, Position = Ground(gc, view.transform.position + view.transform.right * 2f - view.transform.forward * 1.5f).ToSim(), RemainingHarvests = 1 };
                w.AddNode(pump);
                yield return Panel("Fuel pump", () => ui.OpenWindow(new FuelPumpWindow(ui, gc, pump.Id)));
                ui.CloseWindow();
                w.ResourceNodes.Remove(pump.Id);
            }

            // ---- the survivor
            yield return Panel("Inventory", () => ui.OpenInventory(), true);
            yield return Panel("Crafting", () =>
            {
                ui.OpenInventory();
                (ui.CurrentWindow as InventoryWindow)?.ShowRecipe("stone_axe", "axe");
            }, true);
            ui.CloseWindow();
            if (built.TryGetValue("campfire", out Structure lit))
            {
                // One place that cooks and one that lacks power: the page names both.
                Structure cold = StructureFactory.Create(w, s.Content.Buildings.Values.First(b => b.Cooker != null && b.CraftingStation == "campfire"), lit.Position + new Vec3(1.2f, 0f, 0f), 0f, StructureState.Complete);
                StructureFactory.InitializeComponents(w, s.Content, cold);
                w.AddStructure(cold);
                lit.Enabled = lit.Heater.Lit = true;
                lit.Heater.BurnRemaining = 600f;
                yield return Near(lit);
                yield return Panel("Crafting at the fire", () => ui.OpenInventory());
                ui.CloseWindow();
                w.RemoveStructure(cold.Id);
            }
            // The longest of the warnings, with no window open.
            (double from, double to, double told) snap = (w.Weather.ColdSnapStartAt, w.Weather.ColdSnapEndAt, w.Weather.ColdSnapWarnedFor);
            w.Weather.ColdSnapStartAt = w.Weather.ColdSnapWarnedFor = s.Now + 4.7 * w.Clock.SecondsPerGameHour;
            w.Weather.ColdSnapEndAt = w.Weather.ColdSnapStartAt + 12.0 * w.Clock.SecondsPerGameHour;
            yield return Seconds(0.5f);
            string warned = string.Join(" ", ui.HudLayer.Query<Label>(className: "hud-warning").ToList().Select(x => x.text));
            Check(warned.Contains(s.Forecast().ColdSnapComes) && !Regex.IsMatch(warned, @"\b(\w+) \1\b"), $"A cold snap is foretold: {warned}");
            yield return Capture("ui_cold_snap_foretold");
            (w.Weather.ColdSnapStartAt, w.Weather.ColdSnapEndAt, w.Weather.ColdSnapWarnedFor) = snap;
            yield return Panel("Character", () => ui.ToggleCharacter(), true);
            yield return Panel("Journal", () => ui.ToggleJournal());
            yield return Panel("Construction", () => ui.ToggleBuildMenu(), true);
            yield return Panel("Map", () => ui.ToggleWorldMap(), true);
            ui.CloseWindow();
            if (built.TryGetValue("bed", out Structure bed))
            {
                yield return Near(bed);
                w.Settings.SleepNeeded = true;
                s.Player.EnsureCondition().Fatigue = 55f;
                yield return Panel("Sleep", () => gc.OpenSleep(s.SpotOn(bed)));
                w.Settings.SleepNeeded = false;
                ui.CloseWindow();
            }

            // ---- out and about
            if (w.Layout.Chunks is BasinWorld basin)
            {
                Structure desk = w.Structures.Values.Where(x => x.Storage != null && s.StopFor(x.SeedKey) != null).OrderBy(x => Vec3.DistanceXZ(x.Position, s.Player.Position)).FirstOrDefault();
                foreach (string mode in new[] { "Bus", "Rail" })
                {
                    TransitStop stop = basin.Stops.FirstOrDefault(t => t.Mode == mode);
                    if (desk != null && stop != null) yield return Panel(mode + " stop", () => ui.OpenWindow(new TransitWindow(ui, gc, stop, desk)));
                }
                PlacedPlan tower = PanelTower(w.Layout);
                if (tower != null && gc.CityBuildings != null) yield return Panel("Lift", () => ui.OpenWindow(new LiftWindow(ui, gc, gc.CityBuildings, tower.Plan.Id, tower, 3)));
            }

            // ---- the frame around the game
            yield return Panel("Pause", () => ui.OpenPause());
            yield return Panel("Question", () => ui.Ask("Leave Kessel Coast?", "The bus takes you out of the region for good, and this run ends here. Everything and everyone you leave behind stays behind.",
                "Get on the bus", null, "Stay"), false, u => new[] { u.QuestionPage });
            ui.CancelQuestion();
            yield return Panel("World rules", () => ui.OpenWindow(new WorldRulesWindow(ui, gc)));
            yield return Panel("Settings", () => ui.OpenSettings(), true);
            yield return Panel("Controls", () => ui.OpenHelp());
            gc.Save(gc.CurrentSlot);
            string other = RunsOther("The mill by the lake", DifficultyPreset.Exploration, 4711, 5.3);
            yield return Panel("Load game", () => ui.OpenWindow(new LoadWindow(ui)));
            ui.CloseWindow();

            // ---- creative
            foreach ((string tab, Action<CreativePanel> show) in new (string, Action<CreativePanel>)[]
            {
                ("items", p => { p.ShowItems(""); p.SelectById("metal_axe"); }), ("heads", p => { p.ShowItems(" head"); p.SelectById("rabbit_head_swamp"); }), ("vehicles", p => p.ShowVehicles()), ("world", p => p.ShowWorld()), ("debug", p => p.ShowDebug()), ("controls", p => p.ShowControls())
            })
                yield return Panel("Creative " + tab, () =>
                {
                    if (!(ui.CurrentWindow is CreativePanel)) ui.ToggleCreativePanel();
                    show((CreativePanel)ui.CurrentWindow);
                }, tab == "items" || tab == "world");
            ui.CloseWindow();

            // ---- the strategic view
            var two = w.Colonists.Values.Where(c => !c.Recruited).OrderBy(c => c.Id).Take(2).ToList();
            foreach (ColonistState c in two) c.Recruited = true;
            Func<UiManager, IEnumerable<VisualElement>> sides = u => new[] { u.StrategicView?.Q(className: "tactical-left"), u.StrategicView?.Q(className: "tactical-right") };
            gc.SetTactical(true);
            gc.CameraRig.Tactical.Focus(spot, 20f);
            yield return Seconds(1.5f);
            yield return Panel("Strategic view", () => gc.Tactical.Select(EntityId.None), true, sides);
            if (furnace != null) yield return Panel("Strategic furnace", () => gc.Tactical.Select(furnace.Id), true, sides);
            if (built.TryGetValue("storage_crate", out Structure store)) yield return Panel("Strategic crate", () => gc.Tactical.Select(store.Id), false, sides);
            gc.SetTactical(false);
            foreach (ColonistState c in two) c.Recruited = false;
            yield return Seconds(1f);
            foreach (string item in new[] { wordy, named }) bag.TryRemove(item, 1);

            // ---- the end, and the pages of the main menu
            string home = gc.CurrentSlot;
            Check(gc.Save(home), "The run is saved before leaving it");
            // The posts only stand in an outbreak, which begins after the run is saved: the other scenes go on without it.
            if (FreshOutbreak(gc))
            {
                OpResult opens = s.Creative.EvacuationHere(false);
                if (!opens.Ok) Line(opens.Message);
                EvacuationPost post = null;
                yield return Until(() => (post = s.EvacuationPosts.FirstOrDefault(x => s.StageOf(x) == PostStage.Open)) != null, 10f);
                if (post != null) yield return Panel("Evacuation", () => ui.OpenWindow(new EvacuationWindow(ui, gc, post)));
                else Line("No evacuation post is open");
                ui.CloseWindow();
            }
            ui.OpenInventory();
            s.DamagePlayer(1000f, "the tour");
            yield return Until(() => gc.IsDead, 5f);
            Check(!ui.WindowOpen, "The backpack that was open at the death does not lie over its page");
            yield return Panel("Death", () => { }, false, u => new[] { u.DeathPage });
            _boot.ReturnToMainMenu();
            yield return Seconds(1f);
            Func<UiManager, IEnumerable<VisualElement>> page = u => new[] { u.MenuPage };
            yield return Panel("Main menu", () => { }, false, page);
            yield return Panel("Menu load game", () => ui.ReplaceMainMenuContent(MenuScreens.LoadGame(ui)), false, page);
            NewGameScreen begin = null;
            for (int i = 0; i < 3; i++)
            {
                int n = i;
                yield return Panel("New Game page " + (n + 1), () =>
                {
                    if (begin == null) ui.ReplaceMainMenuContent(begin = new NewGameScreen(ui));
                    begin.ShowPage(n);
                    if (n == 1) begin.Q<SurvivorPicker>()?.Take(CharacterRules.Presets[1].Choice);
                }, true, page);
            }
            _boot.Saves.Store.DeleteRun(other);
            Line($"{_panelsSound} of {_panelsAll} windows and pages are sound at every size");
            Line("A refresh takes at most: " + string.Join(", ", _panelCosts.OrderByDescending(c => c.Milliseconds).Take(6).Select(c => $"{c.Name} {c.Milliseconds:0.00} ms")));

            // Other scenes go on in the world the tour started in.
            _boot.LoadGame(home);
            yield return RunsUntilPlaying(null);
            gc = _boot.Game;
            if (gc == null || !gc.Running) yield break;
            gc.Session.Threats.SpawningEnabled = false;
            gc.Session.Weather.Hold(Afterfall.Domain.Weather.WeatherKind.Clear);
        }

        /// <summary>The tallest block of the city, for the most buttons a lift can have.</summary>
        private static PlacedPlan PanelTower(WorldLayout layout)
        {
            Vec3 centre = NorthbridgeJunction.Centre;
            PlacedPlan best = null;
            for (int x = WorldLayout.ChunkOf(centre.X) - 1; x <= WorldLayout.ChunkOf(centre.X) + 1; x++)
                for (int z = WorldLayout.ChunkOf(centre.Z) - 1; z <= WorldLayout.ChunkOf(centre.Z) + 1; z++)
                    foreach (PropPlacement b in layout.EnsureChunk(x, z).Blocks)
                    {
                        if (!BuildingPlans.IsCityBlock(b.Kind)) continue;
                        PlacedPlan p = BuildingPlans.PlaceCityBlock(b);
                        if (best == null || p.Plan.Floors > best.Plan.Floors) best = p;
                    }
            return best;
        }
    }
}
