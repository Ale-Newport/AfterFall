using Afterfall.Core;
using Afterfall.Domain.Audio;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The survivor's own body: every heel that comes down sounds like what it comes down on, straps and buckles tell of a full
    /// pack, a jump ends in a thump, rungs ring, and somebody out of breath is heard.
    /// </summary>
    internal sealed class FootstepAudio
    {
        private readonly AudioDirector _audio;
        private readonly GameController _gc;
        private readonly SoundPlace _place;
        private float _phase, _air, _top, _rung, _breath, _cough = 20f, _moved;
        private Vector3 _last;
        private int _take = -1;
        private bool _off = true;

        public FootstepAudio(AudioDirector audio, GameController gc, SoundPlace place)
        {
            _audio = audio;
            _gc = gc;
            _place = place;
            _last = gc.Player.transform.position;
        }

        /// <summary>Steps heard so far and the ground of the last one (overlay, scripted tour).</summary>
        public int Steps { get; private set; }

        public Ground Last { get; private set; }

        public void Update(float dt)
        {
            PlayerCharacter p = _gc.Player;
            Vector3 at = p.transform.position;
            float metres = new Vector2(at.x - _last.x, at.z - _last.z).magnitude, climbed = at.y - _last.y;
            _last = at;
            if (_gc.IsDead || p.Vehicle != null || p.Flight.Active || p.Rig == null)
            {
                _off = true;
                _air = 0f;
                return;
            }
            Breathe(dt, at);
            if (p.Climbing)
            {
                _off = true;
                _air = 0f;
                if (!p.OnRungs) return;
                _rung += Mathf.Abs(climbed);
                if (_rung < 0.31f) return;
                _rung = 0f;
                _audio.PlayAt("step_metal", at + Vector3.up * 0.3f, 0.4f, 0.05f);
                return;
            }
            // A teleport is no walk.
            if (metres > 2f) _off = true;
            if (!p.IsGrounded)
            {
                if (_air <= 0f) _top = at.y;
                _air += dt;
                _top = Mathf.Max(_top, at.y);
                return;
            }
            if (_air > 0.22f)
            {
                float fallen = Mathf.Max(0f, _top - at.y);
                Land(at, Mathf.Clamp01(0.35f + fallen * 0.22f));
            }
            _air = 0f;
            float phase = p.Rig.StepPhase;
            if (_off)
            {
                _phase = phase;
                _off = false;
                return;
            }
            float before = _phase;
            _phase = phase;
            if (p.HorizontalSpeed < 0.35f)
            {
                _moved = 0f;
                return;
            }
            _moved += metres;
            // Two heel strikes in a cycle; walking backwards runs it the other way.
            float step = Mathf.Repeat(phase - before + 0.5f, 1f) - 0.5f;
            bool left = step > 0f ? phase < before : phase > before, right = (before < 0.5f) != (phase < 0.5f) && !left;
            // Pushing against a wall moves the legs and not the body.
            if ((!left && !right) || _moved < 0.2f) return;
            _moved = 0f;
            Step(at + p.transform.right * (left ? -0.1f : 0.1f), p);
        }

        private void Step(Vector3 foot, PlayerCharacter p)
        {
            Ground g = _place.GroundOf(foot, null);
            _take = FootstepRules.NextTake(_take, Random.value);
            float load = _gc.Session.CarriedWeight / Mathf.Max(1f, _gc.Session.CarryMax);
            float volume = FootstepRules.Volume(p.IsCrouching, p.IsSprinting, p.IsWalking, load);
            _audio.PlayAt(FootstepRules.Clip(g, _take), foot, volume, 0.06f);
            if (!_place.Indoors && _place.Wet > 0.3f && FootstepRules.SplashesWhenWet(g)) _audio.PlayAt("step_wet", foot, volume * 0.6f * _place.Wet, 0.06f);
            if (!_place.Indoors && _place.GlassAt(foot.ToSim())) _audio.PlayAt("step_glass", foot, volume, 0.08f);
            if (Random.value < FootstepRules.GearChance(load)) _audio.PlayAt("gear", foot + Vector3.up, 0.5f * volume, 0.08f);
            Steps++;
            Last = g;
        }

        private void Land(Vector3 at, float strength)
        {
            Ground g = _place.GroundOf(at, null);
            _audio.PlayAt("land", at, strength, 0.06f);
            _audio.PlayAt(FootstepRules.Clip(g, Random.Range(0, FootstepRules.Takes)), at, Mathf.Clamp01(strength + 0.2f), 0.06f);
            Last = g;
        }

        // Panting below a third of the strength to run, coughing when ill.
        private void Breathe(float dt, Vector3 at)
        {
            Afterfall.Domain.Survival.SurvivalState v = _gc.Session.Player.Vitals;
            float left = v.Stamina / Mathf.Max(1f, v.MaxStamina);
            _breath -= dt;
            if (left < 0.33f && _breath <= 0f)
            {
                _breath = Mathf.Lerp(1.15f, 2.3f, left / 0.33f);
                _audio.PlayAt("breath", at + Vector3.up * 1.6f, Mathf.Lerp(0.8f, 0.35f, left / 0.33f), 0.04f);
            }
            if (v.Sickness < 25f) return;
            _cough -= dt;
            if (_cough > 0f) return;
            _cough = Random.Range(18f, 45f) * Mathf.Lerp(1.4f, 0.7f, v.Sickness / 100f);
            _audio.PlayAt("cough", at + Vector3.up * 1.6f, 0.6f, 0.05f);
        }
    }
}
