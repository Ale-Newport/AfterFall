using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using Afterfall.Presentation.UI;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The scripted tour's windows (<c>-afterfall-tour-scene windows</c>) in the survivor's own house: curtains drawn, one eased
    /// open and climbed, one broken and cleared, one boarded up, each from inside and outside; an infected that comes in by one,
    /// and one in whose face a plank is nailed up; and the home on the map and in the journal.
    /// </summary>
    public sealed partial class AutoTour
    {
        partial void RegisterWindowsScenes() => _scenes["windows"] = WindowsScene;

        private IEnumerator WindowsScene(GameController gc)
        {
            GameSession s = gc.Session;
            WorldState w = s.World;
            StartingHome home = w.Home;
            Check(home != null, "The game began with a house of one's own");
            if (home == null) yield break;
            SteadyBody(gc);
            RemoveZombies(gc);
            SkipTo(gc, 11);
            Inventory bag = s.Player.Inventory;
            foreach (string item in new[] { "hammer", "crowbar" }) bag.TryAdd(item, 1);
            bag.TryAdd("planks", 8);
            bag.TryAdd("nails", 24);

            PlacedPlan house = NearbyBuildings(w, home).FirstOrDefault(b => b.Plan.Id == home.Plan);
            Vector3 middle = house.Origin.ToUnity(), door = home.Door.ToUnity();
            StandAndLook(gc, door, middle + Vector3.up);
            string half = "No. " + home.Name.Split(' ')[0];
            bool Ours(PlanWindow x)
            {
                string of = Safehouse.HouseholdOf(house.Plan.RoomAt(x.Floor, x.X - x.OutX * 0.5f, x.Z - x.OutZ * 0.5f));
                return of.Length == 0 || of == half;
            }
            List<WindowSite> sites = PlanWindows.On(house.Plan, 0).Where(x => !x.Fixed && Ours(x)).Select(x => new WindowSite(house, x)).ToList();
            yield return Until(() => gc.NavReady && sites.All(x => WindowPane.At(x.Key) != null), 40f);
            yield return Seconds(1.5f);
            Check(sites.Count > 0 && sites.All(x => WindowPane.At(x.Key) != null), $"{home.Name}: {sites.Count} windows of its ground floor stand");
            if (sites.Count == 0) yield break;
            sites = sites.Where(x => s.Windows.TryWay(x, true, s.Windows.Ground, out _, out _, out _)).ToList();
            Check(sites.Count >= 2, $"A body gets through {sites.Count} of them");
            if (sites.Count < 2) yield break;
            WindowSite first = sites.OrderBy(x => x.Window.Dress == WindowDress.Curtains ? 0 : 1).ThenBy(x => x.Window.OutZ > 0f ? 0 : 1).First();
            WindowSite second = sites.Where(x => x.Key != first.Key).OrderBy(x => x.Window.OutZ > 0f ? 0 : 1).First();

            var side = new GameObject("Tour side camera").AddComponent<Camera>();
            side.CopyFrom(gc.CameraRig.Camera);
            side.fieldOfView = 50f;
            side.depth = gc.CameraRig.Camera.depth + 1f;
            CameraSetup.EnablePostProcessing(side);
            side.enabled = false;
            try
            {
                // ---- curtains
                yield return AtWindow(gc, first, true, 1f);
                Line("At the window: " + gc.CurrentPrompt);
                Check((gc.CurrentPrompt ?? "").Contains("Open the window"), "It can be opened");
                yield return Capture("wi01_inside_shut");
                yield return FromInside(side, first, "wi02_room_curtains_open");
                bool drew = gc.DrawCurtainAhead();
                yield return Seconds(1.2f);
                Check(drew && WindowRules.Drawn(first.Window, w.WindowAt(first.Key)), "Drew what hangs at it");
                Check(s.Windows.Hidden(first.At(0f, 1.6f, 4f), first.At(0f, 1.3f, -1.2f)), "Nobody outside sees in now");
                yield return FromInside(side, first, "wi03_room_curtains_drawn");
                yield return FromOutside(gc, side, first, "wi04_street_curtains_drawn");
                gc.DrawCurtainAhead();
                yield return Seconds(0.6f);

                // ---- eased open, and out through it
                WindowPane pane = WindowPane.At(first.Key);
                float began = Time.time;
                gc.UseWindow(pane);
                while (!WindowRules.Open(w.WindowAt(first.Key)) && Time.time - began < 6f)
                {
                    gc.EaseWindow(pane, Time.deltaTime);
                    yield return null;
                }
                Check(WindowRules.Open(w.WindowAt(first.Key)), $"Eased it open in {Time.time - began:0.0} s");
                yield return Seconds(1f);
                Line("At the open window: " + gc.CurrentPrompt);
                yield return FromInside(side, first, "wi05_room_open");
                yield return FromOutside(gc, side, first, "wi06_street_open");
                yield return Climb(gc, side, first, "wi07_climbing_out");
                Check(first.Outward(s.Player.Position) > 0f && gc.Player.IsGrounded, "Outside, on the ground");
                yield return Until(() => gc.WindowWays > 0, 6f);
                Check(gc.WindowWays > 0, $"{gc.WindowWays} way(s) through windows on the NavMesh");
                yield return AtWindow(gc, first, false, 0.9f);
                gc.ScriptedHold = Held.TakeApart;
                yield return Until(() => !WindowRules.Open(w.WindowAt(first.Key)), 4f);
                gc.ScriptedHold = Held.None;
                Check(!WindowRules.Open(w.WindowAt(first.Key)), "Shut it again from outside");
                yield return Seconds(0.6f);

                // ---- broken with the crowbar, cleared
                s.SelectHotbar(Slot(bag, "crowbar"));
                yield return Seconds(0.4f);
                gc.ScriptedHold = Held.TakeApart;
                yield return Until(() => WindowRules.Broken(w.WindowAt(first.Key)), 12f);
                gc.ScriptedHold = Held.None;
                Check(WindowRules.Broken(w.WindowAt(first.Key)), "Broke the glass");
                yield return Seconds(1.5f);
                Line("At the broken window: " + gc.CurrentPrompt);
                yield return FromOutside(gc, side, first, "wi08_street_broken");
                yield return FromInside(side, first, "wi09_room_broken");
                gc.ScriptedHold = Held.TakeApart;
                yield return Until(() => w.WindowAt(first.Key).Cleared, 12f);
                gc.ScriptedHold = Held.None;
                yield return Seconds(1f);
                Check(w.WindowAt(first.Key).Cleared, "Cleared the splinters out");
                yield return FromOutside(gc, side, first, "wi10_street_cleared");
                yield return Climb(gc, side, first, "wi11_climbing_in");
                Check(first.Outward(s.Player.Position) < 0f && s.Player.Vitals.Wounds.Count == 0, "Inside again, unhurt");

                // ---- boarded up
                yield return AtWindow(gc, second, true, 1f);
                Line("At the second window: " + gc.CurrentPrompt);
                gc.ScriptedHold = Held.BoardUp;
                yield return Until(() => WindowRules.Planks(w.WindowAt(second.Key)) >= 1, 12f);
                yield return Seconds(1f);
                yield return Capture("wi12_nailing_up");
                yield return Until(() => WindowRules.Planks(w.WindowAt(second.Key)) >= PlankRules.MaxPlanks, 25f);
                gc.ScriptedHold = Held.None;
                yield return Seconds(1.5f);
                Check(WindowRules.Planks(w.WindowAt(second.Key)) == PlankRules.MaxPlanks, $"{WindowRules.Planks(w.WindowAt(second.Key))} planks across it");
                yield return FromInside(side, second, "wi13_room_boarded");
                yield return FromOutside(gc, side, second, "wi14_street_boarded");
                // Under a cloud less of the sun comes through the shadows into the rooms: the wall must not turn black.
                s.Weather.Hold(Afterfall.Domain.Weather.WeatherKind.Overcast);
                Vector3 behind = second.At(0f, 1f, -0.5f).ToUnity();
                yield return Until(() => CloudShadows.Leave(behind) < 0.8f, P(60f));
                Line($"The clouds leave {CloudShadows.Leave(behind):0.00} of the sun over the house");
                yield return FromInside(side, second, "wi14_room_boarded_under_a_cloud");
                s.Weather.Hold(Afterfall.Domain.Weather.WeatherKind.Clear);

                // ---- from upstairs only with something to stand on
                PlanWindow upper = house.Plan.Floors > 1 ? PlanWindows.On(house.Plan, 1).FirstOrDefault(x => !x.Fixed && Ours(x)) : null;
                if (upper != null)
                {
                    var above = new WindowSite(house, upper);
                    w.Windows[upper.Key] = new WindowState { Open = true };
                    StandAndLook(gc, above.At(0f, 0.05f, -0.9f).ToUnity(), above.Middle.ToUnity());
                    yield return Seconds(1f);
                    OpResult jump = s.CanClimb(upper.Key, out _, out _);
                    Check(!jump.Ok, "Upstairs: " + jump.Message);
                    w.Windows.Remove(upper.Key);
                }

                // ---- home, in the journal and on the map
                yield return AtWindow(gc, first, true, 1.2f);
                OpResult marked = s.MarkHome();
                Check(marked.Ok && w.Safehouse != null, marked.Message);
                gc.Ui.ToggleJournal();
                yield return Seconds(0.8f);
                Check(gc.Ui.CurrentWindow is JournalWindow, "The journal says: " + w.Safehouse?.Reading.Describe());
                yield return Capture("wi15_journal_home");
                gc.Ui.CloseWindow();
                gc.Ui.ToggleWorldMap();
                yield return Seconds(1f);
                yield return Capture("wi16_map_home");
                gc.Ui.CloseWindow();
                yield return Seconds(0.3f);

                // ---- an infected comes in by the broken one
                yield return Intruder(gc, side, first, "wi17", true);
                // ---- the key held at the window while one climbs in, with a crate beside it
                yield return KeyHeld(gc, first);
                // ---- a blow of what is in hand
                yield return NewGlass(gc, second);
                yield return AtWindow(gc, second, true, 1f);
                s.SelectHotbar(Slot(bag, "crowbar"));
                yield return Seconds(0.5f);
                Check(gc.SwingHeld(false), "Swings the crowbar at the second window");
                yield return Until(() => WindowRules.Broken(w.WindowAt(second.Key)), 3f);
                Check(WindowRules.Broken(w.WindowAt(second.Key)), "The blow goes through the glass");
                // ---- and one that has to break the glass first
                yield return NewGlass(gc, second);
                yield return Intruder(gc, side, second, "wi19", false);

                // ---- what a change costs
                pane = WindowPane.At(first.Key);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 20; i++) pane.Show(w.WindowAt(first.Key));
                Line($"Drawing one changed window again takes {watch.Elapsed.TotalMilliseconds / 20.0:0.00} ms; {w.Windows.Count} changed windows");
            }
            finally
            {
                Time.timeScale = 1f;
                gc.ScriptedHold = Held.None;
                Destroy(side.gameObject);
                RemoveZombies(gc);
            }
        }

        /// <summary>Stands the survivor before a window, looking at it.</summary>
        private static IEnumerator AtWindow(GameController gc, WindowSite site, bool inside, float away)
        {
            Vector3 at = site.At(0f, 0.05f, inside ? -away : away).ToUnity();
            StandAndLook(gc, at, site.Middle.ToUnity());
            Vector3 d = site.Middle.ToUnity() - at;
            foreach (float pitch in new[] { 8f, 2f, 14f, 20f, -4f })
            {
                gc.CameraRig.Look(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, pitch);
                yield return Seconds(0.5f);
                if (gc.WindowAhead != null && gc.WindowAhead.Key == site.Key) yield break;
            }
        }

        private IEnumerator Climb(GameController gc, Camera side, WindowSite site, string picture)
        {
            WindowPane pane = WindowPane.At(site.Key);
            Check(gc.ClimbWindow(pane), "Climbs");
            bool outward = site.Outward(gc.Session.Player.Position) < 0f;
            // From the side they are going to.
            PlaceInside(side, site, outward ? 2.6f : -2.4f, 1.3f);
            yield return Until(() => !gc.Player.InWindow || gc.Player.WindowProgress > 0.42f, 5f);
            yield return Still(picture);
            yield return Until(() => !gc.Player.InWindow || gc.Player.WindowProgress > 0.66f, 5f);
            yield return Still(picture + "_over");
            yield return Until(() => !gc.Player.InWindow, 5f);
            side.enabled = false;
            yield return Seconds(0.5f);
        }

        /// <summary>Puts the side camera a little to one side of a window, inside (a negative distance) or outside, where it sees all of it.</summary>
        private static void PlaceInside(Camera side, WindowSite site, float outward, float along)
        {
            Vector3 middle = site.Middle.ToUnity(), best = site.At(0f, 1.55f, outward).ToUnity();
            float most = -1f;
            foreach (float far in new[] { 1f, 0.85f, 0.7f, 0.55f })
                foreach (float beside in new[] { along, -along, along * 0.5f, -along * 0.5f, 0f })
                {
                    Vector3 eye = site.At(beside, 1.55f, outward * far).ToUnity();
                    if (Physics.CheckSphere(eye, 0.18f, ViewMask, QueryTriggerInteraction.Ignore)) continue;
                    float worth = far + Mathf.Abs(beside) * 0.2f;
                    foreach (float x in new[] { -0.4f, 0f, 0.4f })
                        foreach (float y in new[] { -0.5f, 0.4f })
                            if (GlassSight.Clear(eye, site.At(x * site.Window.Width, (site.Window.Opening.Bottom + site.Window.Opening.Top) * 0.5f + y, outward > 0f ? 0.12f : -0.12f).ToUnity())) worth += 1f;
                    if (worth <= most) continue;
                    most = worth;
                    best = eye;
                }
            side.transform.SetPositionAndRotation(best, Quaternion.LookRotation(middle - best));
            side.enabled = true;
        }

        private IEnumerator FromInside(Camera side, WindowSite site, string name)
        {
            PlaceInside(side, site, -3.2f, 1.2f);
            yield return Seconds(0.6f);
            yield return Capture(name);
            side.enabled = false;
        }

        private IEnumerator FromOutside(GameController gc, Camera side, WindowSite site, string name)
        {
            Vector3 middle = site.Middle.ToUnity();
            float bearing = Mathf.Atan2(site.At(0f, 0f, 1f).X - site.At(0f, 0f, 0f).X, site.At(0f, 0f, 1f).Z - site.At(0f, 0f, 0f).Z) * Mathf.Rad2Deg;
            Vector3 eye = EyeFor(gc, middle, 3.8f, 1.65f, bearing + 18f);
            side.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(middle - eye));
            side.enabled = true;
            yield return Seconds(0.6f);
            yield return Capture(name);
            side.enabled = false;
        }

        /// <summary>The window as it was built, whatever has been done to it.</summary>
        private static IEnumerator NewGlass(GameController gc, WindowSite site)
        {
            gc.Session.World.Windows.Remove(site.Key);
            gc.Session.World.MarkChanged();
            WindowPane.At(site.Key)?.Show(null);
            gc.CityBuildings?.RefitFloor(site.Building.Plan.Id, 0);
            yield return Seconds(2f);
        }

        /// <summary>
        /// X is held at an open window, a crate of the survivor's own beside it, and one of the infected climbs in between: the crate
        /// stays whole. Pressed at the crate itself, the same key takes it down.
        /// </summary>
        private IEnumerator KeyHeld(GameController gc, WindowSite site)
        {
            GameSession s = gc.Session;
            Structure crate = SetDown(gc, "storage_crate", site.At(1.2f, 0f, -0.75f).ToUnity(), 0f);
            yield return AtWindow(gc, site, true, 2.2f);
            Check(gc.WindowAhead != null && gc.WindowAhead.Key == site.Key, "The window is meant, not the crate beside it: " + gc.CurrentPrompt);
            gc.ScriptedHold = Held.TakeApart;
            ZombieState z = s.Zombies.Spawn(Ground(gc, site.At(0.3f, 0f, 5f).ToUnity()).ToSim(), "wanderer", s.Rng);
            z.Yaw = Mathf.Atan2(site.Middle.X - z.Position.X, site.Middle.Z - z.Position.Z) * Mathf.Rad2Deg;
            z.Health = 500f;
            yield return Until(() => z.IsClimbing, 40f);
            yield return Until(() => !z.IsClimbing || z.Climb < WindowRules.InfectedClimbSeconds * 0.5f, 6f);
            yield return Still("wi18_key_held_at_the_window");
            yield return Until(() => !z.IsClimbing, 6f);
            // As long again as it takes to demolish something.
            yield return Seconds(1.6f);
            gc.ScriptedHold = Held.None;
            Check(site.Outward(z.Position) < 0f && s.World.Structures.ContainsKey(crate.Id), "The crate beside the window stays whole, however long X is held");
            RemoveZombies(gc);
            s.Player.Vitals.Wounds.Clear();
            s.Player.Vitals.Health = s.Player.Vitals.MaxHealth;
            // The body turns too: what is not right under the crosshair is offered only to one who stands before it.
            yield return Until(() =>
            {
                AimAt(gc, crate.Position.ToUnity() + Vector3.up * 0.4f);
                gc.Player.FaceAim();
                return (gc.CurrentPrompt ?? "").Contains("Demolish");
            }, 5f);
            Line("At the crate: " + gc.CurrentPrompt);
            gc.ScriptedHold = Held.TakeApart;
            yield return Until(() => !s.World.Structures.ContainsKey(crate.Id), 4f);
            gc.ScriptedHold = Held.None;
            Check(!s.World.Structures.ContainsKey(crate.Id), "Pressed at the crate itself, X takes it down");
            if (s.World.Structures.ContainsKey(crate.Id)) TakeAway(gc, crate);
            yield return Seconds(0.3f);
        }

        /// <summary>A plank is nailed up while one of the infected beats at the glass; then it is off again, and the infected goes on.</summary>
        private IEnumerator InItsFace(GameController gc, WindowSite site, string picture)
        {
            GameSession s = gc.Session;
            yield return AtWindow(gc, site, true, 1.1f);
            string offered = gc.CurrentPrompt ?? "";
            Check(StealthRules.Pressed(s.World, s.Player.Position, ReachRules.FightRange) && offered.Contains("[Hold F] Nail up a plank"), "With one of them beating at the glass: " + offered);
            yield return Still(picture + "_offered_under_attack");
            // As from its first blow: the pictures took their time, and the third one breaks the glass before a plank is up.
            WindowState w = s.World.WindowAt(site.Key);
            if (w != null) w.GlassHealth = WindowRules.GlassHealth;
            gc.ScriptedHold = Held.BoardUp;
            yield return Until(() => WindowRules.Planks(s.World.WindowAt(site.Key)) >= 1 || s.Zombies.SomeoneIn(site.Key), 8f);
            gc.ScriptedHold = Held.None;
            w = s.World.WindowAt(site.Key);
            Check(WindowRules.Planks(w) >= 1, "A plank goes up in its face");
            yield return Capture(picture + "_boarded_under_attack");
            if (w != null) w.PlankHealth = 0f;
            s.World.MarkChanged();
            WindowPane.At(site.Key)?.Show(w);
            yield return AtWindow(gc, site, true, 2.2f);
        }

        /// <summary>An infected outside sees the survivor in the room and comes in by the window.</summary>
        private IEnumerator Intruder(GameController gc, Camera side, WindowSite site, string picture, bool open)
        {
            GameSession s = gc.Session;
            RemoveZombies(gc);
            yield return AtWindow(gc, site, true, 2.2f);
            ZombieState z = s.Zombies.Spawn(Ground(gc, site.At(0.3f, 0f, open ? 5f : 3.5f).ToUnity()).ToSim(), "wanderer", s.Rng);
            z.Yaw = Mathf.Atan2(site.Middle.X - z.Position.X, site.Middle.Z - z.Position.Z) * Mathf.Rad2Deg;
            z.Health = 500f;
            yield return Until(() => gc.Sync.ZombieViewOf(z.Id) != null, 10f);
            if (!open)
            {
                yield return Until(() => z.AtWindow == site.Key || z.IsClimbing, 30f);
                Check(z.AtWindow == site.Key, "It goes for the glass");
                yield return FromOutside(gc, side, site, picture + "_at_the_glass");
                yield return InItsFace(gc, site, picture);
                yield return Until(() => WindowRules.Broken(s.World.WindowAt(site.Key)), 40f);
                Check(WindowRules.Broken(s.World.WindowAt(site.Key)), "It breaks the glass");
            }
            yield return Until(() => z.IsClimbing, 40f);
            Check(z.IsClimbing, $"An infected climbs in ({z.Mode}, {site.Outward(z.Position):0.0} m from the wall)");
            PlaceInside(side, site, -2.6f, 1.3f);
            yield return Until(() => !z.IsClimbing || z.Climb < WindowRules.InfectedClimbSeconds * 0.56f, 6f);
            Check(!(gc.CurrentPrompt ?? "").Contains("Climb through"), "Nothing is said of the window it is in: " + (gc.CurrentPrompt ?? "no prompt"));
            yield return Still(picture + "_infected_in_the_window");
            yield return Until(() => !z.IsClimbing || z.Climb < WindowRules.InfectedClimbSeconds * 0.3f, 6f);
            yield return Still(picture + "_infected_over");
            yield return Until(() => !z.IsClimbing, 6f);
            yield return Seconds(0.3f);
            yield return Still(picture + "_infected_inside");
            side.enabled = false;
            Check(site.Outward(z.Position) < 0f, $"It is in the room, {-site.Outward(z.Position):0.0} m from the window");
            ZombieView body = gc.Sync.ZombieViewOf(z.Id);
            yield return Until(() => body == null || body.OnNavMesh, 3f);
            Check(body != null && body.OnNavMesh, "It walks on from there");
            Check(s.Player.Vitals.Health > 0f, $"The survivor has {s.Player.Vitals.Health:0} health");
            RemoveZombies(gc);
            s.Player.Vitals.Wounds.Clear();
            s.Player.Vitals.Health = s.Player.Vitals.MaxHealth;
            yield return Seconds(0.5f);
        }
    }
}
