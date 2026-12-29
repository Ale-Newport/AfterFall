using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>One among many: an infected that cannot get any nearer holds its arms in instead of reaching through whoever is before it.</summary>
    public sealed partial class HumanoidRig
    {
        private float _crammed;

        /// <summary>Whether others are in its way (asked for by <see cref="ZombieView"/>); the arms take a moment to follow.</summary>
        public bool Crammed { get; set; }

        private Pose Cram(Pose p, float dt)
        {
            _crammed = Mathf.MoveTowards(_crammed, Crammed ? 1f : 0f, dt * 2.2f);
            if (_crammed <= 0f) return p;
            float k = Ease(_crammed), claw = Mathf.Sin(_time * 1.7f + _variant * 2f);
            // The hands before its own chest, never quite still.
            p.ArmL = Vector3.Lerp(p.ArmL, new Vector3(-24f + claw * 5f, 14f, -4f), k);
            p.ArmR = Vector3.Lerp(p.ArmR, new Vector3(-20f - claw * 5f, -14f, 4f), k);
            p.ForeL = Mathf.Lerp(p.ForeL, -104f + claw * 8f, k);
            p.ForeR = Mathf.Lerp(p.ForeR, -96f - claw * 8f, k);
            return p;
        }
    }
}
