using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Presentation.UI;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Scene "hud": what stands on the screen while playing, where it is easily crowded: the lines under the minimap with a
    /// waypoint ahead, behind and in the corners, the way after being carried off from its end, the names over a full settlement,
    /// messages under a low window, the keys at the wheel, a placement, the prompts at a tree, a device and the dead, and a death.
    /// </summary>
    public sealed partial class AutoTour
    {
        partial void RegisterHudScenes() => _scenes["hud"] = HudScene;

        private IEnumerator HudScene(GameController gc)
        {
            GameSession s = gc.Session;
            SteadyBody(gc);
            RemoveZombies(gc);
            SkipTo(gc, 11);
            s.Creative.EnableDeveloperTools();
            yield return HudWay(gc);
            yield return HudSettlement(gc);
            yield return HudPrompts(gc);
            yield return HudAtTheWheel(gc);
            yield return HudDeath(gc);
            yield return HudDevice(gc);
        }

        /// <summary>The parts of <paramref name="of"/> with the class that are shown now.</summary>
        private static List<VisualElement> HudShown(VisualElement of, string named) =>
            of?.Query<VisualElement>(className: named).ToList().Where(e => e.resolvedStyle.display == DisplayStyle.Flex && e.resolvedStyle.visibility == Visibility.Visible && e.worldBound.width > 1f && e.parent.resolvedStyle.display == DisplayStyle.Flex).ToList()
            ?? new List<VisualElement>();

        private static string HudText(VisualElement e) => e is Label l ? l.text : e.name;

        /// <summary>The lines under the minimap stand on the screen, each on one line, and the waypoint's name lies clear of the corners.</summary>
        private void HudCorner(GameController gc, string when)
        {
            VisualElement root = gc.Ui.Hud.Root;
            Rect screen = root.worldBound;
            List<VisualElement> lines = HudShown(root, "minimap-line");
            string text = string.Join(" / ", lines.Select(HudText));
            bool whole = lines.Count > 0 && lines.All(l => l.worldBound.yMax <= screen.yMax + 0.5f && l.worldBound.height < 26f);
            Check(whole, $"{when}: the lines under the minimap are whole and on the screen: {text}");
            VisualElement name = HudShown(root, "waypoint-label").FirstOrDefault();
            if (name == null)
            {
                Line($"{when}: the waypoint's name is not shown");
                return;
            }
            Rect n = name.worldBound;
            bool inside = n.xMin >= screen.xMin && n.xMax <= screen.xMax && n.yMin >= screen.yMin && n.yMax <= screen.yMax;
            VisualElement marker = HudShown(root, "waypoint-icon").Concat(HudShown(root, "waypoint-arrow")).FirstOrDefault();
            VisualElement under = new[] { "minimap", "slot--hotbar", "drive-dial", "hud-clock", "hud-warning" }.SelectMany(c => HudShown(root, c)).Concat(HudShown(gc.Ui.Toasts, "toast"))
                .FirstOrDefault(e => e.worldBound.Overlaps(n) || (marker != null && e.worldBound.Overlaps(marker.worldBound)));
            Check(inside && under == null, $"{when}: the waypoint's name \"{HudText(name)}\" lies on the screen{(under == null ? "" : ", but over ." + string.Join(".", under.GetClasses()))}");
        }

        // ------------------------------------------------------------------ the waypoint and the way to it

        private IEnumerator HudWay(GameController gc)
        {
            GameSession s = gc.Session;
            Vector3 home = gc.Player.transform.position;
            Vec3 me = s.Player.Position;
            PoiInfo goal = s.World.Layout.Pois.Where(p => Vec3.DistanceXZ(p.Center, me) > 400f).OrderBy(p => Vec3.DistanceXZ(p.Center, me)).FirstOrDefault();
            if (goal == null)
            {
                Line("FAIL: no place far enough for a waypoint");
                yield break;
            }
            Check(s.SetWaypoint(goal.Center, goal.Name).Ok, $"Waypoint at {goal.Name}, {Vec3.DistanceXZ(goal.Center, me):0} m away");
            yield return Until(() => s.Routes.Route != null, P(20f));
            HudOntoTheRoad(s);
            Vector3 to = goal.Center.ToUnity() - home;
            float bearing = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            foreach ((string name, float turn, float pitch) in new[] { ("ahead", 0f, 6f), ("right", 70f, 6f), ("behind", 180f, 6f), ("corner", -38f, -30f), ("corner_right", 38f, -30f) })
            {
                gc.CameraRig.Look(bearing + turn, pitch);
                yield return Seconds(0.8f);
                HudCorner(gc, "Waypoint " + name);
                if (pitch < -20f) Check(!(gc.CurrentPrompt ?? "").Contains("Demolish"), $"Looking up into the sky nothing on the ground is offered: {gc.CurrentPrompt ?? "nothing"}");
                yield return Capture("hud_01_waypoint_" + name);
            }

            // Seen high in the picture at the right, where three messages stand.
            gc.Toast("The first message, about as long as they are when something worth telling has happened.", Severity.Info);
            gc.Toast("A second one.", Severity.Warning);
            gc.Toast("And a third one, which reaches further down into the picture.", Severity.Danger);
            gc.CameraRig.Look(bearing - 33f, 22f);
            yield return Seconds(0.8f);
            Check(HudShown(gc.Ui.Toasts, "toast").Count > 1, "Messages stand in the upper right corner");
            HudCorner(gc, "Waypoint behind the messages");
            yield return Capture("hud_05_waypoint_behind_messages");
            yield return Seconds(6f);

            // The sign of a save beside the clock, against the sky.
            gc.SaveInBackground(SaveService.AutoSlot);
            yield return Seconds(0.1f);
            Check(HudShown(gc.Ui.Hud.Root, "hud-saving").Count == 1, "The sign of a save shows beside the clock");
            yield return Capture("hud_04_saving");

            // At its end, and then carried off.
            Vector3 near = FreeSpotNear(gc, home, 6f);
            Check(s.SetWaypoint(near.ToSim(), "The meeting place").Ok, "Waypoint a few steps away");
            yield return Until(() => s.Routes.Arrived, P(10f));
            s.Routes.Guide(out string turnThere, out string leftThere);
            Check(s.Routes.Arrived, $"At the waypoint the way ends: \"{turnThere}\" \"{leftThere}\"");
            yield return Seconds(0.3f);
            yield return Capture("hud_02_arrived");
            gc.TeleportTo(home + to.normalized * 350f, "the hills", false);
            yield return null;
            yield return Until(() => !gc.Teleporting, P(60f));
            yield return Seconds(1f);
            s.Routes.Guide(out turnThere, out leftThere);
            Check(!s.Routes.Arrived, $"Carried off, nobody has arrived any more: \"{turnThere}\" \"{leftThere}\"");
            HudCorner(gc, "Carried off");
            yield return Capture("hud_03_carried_off");
            gc.TeleportTo(home, "back", false);
            yield return null;
            yield return Until(() => !gc.Teleporting, P(60f));
            s.ClearWaypoint();
            yield return Seconds(1f);
        }

        /// <summary>From open country the line under the minimap begins with the turn onto the road, if the way bends there at all.</summary>
        private void HudOntoTheRoad(GameSession s)
        {
            RoadRoute way = s.Routes.Route;
            float off = way.Points.Count > 2 ? way.Along[1] : 0f;
            if (way.Direct || off < 15f)
            {
                Line($"The way begins on a road ({off:0} m to it)");
                return;
            }
            Vec3 a = way.Points[1] - way.Points[0], b = way.Points[2] - way.Points[1];
            float bend = Vector2.Angle(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));
            s.Routes.Guide(out string turn, out string _);
            bool told = way.NextTurn(0f, out RouteTurn first) && Mathf.Abs(first.Along - off) < 1f;
            Check(told || bend < 45f, $"The way leads {off:0} m across country to the road and bends by {bend:0} degrees there: \"{turn}\"");
        }

        // ------------------------------------------------------------------ names over a settlement, messages, a placement

        private IEnumerator HudSettlement(GameController gc)
        {
            GameSession s = gc.Session;
            WorldState w = s.World;
            OpenGround(gc, gc.Player.transform.position, out Vector3 spot, out Vector3 ahead);
            StandAndLook(gc, spot, spot + ahead * 4f);
            yield return Seconds(0.5f);
            s.Creative.SetMode(GameMode.Creative);
            var built = new List<Structure>();
            foreach (string id in new[] { "furnace", "furnace", "workshop", "generator", "water_pump", "storage_crate", "battery_bank", "campfire" })
            {
                Structure made = PlanNear(gc, id, spot, 2f, out _, 30f);
                if (made != null) built.Add(made);
                yield return null;
            }
            s.Creative.SetMode(GameMode.Survival);
            Line($"{built.Count} machines stand close together");
            List<ColonistState> people = w.Colonists.Values.Where(c => !c.Recruited).OrderBy(c => c.Id).Take(4).ToList();
            var from = people.Select(c => c.Position).ToList();
            for (int i = 0; i < people.Count; i++)
            {
                people[i].Position = Ground(gc, spot + ahead * (1.5f + i * 0.7f)).ToSim();
                people[i].Recruited = true;
            }
            w.MarkChanged();
            yield return Seconds(0.5f);
            // Those who were already to be seen stand where they stood: they are brought here too.
            for (int i = 0; i < people.Count; i++)
            {
                people[i].Position = Ground(gc, spot + ahead * (1.5f + i * 0.7f)).ToSim();
                gc.Sync.ColonistViewOf(people[i].Id)?.PlaceAt(people[i]);
            }
            gc.SetTactical(true);
            gc.CameraRig.Tactical.Focus(spot, 20f);
            yield return Seconds(2f);
            HudNames(gc, "The whole settlement");
            HudStopped(gc, built);
            yield return Capture("hud_10_settlement");
            if (built.Count > 0) gc.Tactical.Select(built[0].Id);
            gc.CameraRig.Tactical.Focus(spot, 50f);
            yield return Seconds(1f);
            HudNames(gc, "From higher up, the furnace chosen");
            HudStopped(gc, built);
            yield return Capture("hud_11_settlement_from_above");
            gc.Tactical.Select(Afterfall.Core.EntityId.None);
            gc.SetTactical(false);
            for (int i = 0; i < people.Count; i++)
            {
                people[i].Recruited = false;
                people[i].Position = from[i];
            }
            yield return Seconds(1f);

            // A low window over the whole width, and messages while it is open.
            gc.Ui.ToggleCreativePanel();
            yield return Seconds(0.4f);
            (gc.Ui.CurrentWindow as CreativePanel)?.ShowVehicles();
            gc.Toast("The first message, about as long as they are when something worth telling has happened.", Severity.Info);
            gc.Toast("A second one.", Severity.Warning);
            gc.Toast("And a third one, which says that there is no room for that here.", Severity.Danger);
            yield return Seconds(0.6f);
            VisualElement map = HudShown(gc.Ui.Hud.Root, "minimap").FirstOrDefault();
            List<VisualElement> slots = HudShown(gc.Ui.Hud.Root, "slot--hotbar");
            List<VisualElement> told = gc.Ui.Toasts.Children().Where(e => e.worldBound.width > 1f).ToList();
            Check(told.Count > 0 && (map == null || !told.Any(t => t.worldBound.Overlaps(map.worldBound))), $"{told.Count} messages stand clear of the minimap ({(map == null ? "it gives way" : "it stays")})");
            Check(!told.Any(t => slots.Any(q => q.worldBound.Overlaps(t.worldBound))), $"And of the {slots.Count} quick slots that are shown");
            yield return Capture("hud_12_messages_under_a_window");
            gc.Ui.CloseWindow();
            yield return Seconds(6f);

            // A placement says what it is about as long as it lasts, and no longer.
            BuildingDefinition foundation = s.Content.Building("foundation");
            gc.Build.Begin(foundation);
            yield return Seconds(0.6f);
            Check(gc.Build.Doing == "Placing Wooden Foundation" && HudShown(gc.Ui.Hud.Root, "hud-placement").Count == 1, $"The panel of the placement says \"{gc.Build.Doing}\"");
            string inTheWay = gc.Build.LastResult == null ? "" : string.Join(" ", gc.Build.LastResult.Reasons);
            Check(!inTheWay.Contains("scenery"), $"What is in its way among machines and people has a name: \"{inTheWay}\"");
            yield return Capture("hud_13_placing");
            gc.Build.Cancel();
            yield return Seconds(0.2f);
            Check(HudShown(gc.Ui.Hud.Root, "hud-placement").Count == 0 && !gc.Ui.Toasts.Query<Label>().ToList().Any(l => l.text.Contains("Placing")), "Cancelled, nothing speaks of it any more");
            yield return Capture("hud_14_placing_ended");
        }

        /// <summary>No name over the settlement lies on another one or on the panels.</summary>
        private void HudNames(GameController gc, string when)
        {
            List<VisualElement> names = HudShown(gc.Ui.StrategicView, "overlay-label");
            var over = new List<string>();
            for (int i = 0; i < names.Count; i++)
                for (int k = i + 1; k < names.Count; k++)
                {
                    Rect a = names[i].worldBound, b = names[k].worldBound;
                    if (Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin) > 1f && Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin) > 1f) over.Add($"{HudText(names[i])} on {HudText(names[k])}");
                }
            Check(names.Count > 1 && over.Count == 0, $"{when}: {names.Count} names, none on another{(over.Count > 0 ? ": " + string.Join("; ", over) : "")} ({string.Join(", ", names.Select(HudText))})");
        }

        /// <summary>Every machine that stands still and is in the picture, clear of the panels, has its name.</summary>
        private void HudStopped(GameController gc, List<Structure> built)
        {
            var still = built.Where(b => TacticalController.IsBlocked(b) || (b.Generator != null && !b.Generator.Running)).Where(b =>
            {
                Vector3 at = gc.CameraRig.Camera.WorldToViewportPoint(b.Position.ToUnity() + Vector3.up * (gc.Session.Content.Building(b.DefId).SizeY + 1f));
                return at.z > 0f && at.x > 0.25f && at.x < 0.72f && at.y > 0.1f && at.y < 0.85f;
            }).Select(b => gc.Session.Content.Building(b.DefId).Name).ToList();
            List<string> named = HudShown(gc.Ui.StrategicView, "overlay-label").Select(HudText).ToList();
            List<string> missing = still.Distinct().Where(m => named.Count(t => t.StartsWith(m + ":")) < still.Count(x => x == m)).ToList();
            Check(still.Count > 0 && missing.Count == 0, $"{still.Count} machines that stand still are in the picture, each is named{(missing.Count > 0 ? ", but not every " + string.Join(", ", missing) : "")}");
        }

        // ------------------------------------------------------------------ prompts

        private IEnumerator HudPrompts(GameController gc)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            // A tree: with the axe in the backpack, in hand, and felled.
            ResourceNodeState tree = s.World.ResourceNodes.Values.Where(n => !n.Depleted && HarvestRules.IsTree(s.Content.Node(n.DefId))).OrderBy(n => Vec3.DistanceXZ(n.Position, s.Player.Position)).FirstOrDefault();
            if (tree != null && Vec3.DistanceXZ(tree.Position, s.Player.Position) < 280f)
            {
                Vector3 at = tree.Position.ToUnity();
                StandAndLook(gc, FreeSpotNear(gc, at, 1.5f), at);
                // The body turns too: a tree beside the crosshair is offered only to one who stands before it.
                yield return Until(() =>
                {
                    AimAt(gc, at + Vector3.up * 1.3f);
                    gc.Player.FaceAim();
                    return gc.CurrentPrompt != null;
                }, 10f);
                Grant(bag, "stone_axe", 1);
                int slot = HudSlotOf(bag, "stone_axe");
                s.SelectHotbar(slot == 0 ? 1 : 0);
                yield return Seconds(0.5f);
                Line("At a tree, the axe in the backpack: " + gc.CurrentPrompt);
                yield return Capture("hud_20_tree_axe_carried");
                if (slot < PlayerState.HotbarSize) s.SelectHotbar(slot);
                yield return Seconds(0.5f);
                Check(gc.CurrentPrompt != null && !gc.CurrentPrompt.Contains("axe"), "At the tree with the axe in hand: " + gc.CurrentPrompt);
                yield return Capture("hud_21_tree_axe_in_hand");
            }
            else Line("No tree near enough for its prompt");

            // One of the dead at the feet, with nobody about and then with one coming.
            OpenGround(gc, gc.Player.transform.position, out Vector3 spot, out Vector3 ahead);
            StandAndLook(gc, spot, spot + ahead * 1.3f);
            Vector3 body = Ground(gc, spot + ahead * 1.2f);
            ZombieState fell = s.Zombies.Spawn(body.ToSim(), "wanderer", s.Rng);
            s.Zombies.Damage(fell.Id, 10000f, s.Player.Position);
            yield return Seconds(3f);
            // The body turns to it too, as at the tree.
            yield return Until(() =>
            {
                AimAt(gc, body + Vector3.up * 0.2f);
                gc.Player.FaceAim();
                return (gc.CurrentPrompt ?? "").Contains("Search");
            }, 5f);
            yield return Seconds(0.5f);
            string alone = gc.CurrentPrompt;
            yield return Capture("hud_23_dead_at_the_feet");
            ZombieSpawnNear(gc, 3.2f, "wanderer");
            yield return Until(() => StealthRules.Pressed(s.World, s.Player.Position, ReachRules.FightRange), 6f);
            // It is looked for ten times a second.
            yield return Until(() => gc.CurrentPrompt != alone, 0.5f);
            string pressed = gc.CurrentPrompt;
            // The line on the screen may follow a frame later.
            yield return Seconds(0.1f);
            Check(alone != null && pressed != alone, $"With nobody about: \"{alone}\"; with one of the infected coming: \"{pressed}\"");
            yield return Capture("hud_24_dead_in_a_fight");
            RemoveZombies(gc);
            yield return Seconds(1f);
        }

        private static int HudSlotOf(Inventory bag, string item)
        {
            for (int i = 0; i < bag.SlotCount; i++)
                if (bag.GetSlot(i).ItemId == item) return i;
            return -1;
        }

        // ------------------------------------------------------------------ at the wheel

        private IEnumerator HudAtTheWheel(GameController gc)
        {
            GameSession s = gc.Session;
            VehicleView view = null;
            yield return RunsCar(gc, v => view = v);
            if (view == null) yield break;
            gc.EnterVehicle(view);
            yield return UntilSeated(gc);
            yield return Seconds(1f);
            HudKeys(gc, "The engine off");
            yield return Capture("hud_30_engine_off");
            // To one side of the car, or wherever the map goes on for so far.
            bool set = false;
            for (int i = 0; i < 6 && !set; i++)
            {
                Vector3 on = view.transform.position + Quaternion.Euler(0f, 60f + 60f * i, 0f) * view.transform.forward * 600f;
                set = s.SetWaypoint(on.ToSim(), "Somewhere down the road with a long name").Ok;
            }
            Check(set, "A waypoint with a long name, 600 m away");
            Check(s.Vehicles.ToggleEngine().Ok, "The engine runs");
            yield return Seconds(1f);
            HudKeys(gc, "The engine on");
            HudCorner(gc, "At the wheel");
            yield return Capture("hud_31_engine_on");
            s.ClearWaypoint();
            s.Vehicles.ToggleEngine();
            gc.ExitVehicle(true);
            yield return Seconds(1f);
        }

        /// <summary>The person one could speak to now stands clear of the box that says so.</summary>
        private void HudPerson(GameController gc, string when)
        {
            VisualElement box = HudShown(gc.Ui.Hud.Root, "hud-prompt").FirstOrDefault();
            if (!(gc.PersonAhead is Vector3 chest) || box == null)
            {
                Line($"{when}: nobody stands before the survivor");
                return;
            }
            Camera cam = gc.CameraRig.Camera;
            float shoulder = cam.WorldToViewportPoint(chest + cam.transform.right * 0.45f).x * gc.Ui.Hud.Root.worldBound.width;
            Check(box.worldBound.xMin >= shoulder && box.worldBound.xMax <= gc.Ui.Hud.Root.worldBound.width, $"{when}: the box begins at {box.worldBound.xMin:0}, right of their shoulder at {shoulder:0}: {gc.CurrentPrompt}");
        }

        /// <summary>The line of keys at the top lies on its dark backing from end to end.</summary>
        private void HudModeLine(GameController gc, string when)
        {
            var line = HudShown(gc.Ui.Hud.Root, "hud-mode").FirstOrDefault() as Label;
            if (line == null)
            {
                Line($"FAIL: {when}: no line of keys at the top");
                return;
            }
            Vector2 text = line.MeasureTextSize(line.text, line.contentRect.width, VisualElement.MeasureMode.AtMost, 0f, VisualElement.MeasureMode.Undefined);
            Check(text.x <= line.contentRect.width + 1f && text.y <= line.contentRect.height + 1f, $"{when}: the line of keys ({text.x:0} x {text.y:0}) fits its box ({line.contentRect.width:0} x {line.contentRect.height:0})");
        }

        /// <summary>The words of what can be done here have room in their box, also where they go on in a second line.</summary>
        private void HudPromptFits(GameController gc, string when)
        {
            VisualElement box = HudShown(gc.Ui.Hud.Root, "hud-prompt").FirstOrDefault();
            var over = new List<string>();
            int lines = 0;
            foreach (Label words in HudShown(gc.Ui.Hud.Root, "prompt-line").SelectMany(l => HudShown(l, "prompt-text")).OfType<Label>())
            {
                lines++;
                Vector2 text = words.MeasureTextSize(words.text, words.contentRect.width + 1f, VisualElement.MeasureMode.AtMost, 0f, VisualElement.MeasureMode.Undefined);
                if (words.worldBound.yMin + text.y > box.worldBound.yMax + 1f || text.x > words.contentRect.width + 1.5f) over.Add($"\"{words.text}\" needs {text.x:0} x {text.y:0}");
            }
            Check(box != null && lines > 0 && over.Count == 0, $"{when}: {lines} lines have room in their box{(over.Count > 0 ? ", but not " + string.Join(", ", over) : "")}: {gc.CurrentPrompt}");
        }

        /// <summary>Each key in the row stands on one line with what it does.</summary>
        private void HudKeys(GameController gc, string when)
        {
            List<VisualElement> lines = HudShown(gc.Ui.Hud.Root, "prompt-words");
            var split = lines.Where(l => l.childCount > 1 && Mathf.Abs(l[0].worldBound.center.y - l[1].worldBound.center.y) > 6f).Select(l => HudText(l[1])).ToList();
            Check(lines.Count > 1 && split.Count == 0, $"{when}: {lines.Count} keys, each beside what it does{(split.Count > 0 ? ", but not " + string.Join(", ", split) : "")}: {gc.CurrentPrompt}");
        }

        // ------------------------------------------------------------------ death

        private IEnumerator HudDeath(GameController gc)
        {
            GameSession s = gc.Session;
            OpenGround(gc, gc.Player.transform.position, out Vector3 spot, out Vector3 ahead);
            StandAndLook(gc, spot, spot + ahead * 4f);
            Grant(s.Player.Inventory, "planks", 3);
            yield return Seconds(1f);
            s.DamagePlayer(10000f, "the tour");
            yield return Until(() => gc.IsDead, 5f);
            yield return Seconds(2.5f);
            WorldDrop pile = s.World.Drops.Values.LastOrDefault(d => d.IsBelongings);
            if (pile == null)
            {
                Line("FAIL: nothing was left behind");
                yield break;
            }
            DropView view = gc.Sync.DropViewOf(pile.Id);
            float beside = Vec3.DistanceXZ(pile.Position, s.Player.Position);
            Check(beside > 0.5f && view != null && !view.Shines, $"The belongings lie {beside:0.0} m beside the body, and their light is out as long as the page of the death stands");
            // Hips and head: the body lies in the picture, under the words.
            Vector3 hips = gc.CameraRig.Camera.WorldToViewportPoint(gc.Player.Rig.HipsPosition), head = gc.CameraRig.Camera.WorldToViewportPoint(gc.Player.Rig.HeadCentre);
            bool InPicture(Vector3 p) => p.z > 0f && p.x > 0.05f && p.x < 0.95f && p.y > 0.05f && p.y < 0.9f;
            Check(InPicture(hips) && InPicture(head), $"The body lies in the picture: hips at {hips.x:0.00}, {hips.y:0.00}, head at {head.x:0.00}, {head.y:0.00} of it");
            yield return Capture("hud_40_death");
            yield return UpAgain(gc);
            yield return Seconds(1f);
            Vector3 at = pile.Position.ToUnity();
            gc.TeleportTo(FreeSpotNear(gc, at, 5f), "back", false);
            yield return null;
            yield return Until(() => !gc.Teleporting, P(60f));
            AimAt(gc, at + Vector3.up);
            yield return Seconds(1f);
            view = gc.Sync.DropViewOf(pile.Id);
            Check(view != null && view.Shines, "Awake again, the light shows the way to the belongings");
            yield return Capture("hud_41_belongings");
            StandAndLook(gc, FreeSpotNear(gc, at, 1f), at);
            yield return Seconds(0.5f);
            Check(s.PickUpDrop(pile.Id).Ok, "They can be picked up again");
        }

        // ------------------------------------------------------------------ a device that has gone off

        /// <summary>Last of all: the smoke hangs about in what is filmed after it.</summary>
        private IEnumerator HudDevice(GameController gc)
        {
            GameSession s = gc.Session;
            OpenGround(gc, gc.Player.transform.position, out Vector3 spot, out Vector3 ahead);
            StandAndLook(gc, spot, spot + ahead * 1.3f);
            Structure bomb = GoesOff(gc, "smoke_bomb", Ground(gc, spot + ahead * 1.3f));
            yield return Seconds(0.5f);
            AimAt(gc, bomb.Position.ToUnity() + Vector3.up * 0.1f);
            yield return Seconds(0.5f);
            Check(gc.CurrentPrompt == null || !gc.CurrentPrompt.Contains("Pack up"), "At a smoking bomb: " + (gc.CurrentPrompt ?? "nothing is offered"));
            yield return Capture("hud_22_smoking_bomb");
            s.World.RemoveStructure(bomb.Id);
        }
    }
}
