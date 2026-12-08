using System;
using System.Collections.Generic;
using Afterfall.Domain.Items;

namespace Afterfall.Domain.Colony
{
    /// <summary>Something that happened to a colonist and colours their mood for a while (saved).</summary>
    public sealed class MoraleMemory
    {
        public string Reason { get; set; } = "";

        /// <summary>Points added to the mood the colonist's circumstances point to (negative for bad things).</summary>
        public float Amount { get; set; }

        /// <summary>Simulation time (seconds) when it is forgotten.</summary>
        public double Until { get; set; }
    }

    /// <summary>What a colonist's life is like at the settlement, gathered by the colony system for the mood rules.</summary>
    public struct MoraleCircumstances
    {
        public bool HasBed;

        /// <summary>Their bed is under a roof.</summary>
        public bool BedSheltered;

        /// <summary>Extra morale from what their bed is (a warm sleeping bag, a dry tent; <c>CampRules.BedComfort</c>), and why.</summary>
        public float BedComfort;
        public string BedComfortReason;

        /// <summary>Finished walls (painted, papered, plastered) around their bed (<c>WallFinishRules.FinishedWallsNear</c>).</summary>
        public int FinishedWalls;

        /// <summary>Other living colonists in the settlement.</summary>
        public int Companions;

        /// <summary>Food items in the settlement's storage.</summary>
        public int StoredFood;

        /// <summary>Comfort kinds (<see cref="ComfortStats"/>) in the settlement's storage; each adds its points once.</summary>
        public ICollection<string> Comforts;

        /// <summary>The settlement has power (a fuelled generator or charged batteries): screens and players work.</summary>
        public bool Powered;
    }

    /// <summary>
    /// Colonist morale (0–100). Needs, comforts, company and things that happened set the mood it is
    /// heading for; it moves there a few points per game hour. High morale makes work go faster, low
    /// morale slower, and a colonist below <see cref="StrikeBelow"/> stops working (eating, sleeping and
    /// warming up still) until it is back above <see cref="StrikeEndsAbove"/>. One who stays on strike
    /// for <see cref="LeaveAfterHours"/> game hours leaves the settlement (with a warning halfway).
    /// </summary>
    public static class MoraleRules
    {
        public const float Neutral = 50f;
        public const float StrikeBelow = 15f;
        public const float StrikeEndsAbove = 30f;

        /// <summary>Points per game hour that morale moves toward its target.</summary>
        public const float PointsPerHour = 6f;

        public const int MaxMemories = 8;

        /// <summary>Game hours on strike in a row before a colonist says they will leave, and before they do.</summary>
        public const float LeaveWarnHours = 12f, LeaveAfterHours = 24f;

        /// <summary>Work speed: 0.7 at no morale, 1 at 50, 1.15 at 100.</summary>
        public static float WorkFactor(float morale)
        {
            morale = Math.Max(0f, Math.Min(100f, morale));
            return morale < Neutral ? 0.7f + 0.3f * morale / Neutral : 1f + 0.15f * (morale - Neutral) / Neutral;
        }

        public static string Describe(float morale) =>
            morale >= 80f ? "cheerful" : morale >= 60f ? "content" : morale >= 40f ? "getting by" : morale >= StrikeBelow ? "unhappy" : "miserable";

        /// <summary>
        /// The mood a colonist's situation points to, and why (each reason with its points, largest first).
        /// </summary>
        public static float Target(ColonistState c, MoraleCircumstances at, double now, List<(string Reason, float Points)> reasons)
        {
            reasons?.Clear();
            float target = Neutral;
            void Add(string why, float points)
            {
                if (points == 0f) return;
                target += points;
                reasons?.Add((why, points));
            }
            Survival.SurvivalState v = c.Vitals;
            if (v.Hunger >= 60f) Add("well fed", 6f);
            else if (v.Hunger < 25f) Add("hungry", -15f);
            if (v.Thirst < 25f) Add("thirsty", -15f);
            if (v.Warmth >= 60f) Add("warm", 4f);
            else if (v.Warmth < 30f) Add("cold", -12f);
            if (v.Health < v.MaxHealth * 0.5f) Add("hurt", -10f);
            if (!at.HasBed) Add("no bed of their own", -10f);
            else Add(at.BedSheltered ? "a bed under a roof" : "a bed in the open", at.BedSheltered ? 8f : 2f);
            if (at.HasBed && at.BedComfort > 0f && !string.IsNullOrEmpty(at.BedComfortReason)) Add(at.BedComfortReason, at.BedComfort);
            if (at.HasBed && at.FinishedWalls >= WallFinishRules.HomeWalls) Add(WallFinishRules.HomeReason, WallFinishRules.HomeMorale);
            if (at.Companions > 0) Add("company", Math.Min(6f, 3f * at.Companions));
            else Add("alone", -4f);
            if (at.StoredFood >= 10) Add("food in store", 5f);
            else if (at.StoredFood == 0) Add("nothing to eat in store", -8f);
            if (at.Comforts != null)
                foreach (ComfortKind k in ComfortStats.Kinds)
                    if (k.Counts(at.Comforts, at.Powered)) Add(k.Reason, k.Points);
            foreach (MoraleMemory m in c.MoraleMemories)
                if (m.Until > now) Add(m.Reason, m.Amount);
            reasons?.Sort((a, b) => Math.Abs(b.Points).CompareTo(Math.Abs(a.Points)));
            return Math.Max(0f, Math.Min(100f, target));
        }

        /// <summary>Remembers something for <paramref name="hours"/> game hours (the same reason again refreshes it).</summary>
        public static void Remember(ColonistState c, string reason, float amount, double now, double secondsPerGameHour, float hours)
        {
            c.MoraleMemories.RemoveAll(m => m.Until <= now || m.Reason == reason);
            c.MoraleMemories.Add(new MoraleMemory { Reason = reason, Amount = amount, Until = now + hours * secondsPerGameHour });
            while (c.MoraleMemories.Count > MaxMemories)
            {
                // Forget the faintest.
                int faint = 0;
                for (int i = 1; i < c.MoraleMemories.Count; i++)
                    if (Math.Abs(c.MoraleMemories[i].Amount) < Math.Abs(c.MoraleMemories[faint].Amount)) faint = i;
                c.MoraleMemories.RemoveAt(faint);
            }
        }

        /// <summary>Moves morale toward its target over <paramref name="dt"/> seconds, starts or ends a strike; returns the target.</summary>
        public static float Step(ColonistState c, MoraleCircumstances at, double now, double dt, double secondsPerGameHour, List<(string Reason, float Points)> reasons)
        {
            float target = Target(c, at, now, reasons);
            float step = (float)(PointsPerHour * dt / Math.Max(1.0, secondsPerGameHour));
            c.Morale = c.Morale < target ? Math.Min(target, c.Morale + step) : Math.Max(target, c.Morale - step);
            if (!c.Striking && c.Morale < StrikeBelow) c.Striking = true;
            else if (c.Striking && c.Morale > StrikeEndsAbove) c.Striking = false;
            c.MoraleMemories.RemoveAll(m => m.Until <= now);
            return target;
        }
    }
}
