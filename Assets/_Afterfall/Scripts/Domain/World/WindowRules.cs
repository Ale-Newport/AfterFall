using System;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;

namespace Afterfall.Domain.World
{
    /// <summary>
    /// Windows of generated buildings: what opens, breaks, covers and boards them, and who gets or sees through. Planks are the
    /// same as on a door (<see cref="PlankRules"/>).
    /// </summary>
    public static class WindowRules
    {
        /// <summary>Blows at a pane: an infected needs three, a tool or a fist of the survivor's one.</summary>
        public const float GlassHealth = 50f;

        /// <summary>How far a pane is heard breaking, a tap on it, a window opened with care, splinters knocked out and a body going through.</summary>
        public const float BreakNoise = 20f, TapNoise = 10f, OpenNoise = 2f, ClearNoise = 5f, ClimbNoise = 4f;

        /// <summary>The chance of glass in the hand of whoever knocks a pane out without a tool, and in whoever climbs over the splinters.</summary>
        public const float SmashCut = 0.35f, ClimbCut = 0.25f;

        public const float SmashSeconds = 0.9f, ClearSeconds = 3f, OpenSeconds = 1.5f;

        /// <summary>Seconds a climb takes the survivor, and one of the infected.</summary>
        public const float ClimbSeconds = 1.4f, InfectedClimbSeconds = 2.5f;

        /// <summary>How far below the sill the feet of a climber are at the top: the legs are drawn up over it.</summary>
        public const float Tuck = 0.25f;

        /// <summary>The share of windows whose people left them latched.</summary>
        public const float LatchedShare = 0.3f;

        /// <summary>So many planks leave nothing to look through.</summary>
        public const int PlanksThatHide = 3;

        /// <summary>The highest sill a body gets over from the ground on that side, and the deepest drop on the far side of it.</summary>
        public const float Reach = 1.9f, Drop = 2.6f;

        /// <summary>What is needed to knock a pane out without risking a hand.</summary>
        public const string SmashActions = "hammer|pry|chop|mine";

        public static bool Broken(WindowState s) => s != null && s.Broken;
        public static bool Open(WindowState s) => s != null && s.Open && !s.Broken;
        public static bool Splinters(WindowState s) => s != null && s.Broken && !s.Cleared;
        public static bool Drawn(PlanWindow w, WindowState s) => w.Dress != WindowDress.None && (s?.Drawn ?? w.DrawnAtFirst);

        /// <summary>Planks across it, as <see cref="PlankRules.Count(Structure)"/> counts them.</summary>
        public static int Planks(WindowState s) => s == null ? 0 : PlankRules.Count(s.PlankHealth);

        /// <summary>Whether two states of one window cannot be told apart from the street.</summary>
        public static bool LooksLike(WindowState a, WindowState b) =>
            a.Broken == b.Broken && a.Cleared == b.Cleared && a.Open == b.Open && a.Drawn == b.Drawn && Planks(a) == Planks(b);

        /// <summary>Latched from inside: as its people left it, or as somebody last did.</summary>
        public static bool Latched(int seed, PlanWindow w, WindowState s) => !w.Fixed && (s?.Latch ?? DeterministicRandom.Derive(seed, "latch:" + w.Key).Chance(LatchedShare));

        /// <summary>Nothing left to break: neither glass nor planks are in the way of a body.</summary>
        public static bool Passable(WindowState s) => s != null && (s.Broken || s.Open) && s.PlankHealth <= 0f;

        /// <summary>Nobody sees through it: something is drawn across it or it is boarded up.</summary>
        public static bool Hides(PlanWindow w, WindowState s) => Drawn(w, s) || Planks(s) >= PlanksThatHide;

        /// <summary>Whether sounds pass it nearly unhindered.</summary>
        public static bool LetsSoundOut(WindowState s) => s != null && (s.Broken || s.Open) && Planks(s) < PlanksThatHide;

        /// <summary>Whether a changed window is in every way as its plan drew it.</summary>
        public static bool AsBuilt(PlanWindow w, WindowState s) =>
            !s.Broken && !s.Open && s.PlankHealth <= 0f && s.GlassHealth >= GlassHealth && !s.Latch.HasValue && s.Drawn == w.DrawnAtFirst;

        /// <summary>Whether it no longer looks as the building's mesh shows it.</summary>
        public static bool Redrawn(PlanWindow w, WindowState s) => s != null && (s.Broken || s.Open || s.PlankHealth > 0f || (w.Dress != WindowDress.None && s.Drawn != w.DrawnAtFirst));

        /// <summary>How much of its daylight a changed window still lets in, 0 to 1 (a bathroom's blind was always down).</summary>
        public static float Light(PlanWindow w, WindowState s)
        {
            if (s == null) return 1f;
            float light = Math.Max(0.04f, 1f - 0.24f * Planks(s));
            return Drawn(w, s) && !w.DrawnAtFirst ? light * 0.16f : light;
        }

        /// <summary>A blow takes the planks first, then the glass. True when that was the last of the glass.</summary>
        public static bool Hit(WindowState s, float amount, out bool plankGone)
        {
            int planks = Planks(s);
            s.Found = false;
            float left = Math.Max(0f, amount - s.PlankHealth);
            s.PlankHealth = Math.Max(0f, s.PlankHealth - amount);
            plankGone = Planks(s) < planks;
            if (left <= 0f || s.Broken || s.Open) return false;
            s.GlassHealth -= left;
            if (s.GlassHealth > 0f) return false;
            Break(s);
            return true;
        }

        public static void Break(WindowState s)
        {
            s.Broken = true;
            s.Cleared = s.Open = false;
            s.GlassHealth = 0f;
            s.Latch = false;
        }

        /// <summary>Why a plank cannot go across it, or "".</summary>
        public static string BoardProblem(WindowState s, Inventory bag)
        {
            if (Open(s)) return "Close the window before boarding it up.";
            return PlankRules.RoomProblem(s?.PlankHealth ?? 0f, bag);
        }

        /// <summary>"boarded up with 2 planks, broken, curtains drawn": what a look at it tells.</summary>
        public static string Describe(PlanWindow w, WindowState s)
        {
            int planks = Planks(s);
            string what = planks > 0 ? $"boarded up with {planks} plank{(planks == 1 ? "" : "s")}" : "";
            void Add(string more) => what += (what.Length > 0 ? ", " : "") + more;
            if (Broken(s)) Add(s.Cleared ? "no glass left" : "broken");
            else if (Open(s)) Add("open");
            if (Drawn(w, s)) Add(w.Dress == WindowDress.Curtains ? "curtains drawn" : "blind down");
            return what;
        }
    }
}
