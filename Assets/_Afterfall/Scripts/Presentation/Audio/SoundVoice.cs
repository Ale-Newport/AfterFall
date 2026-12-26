using Afterfall.Domain.Audio;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// One sounding thing: a one-shot out of the pool or a loop somebody holds. The director sets what is heard of it every
    /// frame from its own volume, its bus, the distance, the walls in between and the air.
    /// </summary>
    public sealed class SoundVoice
    {
        internal readonly AudioSource Source;
        internal readonly AudioLowPassFilter Filter;
        internal readonly Transform Body;
        internal VoiceState State;

        internal enum VoiceState
        {
            /// <summary>A one-shot: free again when it has ended.</summary>
            Shot,

            /// <summary>A loop that belongs to somebody.</summary>
            Held,

            /// <summary>A loop nobody holds any more, fading out.</summary>
            Leaving,

            Spare
        }

        internal SoundVoice(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Body = go.transform;
            Source = go.AddComponent<AudioSource>();
            Source.playOnAwake = false;
            Source.dopplerLevel = 0f;
            // The distance is worked out by the director, so what it knows of a voice is what is heard.
            Source.rolloffMode = AudioRolloffMode.Custom;
            Source.maxDistance = 2000f;
            Source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Constant(0f, 1f, 1f));
            Filter = go.AddComponent<AudioLowPassFilter>();
            Filter.enabled = false;
            State = VoiceState.Spare;
        }

        public SoundRecipe Recipe { get; internal set; }

        /// <summary>The clip that plays, with the number of its version.</summary>
        public string Clip { get; internal set; } = "";

        public SoundBus Bus { get; internal set; }

        /// <summary>What the caller asked for (0..1.5); a held loop moves there by <see cref="Fade"/> a second.</summary>
        public float Volume { get; internal set; }

        public float Wanted { get; set; }
        public float Fade { get; set; } = 4f;
        public float Pitch { get; set; } = 1f;

        /// <summary>The highest frequency that gets through what the sound is inside of (a closed car); 22 000 = everything.</summary>
        public float Muffle { get; set; } = Occlusion.OpenHz;

        /// <summary>How strongly its movement bends the pitch (0..1).</summary>
        public float Doppler { get; set; }

        /// <summary>In the ears and not in the world: no distance, no walls, no room.</summary>
        public bool Flat { get; internal set; }

        /// <summary>What a loop hangs on, and where on it.</summary>
        public Transform Follows { get; set; }

        public Vector3 Offset { get; set; }

        /// <summary>Metres within which it is heard.</summary>
        public float Reach { get; internal set; }

        /// <summary>How strongly walls hold it back now, and what was last measured (0 = open, 1 = behind a wall).</summary>
        public float Blocked { get; internal set; }

        internal float BlockedNow;

        /// <summary>When a one-shot has ended for certain, in the director's own seconds.</summary>
        internal float Ends;

        /// <summary>What is heard of it at the ear, 0..1.</summary>
        public float Audible { get; internal set; }

        /// <summary>How much of it the distance leaves.</summary>
        public float Near { get; internal set; }

        public float Since { get; internal set; }

        public Vector3 Position => Body.position;
        public bool Playing => Source != null && Source.isPlaying;

        /// <summary>Whether this is a loop in somebody's hands.</summary>
        public bool Held => State == VoiceState.Held;
    }
}
