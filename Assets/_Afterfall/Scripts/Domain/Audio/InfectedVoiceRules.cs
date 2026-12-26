using System;
using Afterfall.Domain.AI;

namespace Afterfall.Domain.Audio
{
    /// <summary>What one of the infected is doing, as far as its voice is concerned.</summary>
    public enum InfectedMood
    {
        Silent,
        Idle,
        Searching,
        Chasing,
        Breaching
    }

    /// <summary>
    /// When the infected are heard and with what. The voices tell the truth: every call comes from where one of them stands, and
    /// what they do is heard in how they sound. It is the ear's version of what the eye would see.
    /// </summary>
    public static class InfectedVoiceRules
    {
        /// <summary>Voices considered at once: the nearest.</summary>
        public const int Nearest = 8;

        /// <summary>Within this distance single voices are heard (m).</summary>
        public const float Reach = 60f;

        /// <summary>No more than this many start calling within <see cref="Window"/> seconds.</summary>
        public const int PerWindow = 2;

        public const float Window = 0.3f;

        /// <summary>From this many within <see cref="CrowdReach"/> on, a murmur of many lies under the single voices.</summary>
        public const int Crowd = 12;

        public const float CrowdReach = 80f;

        /// <summary>What one of them is doing, for its voice.</summary>
        public static InfectedMood Mood(ZombieState z)
        {
            if (z.IsDead || z.Stagger > 0f) return InfectedMood.Silent;
            if (z.IsDown) return InfectedMood.Idle;
            if (BreaksIn(z)) return InfectedMood.Breaching;
            switch (z.Mode)
            {
                case ZombieMode.Attack:
                case ZombieMode.Chase: return InfectedMood.Chasing;
                case ZombieMode.Investigate:
                case ZombieMode.Search: return InfectedMood.Searching;
                default: return InfectedMood.Idle;
            }
        }

        /// <summary>It beats at a door, a wall or a window, or climbs in through one.</summary>
        public static bool BreaksIn(ZombieState z) => z.BreachTarget.IsValid || z.AtWindow.Length > 0;

        /// <summary>The blow it raises its arms for is meant for somebody else than the survivor.</summary>
        public static bool StrikesAnother(ZombieState z) => z.WindUpTarget.IsValid || z.WindUpPrey >= 0;

        /// <summary>How far above the ground a voice comes from (m): one that lies or crawls is heard down there.</summary>
        public static float MouthHeight(bool liesLow) => liesLow ? 0.4f : 1.6f;

        /// <summary>Whether a step is a foot dragged along: every other one, none of a runner in full chase, and all there is of one that crawls.</summary>
        public static bool Drags(bool crawls, bool left, bool sprints) => crawls || (left && !sprints);

        /// <summary>Seconds until the next call: (shortest, longest).</summary>
        public static (float Min, float Max) Pause(InfectedMood mood)
        {
            switch (mood)
            {
                case InfectedMood.Idle: return (7f, 18f);
                case InfectedMood.Searching: return (3f, 6.5f);
                case InfectedMood.Chasing: return (1.8f, 3.6f);
                case InfectedMood.Breaching: return (2.2f, 4.5f);
                default: return (4f, 8f);
            }
        }

        private static readonly string[] Groans = Take("groan", 5), Breaths = Take("infected_breath", 4), Snarls = Take("infected_snarl", 4), Growls = Take("infected_growl", 4),
            Screams = Take("infected_scream", 4);

        private static string[] Take(string name, int count)
        {
            var a = new string[count];
            for (int i = 0; i < count; i++) a[i] = name + i;
            return a;
        }

        /// <summary>The clip of a call. Each of them keeps to its own version most of the time, so it can be told from the others.</summary>
        public static string Clip(InfectedMood mood, bool runner, int own, float chance)
        {
            string[] from;
            switch (mood)
            {
                case InfectedMood.Idle: from = chance < 0.45f ? Breaths : Groans; break;
                case InfectedMood.Searching: from = chance < 0.5f ? Growls : Groans; break;
                case InfectedMood.Chasing: from = runner ? Screams : chance < 0.4f ? Snarls : Growls; break;
                case InfectedMood.Breaching: from = chance < 0.5f ? Snarls : Growls; break;
                default: return null;
            }
            int take = chance * 7f % 1f < 0.7f ? own : (int)(chance * 977f);
            return from[((take % from.Length) + from.Length) % from.Length];
        }

        /// <summary>The pitch of one body: from its own number, within a few tones.</summary>
        public static float Pitch(int own) => 0.9f + 0.045f * ((own & 0x7fffffff) * 7L % 6);

        public static float Volume(InfectedMood mood) => mood == InfectedMood.Idle ? 0.55f : mood == InfectedMood.Searching ? 0.8f : 1f;

        /// <summary>The chance that one within hearing answers a scream.</summary>
        public static float Answer(float metres) => metres > 45f ? 0f : 0.55f * (1f - metres / 45f);

        /// <summary>How loud the murmur of many is.</summary>
        public static float Murmur(int count) => count <= Crowd ? 0f : Math.Min(1f, 0.25f + (count - Crowd) / 60f);

        /// <summary>How much the caption of a call matters.</summary>
        public static CaptionRank Rank(InfectedMood mood, bool another = false) =>
            mood == InfectedMood.Idle || mood == InfectedMood.Silent ? CaptionRank.Background : mood == InfectedMood.Searching || another ? CaptionRank.News : CaptionRank.Threat;

        /// <summary>A distance in words that make no false promise of accuracy.</summary>
        public static string Distance(float metres) => metres < 6f ? "very close" : metres < 18f ? "close" : metres < 38f ? "nearby" : "far off";

        /// <summary>What the caption says of a call; <paramref name="another"/>: it is after somebody else than the survivor.</summary>
        public static string Caption(InfectedMood mood, bool runner, bool another = false)
        {
            switch (mood)
            {
                case InfectedMood.Idle: return "infected moan";
                case InfectedMood.Searching: return "infected growl, searching";
                case InfectedMood.Chasing: return (runner ? "infected scream, " : "infected snarl, ") + (another ? "it is after somebody else" : "it has seen you");
                case InfectedMood.Breaching: return "infected breaking through";
                default: return "";
            }
        }
    }
}
