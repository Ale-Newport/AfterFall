using Afterfall.Domain.Outbreak;
using UnityEngine;

namespace Afterfall.Presentation
{
    // What is heard of the events in the city: strokes and shots from their direction, and three sounds that go on.
    public sealed partial class AudioDirector
    {
        /// <summary>The pooled sources fade out at 40 m: farther sounds are played from here, in their direction and quieter.</summary>
        private const float Held = 20f;

        private AudioSource _rotorLoop, _sirenLoop, _blazeLoop;

        /// <summary>One stroke, burst or bang of an event at <paramref name="at"/>, heard up to <paramref name="reach"/> metres off.</summary>
        internal void CityEventAt(CityEventKind kind, Vector3 at)
        {
            Vector3 me = _gc.Player.transform.position;
            float d = Vector3.Distance(at, me);
            switch (kind)
            {
                case CityEventKind.Gunfire:
                    FromAfar(Random.value < .5f ? "far_shots0" : "far_shots1", at, me, d, 520f, .85f);
                    SetCaption(d > 120f ? $"[Shots in the distance, {Direction(at)}]" : $"[Shots {Direction(at)}]");
                    break;
                case CityEventKind.Bell:
                    FromAfar("church_bell", at + Vector3.up * 8f, me, d, 480f, .9f);
                    SetCaption($"[A church bell {Direction(at)}]");
                    break;
                case CityEventKind.Transformer:
                    FromAfar("transformer", at + Vector3.up * 6f, me, d, 320f, 1f);
                    SetCaption($"[A transformer blows up {Direction(at)}]");
                    break;
                case CityEventKind.Scream:
                    FromAfar("scream", at + Vector3.up * 1.6f, me, d, 170f, .9f);
                    SetCaption($"[Someone screams {Direction(at)}]");
                    break;
                case CityEventKind.Fire:
                    FromAfar("far_boom", at + Vector3.up * 5f, me, d, 450f, .8f);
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

        private void FromAfar(string clip, Vector3 at, Vector3 me, float d, float reach, float volume)
        {
            if (d >= reach) return;
            if (d > Held) at = Vector3.Lerp(me, at, Held / d);
            PlayAt(clip, at, volume * Mathf.Lerp(1f, .3f, d / reach) * 1.5f, .04f);
        }

        /// <summary>Keeps the sounds that go on where they are now (Unity metres); null for the ones that are not there.</summary>
        internal void CityLoops(Vector3? helicopter, Vector3? siren, Vector3? fire)
        {
            Loop(ref _rotorLoop, "loop_rotor", helicopter, 620f, .95f);
            Loop(ref _sirenLoop, "loop_siren", siren, 420f, .62f);
            Loop(ref _blazeLoop, "loop_blaze", fire, 75f, .8f);
        }

        private void Loop(ref AudioSource s, string clip, Vector3? where, float reach, float volume)
        {
            Vector3 me = _gc.CameraRig.ViewTransform.position;
            float d = where == null ? reach : Vector3.Distance(where.Value, me);
            float near = 1f - Mathf.Clamp01(d / reach), loud = volume * near * near;
            if (s == null)
            {
                if (loud <= 0f) return;
                var go = new GameObject(clip);
                go.transform.SetParent(transform, false);
                s = go.AddComponent<AudioSource>();
                Configure3D(s, 60f);
                s.clip = ProceduralAudio.Get(clip);
                s.loop = true;
                s.volume = 0f;
            }
            if (where != null) s.transform.position = d > Held ? Vector3.Lerp(me, where.Value, Held / d) : where.Value;
            // The source itself takes a third off at that distance.
            s.volume = Mathf.MoveTowards(s.volume, Mathf.Clamp01(loud * 1.5f), Time.unscaledDeltaTime * .8f);
            bool on = s.volume > .002f && Time.timeScale > 0f;
            if (on != s.isPlaying)
            {
                if (on) s.Play();
                else s.Pause();
            }
        }
    }
}
