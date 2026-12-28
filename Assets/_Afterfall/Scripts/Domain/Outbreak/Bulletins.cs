using System;
using System.Collections.Generic;
using System.Text;
using Afterfall.Core;

namespace Afterfall.Domain.Outbreak
{
    /// <summary>Something heard on the radio about the outbreak.</summary>
    public sealed class Bulletin
    {
        public string Text { get; set; } = "";

        /// <summary>Another survivor on a ham radio, not the authorities.</summary>
        public bool Survivor { get; set; }

        /// <summary>Nothing but static.</summary>
        public bool Silence { get; set; }

        /// <summary>Places whose state it tells truthfully (ids).</summary>
        public List<string> About { get; } = new List<string>();
    }

    /// <summary>A bulletin the survivor heard, for the log on the map.</summary>
    public sealed class HeardBulletin
    {
        public double At { get; set; }
        public string Text { get; set; } = "";
    }

    /// <summary>Published when the survivor hears a bulletin.</summary>
    public sealed class BulletinHeard : IGameEvent
    {
        public BulletinHeard(Bulletin bulletin)
        {
            Bulletin = bulletin;
        }

        public Bulletin Bulletin { get; }
    }

    /// <summary>
    /// What the radio says about the fall: calm, then urgent, then a loop, then nothing. The station reads something every
    /// two hours, every hour while a district is about to go. All of it follows from the timeline and the seed. The times
    /// the authorities give are off by some hours one time in five; survivors on ham radio tell what they see.
    /// </summary>
    public static class Bulletins
    {
        /// <summary>Slots are half game hours since the outbreak began.</summary>
        public const int SlotsPerHour = 2;

        /// <summary>The station reads the news hourly when the next district has this many hours left.</summary>
        public const double CloseHours = 6;

        /// <summary>Hours (at normal pace) the recorded message runs on after the city has fallen.</summary>
        public const double LoopHours = 96;

        /// <summary>How often the authorities give a wrong time.</summary>
        public const float WrongShare = .2f;

        public const string Static = "Only static. Nobody is on the air any more.";

        private static readonly string[] CalmNews =
        {
            "County health says the fever is under control. Stay at home, wash your hands and keep calm.",
            "The hospital in St Anne asks visitors to stay away. Emergencies only.",
            "Shops and schools are open as normal. If someone with the fever is confused or violent, leave the room and lock the door.",
            "Police ask you not to spread rumors. There is no danger to the public.",
            "There are long waits at the hospital in St Anne. Please do not call for news of relatives.",
            "Phone-in. A caller from {calm}: \"My neighbor bit the ambulance driver. Is that the fever?\" The line goes dead.",
            "Phone-in. A nurse, no name: \"They get up again. We were told not to say it. They get up again.\" Music follows."
        };

        private static readonly string[] RisingNews =
        {
            "Fever cases are rising in {place}. Stay indoors after dark.",
            "If you live in {place}, pack a bag and be ready to leave.",
            "Police have closed the roads around {place} to through traffic. Officials call it a precaution.",
            "Phone-in. A caller from {place}: \"There's someone standing in my garden. He's been there since last night.\"",
            "Do not go to {fallen} to look for relatives. Nobody can answer for your safety there.",
            "Phone-in. A caller asks for news of {fallen}. The presenter has none.",
            "If you hear screaming, stay inside. Noise draws them. Keep quiet and lock the door."
        };

        private static readonly string[] LeaveNews =
        {
            "{place} is being evacuated. Leave before {time}. Take water, medicine and warm clothes.",
            "Evacuation order for {place} until {time}. If the roads are blocked, walk.",
            "The last services from {place} leave at {service}. Do not wait for relatives.",
            "Police will leave {place} at {time}. After that no one will answer your call.",
            "Phone-in. A caller from {place}: \"The road out is one long line of cars. People are getting out and walking.\"",
            "Anyone still in {place}: do not drive with someone who has been bitten. Leave by {time}."
        };

        private static readonly string[] LoopNews =
        {
            "This is a recorded message. Northbridge is lost. Keep away from crowds, lights and noise.",
            "This is a recorded message. If you have been bitten, tell the people with you.",
            "This is a recorded message. Stay quiet and stay off the roads. No help is coming to {fallen}.",
            "This is a recorded message. {place} is next. Be gone by {time}.",
            "This is a recorded message. Boil water. Bar your doors. Wait for instructions.",
            "This is a recorded message. The hospital in St Anne is closed. Do not go there."
        };

        private static readonly string[] SurvivorNews =
        {
            "A man on a weak signal: \"{holds} is still standing. We have walls and water. Come by daylight.\"",
            "A woman, very quiet: \"{fallen} is full of them. They come to noise, so don't shoot there.\"",
            "Someone reads out names of people from {fallen}. It goes on for a long time.",
            "\"{calm} is quiet tonight. We're keeping the lights off anyway.\"",
            "\"Anyone still in {place}, go before {time}. After that you won't get out.\"",
            "\"If you left your car in {fallen}, forget it. I tried. Take one of the ones by the curb, half of them have the key in.\"",
            "\"We listen every evening. If you can hear this, you're not the only one.\""
        };

        public static long SlotAt(OutbreakTimeline t, double now) => (long)Math.Floor((now - t.Began) / t.GameHour * SlotsPerHour + 1e-6);

        private static double TimeOf(OutbreakTimeline t, long slot) => t.Began + slot * t.GameHour / SlotsPerHour;

        internal static bool OffAir(OutbreakTimeline t, double hours) => hours >= (t.Find("northbridge")?.FallsAt ?? 24) + LoopHours;

        /// <summary>Whether something is read out in this half hour.</summary>
        public static bool Issued(OutbreakTimeline t, long slot, bool ham)
        {
            double at = TimeOf(t, slot);
            // Once the station is gone there is nothing new about its silence.
            if (!ham && OffAir(t, t.Hours(at))) return slot % (24 * SlotsPerHour) == 0;
            if (slot % (2 * SlotsPerHour) == 0) return true;
            OutbreakTimeline.Place next = t.NextFall(at);
            return next != null && next.FallsAt - t.Hours(at) <= CloseHours && slot % SlotsPerHour == 0;
        }

        /// <summary>The last half hour up to now in which something was read out, or -1.</summary>
        public static long Latest(OutbreakTimeline t, double now, bool ham)
        {
            long slot = SlotAt(t, now);
            for (long i = slot; i >= 0 && i > slot - 24 * SlotsPerHour; i--)
                if (Issued(t, i, ham)) return i;
            return -1;
        }

        /// <summary>What is on the air in a half hour of the outbreak; <paramref name="ham"/> also picks up other survivors.</summary>
        public static Bulletin Read(OutbreakTimeline t, int seed, long slot, bool ham)
        {
            var rng = DeterministicRandom.Derive(seed, "bulletin:" + slot);
            double at = TimeOf(t, slot), hours = t.Hours(at);
            bool silent = OffAir(t, hours);
            var b = new Bulletin { Survivor = ham && (silent || rng.Chance(.5f)) };
            if (silent && !b.Survivor)
            {
                b.Text = Static;
                b.Silence = true;
                return b;
            }
            OutbreakTimeline.Place next = t.NextFall(at);
            double left = next == null ? double.PositiveInfinity : next.FallsAt - hours;
            bool gone = false;
            foreach (OutbreakTimeline.Place p in t.Places)
                if (p.FallsAt <= hours) gone = true;
            string[] news = b.Survivor ? SurvivorNews :
                hours >= t.Find("northbridge").FallsAt ? LoopNews :
                left <= CloseHours ? LeaveNews :
                gone || left <= OutbreakTimeline.UneasyLead ? RisingNews : CalmNews;
            // Start anywhere and take the first line everything in it is true of.
            int first = rng.Range(0, news.Length);
            for (int i = 0; i < news.Length; i++)
            {
                b.About.Clear();
                string text = Fill(news[(first + i) % news.Length], t, b, at, next, left, rng);
                if (text == null) continue;
                b.Text = text;
                return b;
            }
            b.Text = Static;
            b.Silence = true;
            return b;
        }

        private static string Fill(string line, OutbreakTimeline t, Bulletin b, double at, OutbreakTimeline.Place next, double left, DeterministicRandom rng)
        {
            double hours = t.Hours(at);
            // The authorities get the hour wrong now and then, never so that it has already passed.
            double error = 0;
            if (!b.Survivor && rng.Chance(WrongShare))
            {
                error = rng.Range(2f, 6f) * (rng.Chance(.5f) ? 1 : -1);
                if (left + error < 1) error = Math.Abs(error);
            }
            var text = new StringBuilder(line);
            if (line.Contains("{place}") || line.Contains("{time}") || line.Contains("{service}"))
            {
                if (next == null || left > OutbreakTimeline.UneasyLead) return null;
                if (line.Contains("{time}") && left > CloseHours * 1.5) return null;
                if (line.Contains("{service}") && left + error < OutbreakTimeline.LineLead + .25) return null;
                text.Replace("{place}", next.Name).Replace("{time}", t.Hour(t.TimeOf(next.FallsAt + error)))
                    .Replace("{service}", t.Hour(t.TimeOf(next.FallsAt + error - OutbreakTimeline.LineLead)));
                b.About.Add(next.Id);
            }
            if (line.Contains("{fallen}") && !Put(text, "{fallen}", t, b, rng, p => p.FallsAt <= hours)) return null;
            if (line.Contains("{calm}") && !Put(text, "{calm}", t, b, rng, p => !p.HoldsOut && p.Id != "stanne" && OutbreakTimeline.StageAfter(p, hours) == DistrictStage.Calm)) return null;
            if (line.Contains("{holds}") && !Put(text, "{holds}", t, b, rng, p => p.HoldsOut && hours > OutbreakTimeline.HoldOutUneasy)) return null;
            return text.ToString();
        }

        private static bool Put(StringBuilder text, string slot, OutbreakTimeline t, Bulletin b, DeterministicRandom rng, Predicate<OutbreakTimeline.Place> fits)
        {
            int n = 0;
            OutbreakTimeline.Place chosen = null;
            foreach (OutbreakTimeline.Place p in t.Places)
                if (fits(p) && rng.Range(0, ++n) == 0) chosen = p;
            if (chosen == null) return false;
            text.Replace(slot, chosen.Name);
            b.About.Add(chosen.Id);
            return true;
        }
    }

    public sealed partial class OutbreakState
    {
        /// <summary>The bulletins kept in the log on the map.</summary>
        public const int LogSize = 10;

        /// <summary>The half hour of the last bulletin heard, so none is heard twice.</summary>
        public long LastBulletin { get; set; } = -1;

        /// <summary>The last bulletins heard, oldest first.</summary>
        public List<HeardBulletin> Radio { get; } = new List<HeardBulletin>();
    }
}
