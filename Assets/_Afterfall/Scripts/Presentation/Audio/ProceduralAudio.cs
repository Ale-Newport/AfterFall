using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The game's sounds by name (docs/AUDIO.md lists them). They are computed (<see cref="Afterfall.Domain.Audio.SoundCatalogue"/>),
    /// on a worker and never on the main thread: <see cref="Get"/> hands out the clip at once and its samples follow.
    /// </summary>
    public static class ProceduralAudio
    {
        /// <summary>The clip of a name; an unknown name is said in the log once and gives a moment of silence.</summary>
        public static AudioClip Get(string name) => SoundBank.Get(name);
    }
}
