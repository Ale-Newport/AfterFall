using System;

namespace Afterfall.Domain.Audio
{
    /// <summary>
    /// How loud each group of sounds is at a moment: a shot pushes the background down so it is felt as loud, a blast close by
    /// dulls everything for a while, and speech on a radio makes room for itself.
    /// </summary>
    public sealed class MixRules
    {
        public const int Buses = 7;

        /// <summary>The background gives way to a shot by this much (dB) and comes back over <see cref="ShotSeconds"/>.</summary>
        public const float ShotDucking = 6f, ShotSeconds = 0.4f;

        public const float BlastDucking = 14f, BlastSeconds = 2f;

        /// <summary>A blast within this distance leaves the ears ringing (m).</summary>
        public const float RingingReach = 12f;

        /// <summary>Music and distant life step back while somebody speaks (dB).</summary>
        public const float SpeechDucking = 5f;

        private float _shot, _blast, _speech;

        public void Shot(float strength = 1f) => _shot = Math.Max(_shot, Math.Min(1f, strength));

        /// <summary>A blast at a distance. Returns true if the ears ring from it.</summary>
        public bool Blast(float metres)
        {
            _blast = Math.Max(_blast, Math.Max(0f, Math.Min(1f, 1.15f - metres / 60f)));
            return metres <= RingingReach;
        }

        public void Tick(float dt, bool speech)
        {
            _shot = Math.Max(0f, _shot - dt / ShotSeconds);
            _blast = Math.Max(0f, _blast - dt / BlastSeconds);
            float to = speech ? 1f : 0f;
            _speech += Math.Max(-dt * 1.5f, Math.Min(dt * 4f, to - _speech));
        }

        /// <summary>The factor on a bus's volume from everything that is louder than it at the moment.</summary>
        public float Ducking(SoundBus bus)
        {
            float db;
            switch (bus)
            {
                case SoundBus.Ambience: db = ShotDucking * _shot + BlastDucking * _blast + SpeechDucking * 0.5f * _speech; break;
                case SoundBus.Music: db = ShotDucking * 0.7f * _shot + BlastDucking * _blast + SpeechDucking * _speech; break;
                case SoundBus.Radio: db = ShotDucking * 0.5f * _shot + BlastDucking * _blast; break;
                // The engine steps back a little under a voice on the car's radio.
                case SoundBus.Vehicles: db = ShotDucking * 0.5f * _shot + BlastDucking * _blast + SpeechDucking * 0.5f * _speech; break;
                case SoundBus.Voices:
                case SoundBus.Effects: db = BlastDucking * 0.6f * _blast; break;
                default: return 1f;
            }
            return db <= 0f ? 1f : Gain(-db);
        }

        public static float Gain(float decibels) => (float)Math.Pow(10.0, decibels / 20.0);

        /// <summary>
        /// How much of a sound is left at a distance: as a real source up to a few metres falls by 6 dB each time the distance
        /// doubles, and fades to nothing where its reach ends.
        /// </summary>
        public static float Distance(float metres, float near, float reach)
        {
            if (metres >= reach) return 0f;
            if (metres <= near) return 1f;
            float open = near / metres, end = Math.Max(0f, 1f - (metres - reach * 0.7f) / (reach * 0.3f));
            return open * (metres > reach * 0.7f ? end : 1f);
        }

        /// <summary>Sounds louder than life carry further before they begin to fall: metres of full volume for a reach.</summary>
        public static float Near(float reach) => Math.Max(1f, reach * 0.045f);
    }

    /// <summary>What a wall does to a sound that has to pass it.</summary>
    public static class Occlusion
    {
        /// <summary>Highs above this are gone behind one wall (Hz) and the rest is weaker by <see cref="WallDecibels"/>.</summary>
        public const float WallHz = 900f, OpenHz = 22000f, WallDecibels = 8f;

        /// <summary>Time a change takes, so stepping past a corner does not switch the sound (s).</summary>
        public const float Smoothing = 0.15f;

        /// <summary>From how much stands in the way (0 = open, 1 = one wall or more) to the filter's edge.</summary>
        public static float Cutoff(float blocked) => (float)(OpenHz * Math.Pow(WallHz / OpenHz, Clamp(blocked)));

        public static float Gain(float blocked) => MixRules.Gain(-WallDecibels * Clamp(blocked));

        /// <summary>One step of the smoothing towards what was last measured.</summary>
        public static float Follow(float now, float target, float dt) => now + (target - now) * (1f - (float)Math.Exp(-dt / Smoothing));

        /// <summary>Air takes the highs first: what is left of them at a distance (Hz).</summary>
        public static float Air(float metres) => Math.Max(1200f, 22000f / (1f + Math.Max(0f, metres - 15f) / 28f));

        private static float Clamp(float x) => x < 0f ? 0f : x > 1f ? 1f : x;
    }

    /// <summary>Picks which playing sound gives way when all voices are busy.</summary>
    public static class VoicePick
    {
        /// <summary>One voice of the pool as the choice sees it.</summary>
        public struct Voice
        {
            public bool Playing;
            public int Priority;

            /// <summary>When it was started (s).</summary>
            public float Since;

            /// <summary>What is heard of it, 0..1.</summary>
            public float Audible;
        }

        /// <summary>
        /// The voice to use for a sound of a priority: a free one, else the least important one that is not more important than
        /// the new sound (of equals the quietest, then the oldest). -1 = the new sound is not worth any of them.
        /// </summary>
        public static int Choose(Voice[] voices, int priority)
        {
            int best = -1;
            for (int i = 0; i < voices.Length; i++)
            {
                if (!voices[i].Playing) return i;
                if (voices[i].Priority > priority) continue;
                if (best < 0 || Worse(voices[i], voices[best])) best = i;
            }
            return best;
        }

        private static bool Worse(Voice a, Voice b)
        {
            if (a.Priority != b.Priority) return a.Priority < b.Priority;
            if (Math.Abs(a.Audible - b.Audible) > 0.1f) return a.Audible < b.Audible;
            return a.Since < b.Since;
        }
    }

    /// <summary>What the place around the listener does to sounds.</summary>
    public struct Acoustics
    {
        /// <summary>Seconds until a sound has faded by 60 dB.</summary>
        public float Decay;

        /// <summary>Level of the reverberation (dB against the sound itself).</summary>
        public float Level;

        /// <summary>Seconds until the first answer of a wall.</summary>
        public float First;

        /// <summary>How long the highs last against the rest, 0.1..1.</summary>
        public float Bright;

        public static Acoustics Between(Acoustics a, Acoustics b, float k) => new Acoustics
        {
            Decay = SynthVoice.Mix(a.Decay, b.Decay, k), Level = SynthVoice.Mix(a.Level, b.Level, k), First = SynthVoice.Mix(a.First, b.First, k), Bright = SynthVoice.Mix(a.Bright, b.Bright, k)
        };
    }

    /// <summary>The reverberation of rooms from their size and what they are made of (Sabine), and of places outdoors.</summary>
    public static class RoomAcoustics
    {
        /// <summary>A room with bare tiles rings; one with a carpet and furniture does not.</summary>
        public static Acoustics Room(float width, float depth, float height, string finish, bool furnished = true)
        {
            float floor = Math.Max(1f, width * depth), walls = 2f * (width + depth) * height, volume = floor * height;
            // Shares of the sound each surface swallows, at middle frequencies.
            float soft = finish == "tiles" ? 0.02f : finish == "concrete" ? 0.03f : 0.1f, wall = finish == "tiles" ? 0.045f : finish == "concrete" ? 0.04f : 0.07f;
            float swallowed = floor * soft + floor * wall + walls * wall + (furnished ? floor * 0.5f : 0f) + 0.5f;
            float decay = Math.Max(0.15f, Math.Min(4.5f, 0.161f * volume / swallowed));
            // Small rooms answer at once and strongly; in a hall the answer comes late.
            float across = (float)Math.Sqrt(floor);
            return new Acoustics
            {
                Decay = decay, Level = Math.Max(-16f, Math.Min(-4f, -13f + 6f * (float)Math.Log10(Math.Max(0.1f, decay * 25f / Math.Max(4f, across * 1.5f))) + (finish == "planks" ? -2f : 1f))),
                First = Math.Max(0.002f, Math.Min(0.05f, across / 343f)), Bright = finish == "tiles" ? 0.85f : finish == "concrete" ? 0.7f : 0.5f
            };
        }

        public static readonly Acoustics Open = new Acoustics { Decay = 0.7f, Level = -34f, First = 0.06f, Bright = 0.4f };
        public static readonly Acoustics Forest = new Acoustics { Decay = 1.2f, Level = -24f, First = 0.05f, Bright = 0.3f };
        public static readonly Acoustics Mountain = new Acoustics { Decay = 3f, Level = -26f, First = 0.2f, Bright = 0.35f };

        /// <summary>Inside a car: dry and close.</summary>
        public static readonly Acoustics Cabin = new Acoustics { Decay = 0.16f, Level = -15f, First = 0.002f, Bright = 0.4f };

        /// <summary>Between house walls: the higher and closer they are, the longer it lasts.</summary>
        public static Acoustics Street(float buildings)
        {
            float k = buildings < 0f ? 0f : buildings > 1f ? 1f : buildings;
            return new Acoustics { Decay = SynthVoice.Mix(0.8f, 2.3f, k), Level = SynthVoice.Mix(-30f, -17f, k), First = SynthVoice.Mix(0.06f, 0.04f, k), Bright = 0.55f };
        }
    }
}
