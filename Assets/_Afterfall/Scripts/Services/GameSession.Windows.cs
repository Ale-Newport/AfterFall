using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Progress;
using Afterfall.Domain.Survival;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    // Windows of the generated buildings: opened, drawn, broken, cleared, boarded up and climbed through by the survivor.
    public sealed partial class GameSession
    {
        /// <summary>Finds windows of the buildings around the survivor.</summary>
        public WindowMap Windows { get; private set; }

        /// <summary>
        /// The height of whatever a body can stand on under a point (a car, a crate, the ground). The game asks its physics; without
        /// one it is the ground or a structure's top.
        /// </summary>
        public Func<Vec3, float> Footing { get; set; }

        partial void CreateWindows()
        {
            Windows = new WindowMap(World, Content);
            Footing = StandingHeight;
            Zombies.Windows = Windows;
            Zombies.Noise.Leaks = Windows.LetsSoundOut;
            Func<Vec3, Vec3, bool> smoke = Zombies.Obscured;
            Zombies.Obscured = (from, to) => (smoke != null && smoke(from, to)) || Windows.Hidden(from + new Vec3(0f, EyeHeight, 0f), to + new Vec3(0f, SeenHeight(to), 0f));
            Events.Subscribe<DeviceWentOff>(e =>
            {
                if (e.Effect == DeviceRules.Blast) BlastWindows(e.Position, e.Radius);
            });
        }

        private readonly List<WindowSite> _blasted = new List<WindowSite>();

        /// <summary>A blast takes the glass out of every window it reaches (<see cref="BlastReach"/>).</summary>
        private void BlastWindows(Vec3 at, float radius)
        {
            _blasted.Clear();
            BlastReach.Windows(World, Content, Windows, at, radius, _blasted);
            foreach (WindowSite site in _blasted) ShatterWindow(site.Key);
        }

        private const float EyeHeight = 1.6f, ChestHeight = 1.3f, LowHeight = 0.7f;

        /// <summary>
        /// How high above their feet somebody at a place is seen: at the chest, or lower for a survivor who crouches (under a
        /// window's sill nobody outside sees them) or lies asleep.
        /// </summary>
        public float SeenHeight(Vec3 at)
        {
            return !Player.InVehicle && Player.Activity.Crouching && Vec3.Distance(at, Player.Position) < 0.5f ? LowHeight : ChestHeight;
        }

        private float StandingHeight(Vec3 at)
        {
            float best = World.Layout.HeightAt(at.X, at.Z);
            foreach (Structure s in World.StructuresNear(at, 4f))
            {
                BuildingDefinition def = Content.Building(s.DefId);
                if (def == null || !s.IsComplete || !def.BlocksMovement) continue;
                float top = s.Position.Y + def.SizeY;
                if (top <= best || top > at.Y + 0.3f) continue;
                Vec3 local = WorldGenerator.Rotate(at - s.Position, -s.Yaw);
                if (Math.Abs(local.X) <= def.SizeX * 0.5f && Math.Abs(local.Z) <= def.SizeZ * 0.5f) best = top;
            }
            return best;
        }

        // ------------------------------------------------------------------ reaching one

        private OpResult AtWindow(string key, out WindowSite site, out WindowState state)
        {
            state = null;
            if (!Windows.TryFind(key, out site)) return OpResult.Fail("missing", "Nothing there.");
            OpResult r = CanWork();
            if (!r.Ok) return r;
            Vec3 at = site.Middle;
            if (Vec3.DistanceXZ(at, Player.Position) > InteractRange + 0.6f + Math.Max(0f, site.Window.Width * 0.5f - 0.8f) || Math.Abs(at.Y - Player.Position.Y - 1f) > 2.4f)
                return OpResult.Fail("too_far", "Move closer.");
            if (Windows.ShutterDown(site.Window)) return OpResult.Fail("shutter", "A steel shutter is down over it.");
            state = World.WindowAt(key);
            return OpResult.Success();
        }

        /// <summary>Whether the survivor is on the room's side of a window.</summary>
        public bool InsideWindow(WindowSite site) => site.Outward(Player.Position) < 0f;

        /// <summary>
        /// Whether one of the infected is in a window, or <paramref name="foe"/>, the one in front of the survivor, stands before it on
        /// their side. One that beats at it from the other side is not in the way: it is what the planks are for.
        /// </summary>
        public bool WindowBlocked(string key, EntityId foe)
        {
            if (Zombies.SomeoneIn(key)) return true;
            return foe.IsValid && World.Zombies.TryGetValue(foe, out ZombieState z) && Windows.TryFind(key, out WindowSite site) && (site.Outward(z.Position) < 0f) == InsideWindow(site);
        }

        /// <summary>The state to change (made now if nobody has touched the window before).</summary>
        private WindowState Touch(WindowSite site)
        {
            WindowState s = World.WindowAt(site.Key);
            if (s == null) World.Windows[site.Key] = s = new WindowState { Drawn = site.Window.DrawnAtFirst };
            return s;
        }

        private void Changed(WindowSite site, WindowState s, WindowChange change)
        {
            s.Found = false;
            if (WindowRules.AsBuilt(site.Window, s)) World.Windows.Remove(site.Key);
            World.MarkChanged();
            Events.Publish(new WindowChanged(site.Key, change, site.Middle));
        }

        private bool Luck(string key, float chance) => DeterministicRandom.Derive(World.Seed, "window:" + World.WindowRolls++ + ":" + key).Chance(chance);

        // ------------------------------------------------------------------ what the fall did to them

        /// <summary>
        /// A city building stands for real from now on. What the fall did to the windows of its front until now
        /// (<see cref="StreetDecor.WindowsOf"/>), so far a picture on its far view, becomes their state, and stays it while the
        /// building stands. A window somebody has changed, and one behind a shutter, is left alone; so are the survivor's own
        /// house and a building that stood already when the game was saved.
        /// </summary>
        public void FrontStands(PlacedPlan building, List<DecorPiece> traces)
        {
            if (Outbreak == null || !World.StandingFronts.Add(building.Plan.Id)) return;
            if (traces == null || World.IsOwnHouse(building.Plan.Id)) return;
            foreach (DecorPiece piece in traces)
            {
                PlanWindow w = StreetDecor.OnWindow(piece) ? StreetDecor.WindowOf(building.Plan, piece) : null;
                if (w != null && World.WindowAt(w.Key) == null && !Windows.ShutterDown(w)) World.Windows[w.Key] = StreetDecor.StateOf(piece, w, World.Seed);
            }
        }

        /// <summary>
        /// The building has given way to its far view again. The windows nobody touched are forgotten: by the next visit the fall may
        /// have got to more of them. A house the survivor made their own keeps what they found there, and so does one too far off to tell.
        /// </summary>
        public void FrontGone(string planId)
        {
            if (!World.StandingFronts.Contains(planId) || !World.KnowsHouse(planId) || World.IsOwnHouse(planId)) return;
            World.StandingFronts.Remove(planId);
            Dictionary<string, WindowState> windows = World.WindowsIn(planId);
            if (windows == null) return;
            foreach (KeyValuePair<string, WindowState> kv in windows)
                if (kv.Value.Found) World.Windows.Remove(kv.Key);
        }

        // ------------------------------------------------------------------ opening, curtains

        /// <summary>Eases a window open: quiet, but it takes a moment. From outside only one that is not latched.</summary>
        public OpResult OpenWindow(string key, double dt)
        {
            OpResult r = AtWindow(key, out WindowSite site, out WindowState s);
            if (!r.Ok) return r;
            if (WindowRules.Broken(s)) return OpResult.Fail("broken", "There is no pane left to open.");
            if (WindowRules.Open(s)) return OpResult.Fail("open", "It is open.");
            if (site.Window.Fixed) return OpResult.Fail("fixed", "It does not open: the pane is set in its frame. Only breaking it would help.");
            if (WindowRules.Planks(s) > 0) return OpResult.Fail("boarded", "It is boarded up. Take the planks off first.");
            if (!InsideWindow(site) && WindowRules.Latched(World.Seed, site.Window, s))
            {
                EmitNoise(site.Middle, WindowRules.OpenNoise, "a window tried");
                return OpResult.Fail("latched", "It is latched from inside.");
            }
            if (!KeepAt("open:" + key, dt, WindowRules.OpenSeconds, out _)) return OpResult.Success();
            s = Touch(site);
            s.Open = true;
            s.Latch = false;
            EmitNoise(site.Middle, WindowRules.OpenNoise, "a window opened");
            Changed(site, s, WindowChange.Opened);
            return OpResult.Success("The window is open.");
        }

        /// <summary>Shuts an open window; from inside it is latched as well.</summary>
        public OpResult CloseWindow(string key)
        {
            OpResult r = AtWindow(key, out WindowSite site, out WindowState s);
            if (!r.Ok) return r;
            if (!WindowRules.Open(s)) return OpResult.Fail("closed", WindowRules.Broken(s) ? "There is no pane left to shut." : "It is shut.");
            if (Zombies.SomeoneIn(key)) return OpResult.Fail("blocked", "Something is in the way!");
            s.Open = false;
            s.Latch = InsideWindow(site);
            EmitNoise(site.Middle, WindowRules.OpenNoise, "a window shut");
            Changed(site, s, WindowChange.Closed);
            return OpResult.Success(s.Latch == true ? "Shut and latched." : "Shut. It cannot be latched from out here.");
        }

        /// <summary>Draws the curtains or the blind of a window, or opens them.</summary>
        public OpResult DrawCurtain(string key)
        {
            OpResult r = AtWindow(key, out WindowSite site, out WindowState s);
            if (!r.Ok) return r;
            if (site.Window.Dress == WindowDress.None) return OpResult.Fail("bare", "Nothing hangs at this window.");
            if (!InsideWindow(site)) return OpResult.Fail("outside", "They hang on the inside.");
            bool drawn = !WindowRules.Drawn(site.Window, s);
            s = Touch(site);
            s.Drawn = drawn;
            Changed(site, s, WindowChange.Curtain);
            return OpResult.Success("");
        }

        // ------------------------------------------------------------------ breaking

        /// <summary>
        /// One blow at a window with what is in hand or, at the glass, with whatever tool is carried or an elbow: planks give way to an
        /// axe or a sledgehammer only, the glass breaks at once, and a second blow knocks the splinters out.
        /// </summary>
        public OpResult StrikeWindow(string key)
        {
            OpResult r = AtWindow(key, out WindowSite site, out WindowState s);
            if (!r.Ok) return r;
            if (Now < Player.NextActionTime) return OpResult.Fail("busy", "");
            bool planks = WindowRules.Planks(s) > 0, inHand = EquippedItem?.Tool != null;
            if (planks && !BreakInRules.BreaksDoors(EquippedItem)) return OpResult.Fail("tool_required", "Only an axe or a sledgehammer gets through planks. A crowbar or a hammer takes them off.");
            if (!planks && WindowRules.Broken(s) && (s.Cleared || !inHand)) return OpResult.Fail("broken", s.Cleared ? "Nothing is left of the glass." : "Knock the splinters out with a tool, or pick them out with care.");
            if (!planks && WindowRules.Open(s)) return OpResult.Fail("open", "It is open.");
            if (!Tire(SwingCost(false))) return OpResult.Fail("exhausted", "Too exhausted to swing.");
            bool withTool = inHand || CarriedTool(WindowRules.SmashActions).Found;
            Player.NextActionTime = Now + (inHand ? EquippedItem.Tool.Cooldown * Modifier(Mod.MeleeCooldown) : WindowRules.SmashSeconds);
            s = Touch(site);
            if (planks)
            {
                WearEquipped(Math.Max(1, EquippedItem.Tool.WearPerUse));
                EmitNoise(site.Middle, BreakInRules.BlowNoise, "planks broken down");
                WindowRules.Hit(s, Math.Min(s.PlankHealth, BreakInRules.BlowDamage(EquippedItem) * Modifier(Mod.MeleeDamage)), out bool gone);
                Changed(site, s, gone ? WindowChange.Unboarded : WindowChange.Struck);
                int left = WindowRules.Planks(s);
                return OpResult.Success(left == 0 ? "The last plank breaks away." : gone ? $"A plank breaks. {left} left." : "Splinters fly. The planks hold.");
            }
            if (s.Broken)
            {
                s.Cleared = true;
                EmitNoise(site.Middle, WindowRules.TapNoise, "glass knocked out");
                Changed(site, s, WindowChange.Cleared);
                return OpResult.Success("You knock the last of the glass out.");
            }
            bool byStealth = !InsideWindow(site);
            BreakGlass(site, s);
            if (byStealth)
            {
                Did(Deeds.BreakIn);
                AlarmAtWindow(site);
            }
            if (!withTool && Luck(key, WindowRules.SmashCut)) Injure(WoundKind.Shard, "right hand", "The glass goes into your hand:");
            return OpResult.Success("The window breaks.");
        }

        /// <summary>A shot, a blast, or anything else that goes through it, takes the pane out.</summary>
        public bool ShatterWindow(string key)
        {
            if (!Windows.TryFind(key, out WindowSite site) || Windows.ShutterDown(site.Window)) return false;
            WindowState s = World.WindowAt(key);
            if (WindowRules.Broken(s) || WindowRules.Open(s)) return false;
            BreakGlass(site, Touch(site));
            return true;
        }

        private void BreakGlass(WindowSite site, WindowState s)
        {
            WindowRules.Break(s);
            EmitNoise(site.Middle, WindowRules.BreakNoise, "glass breaking");
            Changed(site, s, WindowChange.Broken);
        }

        /// <summary>Picks the splinters out of the frame of a broken window: slow, quiet and safe.</summary>
        public OpResult ClearWindow(string key, double dt)
        {
            OpResult r = AtWindow(key, out WindowSite site, out WindowState s);
            if (!r.Ok) return r;
            if (!WindowRules.Splinters(s)) return OpResult.Fail("clear", "There are no splinters in it.");
            if (WindowRules.Planks(s) > 0) return OpResult.Fail("boarded", "It is boarded up. Take the planks off first.");
            bool done = KeepAt("clear:" + key, dt, WindowRules.ClearSeconds, out bool beat);
            if (beat || done) EmitNoise(site.Middle, WindowRules.ClearNoise, "glass cleared");
            if (!done) return OpResult.Success();
            s.Cleared = true;
            Changed(site, s, WindowChange.Cleared);
            return OpResult.Success("The frame is clear of glass.");
        }

        // ------------------------------------------------------------------ planks

        /// <summary>Nails planks across a window, from either side: one for every <see cref="PlankRules.BoardSeconds"/> of work with a hammer.</summary>
        public OpResult BoardWindow(string key, double dt)
        {
            OpResult r = AtWindow(key, out WindowSite site, out WindowState s);
            if (!r.Ok) return r;
            string problem = WindowRules.BoardProblem(s, Player.Inventory);
            if (problem.Length == 0 && Zombies.SomeoneIn(key)) problem = "Something is climbing through!";
            if (problem.Length > 0) return OpResult.Fail("cannot_board", problem);
            ToolRef hammer = CarriedTool("hammer");
            if (!hammer.Found) return OpResult.Fail("tool_required", "Nailing planks up needs a hammer.");
            bool done = KeepAt("board:" + key, dt, PlankRules.BoardSeconds / Math.Max(0.25f, Modifier(Mod.BuildSpeed)), out bool beat);
            if (beat || done) EmitNoise(site.Middle, PlankRules.BoardNoise, "hammering");
            if (!done) return OpResult.Success();
            if (!PlankRules.Use(Player.Inventory)) return OpResult.Fail("materials", $"Each plank takes one wooden plank and {PlankRules.NailsEach} nails.");
            s = Touch(site);
            s.PlankHealth = PlankRules.WithOneMore(s.PlankHealth);
            ToolActions.Wear(CarriedTool("hammer"));
            Practise(SkillIds.Building, 2f);
            Did(Deeds.Board);
            int n = WindowRules.Planks(s);
            Changed(site, s, WindowChange.Boarded);
            return OpResult.Success(n == 1 ? "Nailed a plank across the window." : $"Nailed a plank across the window ({n} of {PlankRules.MaxPlanks})." + (n == WindowRules.PlanksThatHide ? " Nobody sees in now." : ""));
        }

        /// <summary>Prises every plank off a boarded window with a crowbar or a hammer; half of them stay whole.</summary>
        public OpResult UnboardWindow(string key, double dt)
        {
            OpResult r = AtWindow(key, out WindowSite site, out WindowState s);
            if (!r.Ok) return r;
            int n = WindowRules.Planks(s);
            if (n == 0) return OpResult.Fail("not_boarded", "There are no planks on it.");
            ToolRef tool = CarriedTool(PlankRules.RemoveTools);
            if (!tool.Found) return OpResult.Fail("tool_required", "Taking the planks off needs a crowbar or a hammer.");
            bool done = KeepAt("unboard:" + key, dt, PlankRules.RemoveSeconds * n / Math.Max(0.25f, Modifier(Mod.BuildSpeed)), out bool beat);
            if (beat || done) EmitNoise(site.Middle, PlankRules.RemoveNoise, "prying planks off");
            if (!done) return OpResult.Success();
            PlankRules.Saved(n, out int planks, out int nails);
            s.PlankHealth = 0f;
            GiveToPlayerOrDrop(new ItemAmount(DismantleRules.PlankItem, planks), "Planks");
            GiveToPlayerOrDrop(new ItemAmount(DismantleRules.NailItem, nails), "Nails");
            ToolActions.Wear(tool);
            Changed(site, s, WindowChange.Unboarded);
            return OpResult.Success($"Took the planks off. Still good: {Counted.Of(planks, "plank")} and {Counted.Of(nails, "nail")}.");
        }

        // ------------------------------------------------------------------ climbing

        /// <summary>
        /// Whether the survivor can climb through a window now, and from where to where. A window high above the ground is refused
        /// unless something stands under it.
        /// </summary>
        public OpResult CanClimb(string key, out Vec3 from, out Vec3 to)
        {
            from = to = default;
            OpResult r = AtWindow(key, out WindowSite site, out WindowState s);
            if (!r.Ok) return r;
            if (WindowRules.Planks(s) > 0) return OpResult.Fail("boarded", "It is boarded up. Take the planks off first.");
            if (!WindowRules.Passable(s)) return OpResult.Fail("shut", site.Window.Fixed ? "Break the window first." : "Open or break the window first.");
            if (Zombies.SomeoneIn(key)) return OpResult.Fail("blocked", "Something is in the way!");
            if (!Windows.TryWay(site, !InsideWindow(site), Footing, out from, out to, out string problem)) return OpResult.Fail("no_way", problem);
            return OpResult.Success();
        }

        /// <summary>The survivor has climbed through: splinters left in the frame may have cut them.</summary>
        public void ClimbedThrough(string key)
        {
            if (!Windows.TryFind(key, out WindowSite site)) return;
            EmitNoise(site.Middle, WindowRules.ClimbNoise, "climbing");
            Tire(4f);
            if (WindowRules.Splinters(World.WindowAt(key)) && Luck(key, WindowRules.ClimbCut)) Injure(WoundKind.Shard, "left calf", "You climb over broken glass:");
        }

        // ------------------------------------------------------------------ the alarm of the house

        // A pane of the ground floor knocked in from outside sets off the building's alarm, as its street door would.
        private void AlarmAtWindow(WindowSite site)
        {
            if (site.Window.Floor != 0) return;
            float beside = site.Window.Width * 0.5f + 0.35f, wall = site.Window.Wall.Thickness * 0.5f + 0.02f;
            float yaw = site.Building.Yaw + (float)(Math.Atan2(-site.Window.OutX, -site.Window.OutZ) * 180.0 / Math.PI);
            RaiseAlarm(site.Building.Plan.Id, AlarmRules.IsShop(site.Building.Plan, true), site.Middle, site.At(beside, 1.5f, -wall), yaw);
        }
    }
}
