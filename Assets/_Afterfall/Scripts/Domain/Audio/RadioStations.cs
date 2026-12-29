using System;
using Afterfall.Core;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Weather;

namespace Afterfall.Domain.Audio
{
    /// <summary>What a station is sending at a moment.</summary>
    public enum RadioContent
    {
        /// <summary>Nobody sends: the hiss between the stations.</summary>
        Static,

        /// <summary>The station is there, and nothing is said for a moment.</summary>
        Pause,
        Attention,
        Speech,
        Song
    }

    /// <summary>One piece of a programme: what is heard, since when, and what the caption says.</summary>
    public struct RadioItem
    {
        public RadioContent Content;

        /// <summary>The clip of the catalogue ("" = nothing but the hiss).</summary>
        public string Clip;

        /// <summary>Seconds it has been playing, and how long it is.</summary>
        public float Into, Length;

        /// <summary>The words that are said, and who says them; for a song its title and who plays it.</summary>
        public string Text, Who;
    }

    /// <summary>A frequency on the dial.</summary>
    public sealed class RadioStation
    {
        internal RadioStation(string id, string name, string frequency, string transmitter)
        {
            Id = id;
            Name = name;
            Frequency = frequency;
            Transmitter = transmitter;
            Dial = frequency + " " + name;
        }

        public string Id { get; }
        public string Name { get; }
        public string Frequency { get; }

        /// <summary>The district its transmitter stands in: it goes off the air when the mains fail there ("" = it has its own power).</summary>
        public string Transmitter { get; }

        public string Dial { get; }
    }

    /// <summary>What a programme depends on; everything else follows from the time.</summary>
    public struct RadioScene
    {
        public int Seed;

        /// <summary>Simulation time (s), and the hour of the day.</summary>
        public double Now;

        public float Hour;

        /// <summary>The fall of the coast; null in a game without an outbreak.</summary>
        public OutbreakTimeline Timeline;

        /// <summary>People live in the cities and nothing has happened (a coast without an outbreak).</summary>
        public bool Peace;

        /// <summary>The forecast as the station knows it (a day ahead).</summary>
        public WeatherForecast Weather;
    }

    /// <summary>
    /// The stations and what they send. A programme is a function of the time, the seed and the state of the coast: switched
    /// off and on again, or after loading, it is where it would have been. As the districts fall the stations go quiet one after
    /// the other, and later somebody begins to talk again in the evenings.
    /// </summary>
    public static class RadioStations
    {
        public const int Emergency = 0, Music = 1, Talk = 2, Free = 3;

        /// <summary>A programme is made of blocks of this length (s of simulation time).</summary>
        public const double Block = 72.0;

        /// <summary>When the free station speaks (hours of the day), and how long after the fall of the city it begins.</summary>
        public const float FreeFrom = 18f, FreeUntil = 1f;

        public const double FreeAfterHours = 30.0;

        /// <summary>The presenters leave this long before their district falls; the machine goes on playing.</summary>
        public const double DeskLeft = 2.0;

        public static readonly RadioStation[] All =
        {
            new RadioStation("emergency", "County Emergency", "87.9", ""),
            new RadioStation("kesselfm", "Kessel FM", "94.2", "crownhill"),
            new RadioStation("harbour", "Harbor Talk", "101.5", "kesselmouth"),
            new RadioStation("free", "The Quiet Hour", "106.8", "")
        };

        private static readonly (string Title, string By)[] Titles =
        {
            ("Long Way from Harrowgate", "The Gravel Sisters"), ("Two Dogs and a Truck", "Hollis Dell"), ("Empty Porch", "June Marlow"), ("Breaker Nine", "The Loading Dock"), ("Night Shift", "Static Saints"),
            ("Cut the Lights", "Vera and the Volts"), ("Harbor Lights", "Neon Ferry"), ("Cassette Summer", "Model 84"), ("Blue Room", "Ana Kessler"), ("Last Tram Home", "The Pell Street Quartet"),
            ("Rain on Crown Hill", "The Otis Lane Trio"), ("Slow Tide", "Mara Winn")
        };

        public static int Songs => Titles.Length;

        public static string SongClip(int song) => SoundCatalogue.SongClip((MusicStyle)(song / SoundCatalogue.SongsPerStyle), song % SoundCatalogue.SongsPerStyle);

        /// <summary>The index of the station a radio is tuned to (they count from 1; a number past the dial is its end).</summary>
        public static int Tuned(int radioStation) => Math.Max(1, Math.Min(All.Length, radioStation)) - 1;

        // ------------------------------------------------------------------ on the air or not

        /// <summary>Whether a station sends anything, and with <paramref name="staffed"/> whether somebody sits at its desk.</summary>
        public static bool OnAir(int station, in RadioScene s, out bool staffed)
        {
            staffed = true;
            OutbreakTimeline t = s.Timeline;
            double hours = t?.Hours(s.Now) ?? 0.0;
            switch (station)
            {
                case Emergency:
                    staffed = t == null ? s.Peace : hours < FallOf(t, "northbridge");
                    return t == null || !Bulletins.OffAir(t, hours);
                case Music:
                    if (t == null)
                    {
                        // In an old world the machine at the desk is all that is left, on a panel in the sun.
                        staffed = s.Peace;
                        return true;
                    }
                    staffed = hours < FallOf(t, All[Music].Transmitter) - DeskLeft;
                    return Powered(t, All[Music].Transmitter, s.Now);
                case Talk:
                    if (t == null) return s.Peace;
                    return hours < FallOf(t, All[Talk].Transmitter) && Powered(t, All[Talk].Transmitter, s.Now);
                case Free:
                    bool evening = s.Hour >= FreeFrom || s.Hour < FreeUntil;
                    return evening && !s.Peace && (t == null || hours > FallOf(t, "northbridge") + FreeAfterHours);
                default: return false;
            }
        }

        private static double FallOf(OutbreakTimeline t, string id) => t.Find(id)?.FallsAt ?? 24.0;

        private static bool Powered(OutbreakTimeline t, string id, double now)
        {
            OutbreakTimeline.Place p = t.Find(id);
            return p == null || t.MainsAt(p, now) > 0.5f;
        }

        // ------------------------------------------------------------------ the programme

        /// <summary>What a station sends now.</summary>
        public static RadioItem Playing(int station, in RadioScene s)
        {
            if (station < 0 || station >= All.Length || !OnAir(station, s, out bool staffed)) return Hiss();
            long block = (long)Math.Floor(s.Now / Block);
            float at = (float)(s.Now - block * Block);
            switch (station)
            {
                case Emergency: return Announce(s, block, at);
                case Music: return Play(s, block, at, staffed);
                case Talk: return Script(s, "harbour", block, at, TalkPool(s), "Harbor Talk");
                default:
                    // Words and music in turn.
                    return block % 2 == 0 ? Script(s, "free", block, at, FreeScripts, "The Quiet Hour") : Song(s, "free", block, at, 1f, true);
            }
        }

        private static RadioItem Hiss() => new RadioItem { Content = RadioContent.Static, Clip = "", Text = "", Who = "" };

        private static readonly RadioItem Pause = new RadioItem { Content = RadioContent.Pause, Clip = "", Text = "", Who = "" };

        private static RadioItem Say(string text, int speaker, string who, float into)
        {
            float length = Speech.Seconds(text);
            if (into < 0f || into >= length) return Pause;
            return new RadioItem { Content = RadioContent.Speech, Clip = SoundCatalogue.SpeechClip(text, speaker), Into = into, Length = length, Text = text, Who = who };
        }

        private static readonly string[] Instructions =
        {
            "If you are in a safe place, stay there. Do not open the door to noise.",
            "Keep one bag packed. Water first, then medicine, then warm clothes.",
            "Boil water before you drink it. Do not eat from open cans.",
            "They come to sound and to light. Cover your windows after dark.",
            "Wash and bind every wound. A bite is not a wound you can wait with."
        };

        /// <summary>Two tones, the last bulletin, the weather, a piece of advice, and again.</summary>
        private static RadioItem Announce(in RadioScene s, long block, float at)
        {
            const string who = "County Emergency";
            if (at < 3f) return new RadioItem { Content = RadioContent.Attention, Clip = "radio_attention", Into = at, Length = 3f, Text = "", Who = who };
            string first = "This is the county emergency service. Listen carefully.";
            if (s.Timeline != null)
            {
                // The bulletin that was the latest when the block began: it must not change in the middle of a sentence.
                long slot = Bulletins.Latest(s.Timeline, block * Block, false);
                if (slot >= 0) first = Bulletins.Read(s.Timeline, s.Seed, slot, false).Text;
            }
            if (at < 28f) return Say(first, 0, who, at - 4f);
            if (at < 50f) return Say(WeatherLine(s.Weather), 0, who, at - 28f);
            return Say(Instructions[(int)((block * 3 + s.Seed) % Instructions.Length + Instructions.Length) % Instructions.Length], 0, who, at - 50f);
        }

        /// <summary>The forecast in the words of the announcer.</summary>
        public static string WeatherLine(WeatherForecast f)
        {
            string text = "The weather. " + (f.Now == WeatherKind.Clear ? "Clear" : f.Now == WeatherKind.Overcast ? "Overcast" : f.Now == WeatherKind.Rain ? "Rain" : "Storm") + " over the county now.";
            if (f.NextInHours >= 0 && f.NextKind != f.Now)
                text += (f.NextKind == WeatherKind.Clear ? " Clearing " : f.NextKind == WeatherKind.Overcast ? " Clouds " : f.NextKind == WeatherKind.Rain ? " Rain " : " A storm ") + InHours(f.NextInHours) + ".";
            else text += " No change within a day.";
            if (f.ColdSnapActive) text += " The cold holds. Stay by a fire.";
            else if (f.ColdSnapInHours >= 0) text += " Hard frost " + InHours(f.ColdSnapInHours) + ".";
            return text;
        }

        private static string InHours(double hours) => hours < 1.0 ? "within the hour" : hours < 1.5 ? "in one hour" : $"in {WeatherForecast.WholeHours(hours)} hours";

        // ------------------------------------------------------------------ music

        private const float SongAt = 11.5f;

        private static readonly string[] Links =
        {
            "That was {last}. You are listening to Kessel FM. Here is {next}, by {by}.",
            "Kessel FM, ninety four point two. Coming up, {by}, with {next}.",
            "Still here, still playing. This one is called {next}.",
            "For everyone on the night shift. {by}. {next}."
        };

        private static readonly string[] WorriedLinks =
        {
            "Kessel FM. If you are at home, stay at home. Here is {by}.",
            "They tell me to keep the music going, so I will. {next}, by {by}.",
            "The phones here have not stopped. I am sorry I cannot answer. {next}."
        };

        private static RadioItem Play(in RadioScene s, long block, float at, bool staffed)
        {
            if (!staffed || at >= SongAt) return Song(s, "kesselfm", block, at, staffed ? SongAt : 2f, false);
            int song = SongOf(s.Seed, "kesselfm", block, false);
            bool worried = s.Timeline != null && s.Timeline.Hours(s.Now) > FallOf(s.Timeline, "stanne");
            string[] pool = worried ? WorriedLinks : Links;
            string text = pool[(int)(((block % pool.Length) + pool.Length) % pool.Length)].Replace("{next}", Titles[song].Title).Replace("{by}", Titles[song].By)
                .Replace("{last}", Titles[SongOf(s.Seed, "kesselfm", block - 1, false)].Title);
            return Say(text, 3, "Kessel FM", at - 0.5f);
        }

        /// <summary>The songs come round in an order of the seed's own: none comes again before all have been played.</summary>
        private static int SongOf(int seed, string station, long block, bool quiet)
        {
            var rng = DeterministicRandom.Derive(seed, "radio:" + station);
            int count = quiet ? SoundCatalogue.SongsPerStyle * 2 : Titles.Length, start = rng.Range(0, count), step = count == 12 ? new[] { 5, 7, 11 }[rng.Range(0, 3)] : 5;
            int k = (int)((((start + block * step) % count) + count) % count);
            // The quiet station has only the slow records: country and jazz.
            return quiet ? (k < SoundCatalogue.SongsPerStyle ? k : 3 * SoundCatalogue.SongsPerStyle + k - SoundCatalogue.SongsPerStyle) : k;
        }

        private static RadioItem Song(in RadioScene s, string station, long block, float at, float from, bool quiet)
        {
            int song = SongOf(s.Seed, station, block, quiet);
            float length = Musician.SecondsOf((MusicStyle)(song / SoundCatalogue.SongsPerStyle), song % SoundCatalogue.SongsPerStyle), into = at - from;
            if (into < 0f || into >= length) return Pause;
            return new RadioItem { Content = RadioContent.Song, Clip = SongClip(song), Into = into, Length = length, Text = Titles[song].Title, Who = Titles[song].By };
        }

        // ------------------------------------------------------------------ talk

        /// <summary>Lines are said one after another at fixed times; a script has at most <see cref="LinesPerBlock"/>.</summary>
        public const float LineEvery = 14f;

        public const int LinesPerBlock = 5;

        // Each line: who (the number of the voice), then the words. The first voice of a script is the host.
        private static readonly string[][] CalmScripts =
        {
            new[] { "1Harbor Talk, good to have you with us. Line one, you are on.", "4Yes, hello. The gulls have been at the trash cans on Pell Street again.", "1Have you tried a lid?", "4It had a lid.", "1We will take that to the council. Next caller." },
            new[] { "1You are on Harbor Talk. What is on your mind?", "4My brother works at the hospital in St. Anne. He has not been home for two days.", "1They are busy up there. It is the fever.", "4He said they do not let the visitors in anymore.", "1I am sure he will call you. Hold the line for me." },
            new[] { "1Fishing report. Mackerel off the breakwater, and the wind from the west.", "2Nobody at the fish market this morning but me.", "1Say that again? Nobody?", "2Half the stalls stayed shut. Sick, they say.", "1Get well soon, everybody. More after this." }
        };

        private static readonly string[][] RisingScripts =
        {
            new[] { "1Harbor Talk. Keep it short, please, there are many waiting.", "4There is a man standing in the road. He has been there since last night.", "1Do not go out to him. Did you call the police?", "4Nobody answers.", "1Lock your door. Stay on the line." },
            new[] { "1We have been asked to read this. Stay off the road out of the city.", "2I am on that road. Nothing moves. People are leaving their cars.", "1Which way are they walking?", "2Down to the water. They keep looking behind them.", "1Then keep quiet, and keep walking." },
            new[] { "1You are on the air.", "4It bit him. My husband. It is only small, it hardly bleeds.", "1Is he in the room with you?", "4He is asleep. He is so warm.", "1Listen to me. Go into another room, and close the door." }
        };

        private static readonly string[][] FreeScripts =
        {
            new[] { "2This is the quiet hour. If you can hear me, turn it down a little. They hear it too.", "2We have forty people here, and a wall, and a well that has not run dry.", "2I will read the names of those who are looking for somebody. It takes a while." },
            new[] { "2Good evening, whoever is left. It is one more day.", "2Someone asked me what the fires mean on the hill. They mean we are eating.", "2If you walk, walk by day. If you drive, turn off the engine before the last corner." },
            new[] { "2The quiet hour. No news tonight, and that is good news.", "2I found a box of records in the school. I will play you one after this.", "2Keep your hands clean and your doors shut. I will be here tomorrow." },
            new[] { "2To the one with the lamp on the water tower. We saw you. Put it out, please.", "2A dog walked in through the gate this morning, fat and happy. So somebody out there is kind.", "2Good night. Mind the stairs." }
        };

        private static string[][] TalkPool(in RadioScene s)
        {
            if (s.Timeline == null) return CalmScripts;
            double hours = s.Timeline.Hours(s.Now);
            return hours > FallOf(s.Timeline, "stanne") ? RisingScripts : CalmScripts;
        }

        /// <summary>Every line that can be said, for the check that all of them fit.</summary>
        public static System.Collections.Generic.IEnumerable<string> EveryLine()
        {
            foreach (string[][] pool in new[] { CalmScripts, RisingScripts, FreeScripts })
                foreach (string[] script in pool)
                    foreach (string line in script) yield return line.Substring(1);
        }

        private static RadioItem Script(in RadioScene s, string station, long block, float at, string[][] pool, string who)
        {
            var rng = DeterministicRandom.Derive(s.Seed, "radio:" + station);
            long k = station == "free" ? block / 2 : block;
            string[] script = pool[(int)((((k + rng.Range(0, pool.Length)) % pool.Length) + pool.Length) % pool.Length)];
            int line = (int)(at / LineEvery);
            if (line >= script.Length) return Pause;
            string text = script[line];
            int speaker = text[0] - '0';
            string name = station == "free" ? who : speaker == 1 ? who : "Caller";
            return Say(text.Substring(1), speaker, name, at - line * LineEvery - 0.4f);
        }
    }
}
