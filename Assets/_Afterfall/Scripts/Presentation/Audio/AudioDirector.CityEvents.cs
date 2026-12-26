using Afterfall.Domain.Outbreak;
using UnityEngine;

namespace Afterfall.Presentation
{
    // What is heard of the events in the city: strokes and shots from where they are, and three sounds that go on.
    public sealed partial class AudioDirector
    {
        private SoundVoice _rotorLoop, _sirenLoop, _blazeLoop;
        private bool _bellTold;

        /// <summary>One stroke, burst or bang of an event at <paramref name="at"/>; <paramref name="first"/>: the event begins with it.</summary>
        internal void CityEventAt(CityEventKind kind, Vector3 at, bool first)
        {
            switch (kind)
            {
                case CityEventKind.Gunfire:
                    PlayFar("far_shots", at + Vector3.up * 1.5f, 0.9f);
                    SetCaption(Vector3.Distance(at, _head) > 120f ? $"[Shots in the distance, {Direction(at)}]" : $"[Shots {Direction(at)}]");
                    break;
                case CityEventKind.Bell:
                    // One bell has one pitch.
                    PlayFar("church_bell", at + Vector3.up * 8f, 0.9f, 0f);
                    // It tolls for a minute and is told once, at the first stroke that finds room on the line.
                    if (first) _bellTold = false;
                    if (!_bellTold) _bellTold = SetCaption($"[A church bell {Direction(at)}]");
                    break;
                case CityEventKind.Transformer:
                    PlayFar("transformer", at + Vector3.up * 6f, 1f);
                    SetCaption($"[A transformer blows up {Direction(at)}]");
                    break;
                case CityEventKind.Scream:
                    PlayFar("scream", at + Vector3.up * 1.6f, 0.9f);
                    SetCaption($"[Someone screams {Direction(at)}]");
                    break;
                case CityEventKind.Fire:
                    PlayFar("explosion_far", at + Vector3.up * 5f, 0.6f);
                    SetCaption($"[Glass bursts and a fire roars {Direction(at)}]");
                    break;
                case CityEventKind.Sirens:
                    SetCaption($"[Sirens {Direction(at)}]");
                    break;
                default:
                    SetCaption("[A helicopter comes closer]");
                    break;
            }
        }

        /// <summary>Keeps the sounds that go on where they are now (Unity metres); null for the ones that are not there.</summary>
        internal void CityLoops(Vector3? helicopter, Vector3? siren, Vector3? fire)
        {
            GoOn(ref _rotorLoop, "loop_rotor", helicopter, 0f, 0.95f);
            GoOn(ref _sirenLoop, "loop_siren", siren, 420f, 0.7f);
            GoOn(ref _blazeLoop, "loop_blaze", fire, 0f, 0.9f);
        }

        /// <summary>A loop at a place that moves; <paramref name="reach"/> 0 = as far as the sound usually carries.</summary>
        private void GoOn(ref SoundVoice v, string clip, Vector3? where, float reach, float volume)
        {
            if (where == null)
            {
                Drop(ref v, 1.2f);
                return;
            }
            // The computing of a long loop is not worth it for something nobody can hear.
            float most = reach > 0f ? reach : Afterfall.Domain.Audio.SoundCatalogue.Find(clip).Reach;
            if (Metres(where.Value) > most * 1.15f)
            {
                Drop(ref v, 1.2f);
                return;
            }
            v ??= Hold(clip, null, Vector3.zero, volume, false, reach);
            if (v?.Body != null) v.Body.position = where.Value;
        }
    }
}
