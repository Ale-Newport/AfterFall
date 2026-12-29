using System;

namespace Afterfall.Domain.Outbreak
{
    /// <summary>
    /// The course of the last picture of a run that ended well: the screen dips to black, everybody gets on, the bus is seen to pull
    /// out and drive off, and it fades to black again. It says how black the screen is, how loud the world, and how far the bus has
    /// come. The bus never drives further than its way is long, nor up to anything that moves before it; with no way at all the
    /// screen stays black and only the sound of it leaving is there.
    /// </summary>
    public sealed class DepartureRun
    {
        public enum Part
        {
            /// <summary>The screen darkens over the table.</summary>
            Dip,

            /// <summary>Black: they get on, the door shuts.</summary>
            Aboard,

            /// <summary>The bus is seen.</summary>
            Street,

            /// <summary>Black for good: the page of the run follows.</summary>
            Over
        }

        /// <summary>Seconds: down to black, black, up again, the bus at the kerb, the picture until it fades, and the fade.</summary>
        public const float DipSeconds = .5f, AboardSeconds = .9f, RiseSeconds = .9f, StandSeconds = .8f, StreetSeconds = 5.6f, FadeSeconds = 1.5f;

        /// <summary>How long the bus is only heard where it cannot be seen, and how long a key takes to end it all.</summary>
        public const float HeardSeconds = 2.6f, CutSeconds = .3f;

        /// <summary>From the moment the street is looked for until the picture has faded, at the most.</summary>
        public const float LongestSeconds = AboardSeconds + StreetSeconds + FadeSeconds + 1f;

        /// <summary>For so long nothing skips it: the click that left the table is still in the finger.</summary>
        public const float SkipAfter = .4f;

        /// <summary>Longest wait in the dark for the street to be ready.</summary>
        private const float Patience = 2f;

        /// <summary>The bus: how it gathers speed (m/s²), how fast it goes down a street (m/s), how it brakes, and the room it keeps (m).</summary>
        public const float Gathers = 1.35f, Fastest = 9f, Brakes = 2.6f, KeepsOff = 2f;

        /// <summary>Held up for so long, it is left where it stands.</summary>
        private const float HeldUp = 1.4f;

        private float _time, _cut = -1f, _cutBlack, _cutSound, _fade = -1f, _held;
        private float _length = -1f;

        public Part Now { get; private set; }

        /// <summary>Seconds since it began.</summary>
        public float Elapsed { get; private set; }

        /// <summary>How black the screen is, and how loud the world, 0 to 1.</summary>
        public float Black { get; private set; }
        public float Sound { get; private set; } = 1f;

        /// <summary>Metres the bus has come, and its speed (m/s).</summary>
        public float Metres { get; private set; }
        public float Speed { get; private set; }

        /// <summary>Whether it goes faster: the engine is under load.</summary>
        public bool Pulls { get; private set; }

        /// <summary>Whether there is a street it can be seen on.</summary>
        public bool Seen => _length >= DepartureWay.Shortest;

        public bool Skipped => _cut >= 0f;

        /// <summary>The bus stands in the street and has <paramref name="length"/> metres before it.</summary>
        public void Ready(float length) => _length = Math.Max(0f, length);

        /// <summary>No street can be shown: it is only heard.</summary>
        public void Unseen() => _length = 0f;

        /// <summary>The player has seen enough. False while it is too early, or too late to matter.</summary>
        public bool Skip()
        {
            if (Now == Part.Over || _cut >= 0f || Elapsed < SkipAfter) return false;
            _cut = 0f;
            _cutBlack = Black;
            _cutSound = Sound;
            return true;
        }

        /// <param name="gap">Metres to the nearest thing that moves before the bus.</param>
        public void Step(float dt, float gap)
        {
            if (Now == Part.Over || dt <= 0f) return;
            Elapsed += dt;
            _time += dt;
            if (Now == Part.Street) Drive(dt, gap);
            if (_cut >= 0f)
            {
                _cut += dt;
                float on = Smooth(_cut / CutSeconds);
                Black = _cutBlack + (1f - _cutBlack) * on;
                Sound = _cutSound * (1f - on);
                if (_cut >= CutSeconds) End();
                return;
            }
            switch (Now)
            {
                case Part.Dip:
                    Black = Smooth(_time / DipSeconds);
                    if (_time >= DipSeconds) Turn(Part.Aboard);
                    break;
                case Part.Aboard:
                    Black = 1f;
                    if (_length < 0f && _time > Patience) Unseen();
                    if (Seen)
                    {
                        if (_time >= AboardSeconds) Turn(Part.Street);
                    }
                    else if (_length >= 0f)
                    {
                        Sound = 1f - Smooth((_time - (HeardSeconds - FadeSeconds)) / FadeSeconds);
                        if (_time >= HeardSeconds) End();
                    }
                    break;
                case Part.Street:
                    // The end of its way, or something that will not move, closes the picture earlier.
                    if (_fade < 0f && (_time >= StreetSeconds || _held > HeldUp || (Metres > 1f && _length - Metres < Speed * FadeSeconds + 1f))) _fade = 0f;
                    else if (_fade >= 0f) _fade += dt;
                    float fall = _fade < 0f ? 0f : Smooth(_fade / FadeSeconds);
                    Black = Math.Max(1f - Smooth(_time / RiseSeconds), fall);
                    Sound = 1f - fall;
                    if (_fade >= FadeSeconds) End();
                    break;
            }
        }

        private void Drive(float dt, float gap)
        {
            if (_time < StandSeconds) return;
            float room = Math.Min(gap - KeepsOff, _length - Metres), before = Speed;
            float most = room <= 0f ? 0f : Math.Min(Fastest, (float)Math.Sqrt(2f * Brakes * room));
            // The clutch takes a moment.
            float gathers = Gathers * Math.Min(1f, .35f + (_time - StandSeconds) * .9f);
            Speed = Math.Min(Speed + gathers * dt, most);
            Metres = Math.Min(_length, Metres + (before + Speed) * .5f * dt);
            Pulls = Speed > before;
            _held = Speed < .2f ? _held + dt : 0f;
        }

        private void Turn(Part to)
        {
            Now = to;
            _time = 0f;
        }

        private void End()
        {
            Now = Part.Over;
            Black = 1f;
            Sound = 0f;
        }

        private static float Smooth(float t)
        {
            t = Math.Clamp(t, 0f, 1f);
            return t * t * (3f - 2f * t);
        }
    }
}
