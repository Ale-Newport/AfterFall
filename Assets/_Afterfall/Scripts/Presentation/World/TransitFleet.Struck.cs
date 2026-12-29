using System.Collections.Generic;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Vehicles;
using UnityEngine;

namespace Afterfall.Presentation
{
    // Somebody of the streets whom a car has struck: the simulation has them lying where they end up, the body flies there.
    public sealed partial class TransitFleet
    {
        private struct Flight
        {
            public Vector3 From, Axis;
            public float Time, Seconds, Flat, Lift;
        }

        private static readonly Dictionary<StreetPerson, Flight> _flung = new Dictionary<StreetPerson, Flight>();

        /// <summary>Carries a struck body to where it comes to lie, turning over in the air like any other. False once it is there (and for whoever just fell over).</summary>
        private static bool Flung(Transform body, HumanoidRig rig, StreetPerson p, Vector3 to, float dt)
        {
            if (!_flung.TryGetValue(p, out Flight f))
            {
                // Struck this moment, not a body that comes into view.
                bool now = p.Mood == StreetMood.Dead ? p.Timer > CorpseRules.SettleSeconds - 0.5f : p.Hurt && p.Timer > 2f;
                Vector3 way = to - body.localPosition;
                way.y = 0f;
                if (!now || way.sqrMagnitude < 0.2f || way.sqrMagnitude > 40f * 40f) return false;
                ImpactRules.Scatter(p.Key, out _, out float lift, out float askew);
                f = new Flight
                {
                    From = body.localPosition, Seconds = Mathf.Clamp(way.magnitude / 8f, 0.45f, 1.5f), Lift = lift,
                    Flat = ImpactRules.FlatOf(way.magnitude), Axis = BodyFlight.Axis(body, way, askew)
                };
            }
            f.Time += dt;
            float t = Mathf.Clamp01(f.Time / f.Seconds);
            // Fast off the bumper, then sliding to a stop.
            float along = 1f - (1f - t) * (1f - t), air = Mathf.Clamp01(t / 0.6f);
            Vector3 at = Vector3.Lerp(f.From, to, along);
            at.y += 4f * f.Lift * Mathf.Min(1.1f, f.Seconds) * air * (1f - air);
            body.localPosition = at;
            BodyFlight.Tumble(rig.transform, f.Axis, f.Flat, air);
            rig.SetDead(true);
            rig.Animate(0f, false, true, dt);
            if (t >= 1f)
            {
                _flung.Remove(p);
                rig.LieHere();
            }
            else _flung[p] = f;
            return true;
        }
    }
}
