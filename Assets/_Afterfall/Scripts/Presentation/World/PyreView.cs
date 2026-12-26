using Afterfall.Domain.Corpses;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>A body on fire: the flames over it, their sound, and the body charring under them.</summary>
    internal sealed class PyreView : MonoBehaviour
    {
        private const float DieDownSeconds = 28f;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static MaterialPropertyBlock _char;

        private GameController _gc;
        private CorpseState _corpse;
        private Renderer[] _parts;
        private FlameView _flames;
        private AudioSource _sound;
        private float _charred = -1f;

        public static PyreView Light(GameController gc, CorpseView body, CorpseState c)
        {
            var pyre = body.gameObject.AddComponent<PyreView>();
            pyre._gc = gc;
            pyre._corpse = c;
            pyre._parts = body.GetComponentsInChildren<Renderer>(true);
            pyre.Build(c.OnFace);
            return pyre;
        }

        private void Build(bool onFace)
        {
            _flames = FlameView.Create(transform, FireShape.Pyre, Vector3.zero, new Vector3(0f, 0.9f, 0.5f * CorpseRules.Length), 9f);
            if (!onFace) _flames.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            _sound = gameObject.AddComponent<AudioSource>();
            _sound.clip = ProceduralAudio.Get("loop_fire");
            _sound.loop = true;
            _sound.spatialBlend = 1f;
            _sound.rolloffMode = AudioRolloffMode.Linear;
            _sound.minDistance = 2f;
            _sound.maxDistance = 30f;
            _sound.dopplerLevel = 0f;
            _sound.volume = 0f;
            _sound.Play();
        }

        private void Update()
        {
            float age = CorpseRules.BurnSeconds - _corpse.FireLeft;
            float strength = Mathf.SmoothStep(0f, 1f, age / CorpseRules.FlareSeconds) * Mathf.SmoothStep(0f, 1f, _corpse.FireLeft / DieDownSeconds);
            _flames.Drive(strength, strength);
            _sound.volume = 0.6f * strength;
            Char(Mathf.Clamp01((age - 4f) / 30f));
        }

        /// <summary>The body turns black in steps: nobody sees them under the flames, and most frames change nothing.</summary>
        private void Char(float burnt)
        {
            if (burnt - _charred < 0.08f && burnt < 1f || burnt == _charred) return;
            _charred = burnt;
            if (_char == null) _char = new MaterialPropertyBlock();
            Color c = Color.Lerp(new Color(0.55f, 0.5f, 0.46f), new Color(0.035f, 0.032f, 0.03f), burnt);
            foreach (Renderer r in _parts)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_char);
                _char.SetColor(BaseColor, c);
                r.SetPropertyBlock(_char);
            }
        }
    }
}
