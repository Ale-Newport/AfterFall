using Afterfall.Domain.Survival;
using UnityEngine;

namespace Afterfall.Presentation
{
    public sealed partial class PlayerCharacter
    {
        private float _conditionIn;

        private void ReadCondition(float dt)
        {
            _conditionIn -= dt;
            if (_conditionIn > 0f) return;
            _conditionIn = .2f;
            var session = _gc.Session;
            var person = session.Player;
            var v = person.Vitals;
            float fatigue = Mathf.Max((person.Condition?.Fatigue ?? 0f) * .01f, 1f - v.Stamina / Mathf.Max(1f, v.MaxStamina));
            float hurt = Mathf.Max(1f - v.Health / Mathf.Max(1f, v.MaxHealth), (1f - WoundRules.SpeedFactor(v)) * 1.7f);
            float load = Mathf.InverseLerp(.36f, 1.38f, session.CarriedWeight / Mathf.Max(1f, session.CarryComfort));
            Rig.Exertion(fatigue, hurt, load);
        }

        // Shorten the normal jump only over a narrow, low obstacle with a clear landing.
        // The player can still steer, collide, or turn back during the step.
        private float LowBarrier(Vector3 velocity)
        {
            float speed = velocity.magnitude;
            if (speed < 1.8f) return 0f;
            Vector3 along = velocity / speed, from = transform.position;
            const QueryTriggerInteraction ignore = QueryTriggerInteraction.Ignore;
            int mask = Layers.SolidMask;
            if (!Physics.Raycast(from + Vector3.up * .24f, along, out RaycastHit lip, 1.18f, mask, ignore) ||
                Vector3.Dot(lip.normal, along) > -.68f) return 0f;
            Vector3 top = from + along * (lip.distance + .08f) + Vector3.up;
            if (!Physics.Raycast(top, Vector3.down, out RaycastHit crown, .77f, mask, ignore) ||
                crown.collider != lip.collider || crown.normal.y < .86f) return 0f;
            float height = crown.point.y - from.y;
            float rise = height + .22f;
            if (height > .76f || (lip.distance + .62f) / speed > 2f * Mathf.Sqrt(2f * rise / -Gravity) - .08f) return 0f;
            Vector3 beyond = from + along * (lip.distance + .72f);
            if (!Physics.Raycast(beyond + Vector3.up * .7f, Vector3.down, out RaycastHit floor, .94f, mask, ignore) ||
                floor.normal.y < .76f || floor.point.y - from.y > .18f ||
                Physics.CheckCapsule(floor.point + Vector3.up * (BodyRadius + .05f), floor.point + Vector3.up * (StandHeight - BodyRadius),
                    BodyRadius, mask, ignore) || Physics.CheckCapsule(crown.point + Vector3.up * (BodyRadius + .06f),
                    crown.point + Vector3.up * (StandHeight + .22f - BodyRadius), BodyRadius, mask, ignore)) return 0f;
            return height;
        }
    }
}
