using System;
using Afterfall.Core;

namespace Afterfall.Domain.AI
{
    /// <summary>An infected at a window: beating at it, or half way through. All of it is saved.</summary>
    public sealed partial class ZombieState
    {
        /// <summary>The window it breaks down or climbs through (<see cref="World.PlanWindow.Key"/>), or "".</summary>
        public string AtWindow { get; set; } = "";

        /// <summary>Seconds until it is through (0: it is not climbing).</summary>
        public float Climb { get; set; }

        /// <summary>Where it stood when it began to climb, the middle of the sill it goes over, and where it lands.</summary>
        public Vec3 ClimbFrom { get; set; }

        public Vec3 ClimbOver { get; set; }
        public Vec3 ClimbTo { get; set; }

        public bool IsClimbing => Climb > 0f && !IsDead;

        /// <summary>It lets go of the window; half way through it drops on the nearer side.</summary>
        public void LeaveWindow()
        {
            if (Climb > 0f) Position = Climb > World.WindowRules.InfectedClimbSeconds * 0.5f ? ClimbFrom : ClimbTo;
            Climb = 0f;
            AtWindow = "";
        }

        /// <summary>
        /// A body's feet on the way over a sill: up to it, over it crouched, and down on the other side. The survivor and the
        /// infected take the same way. <paramref name="t"/> runs from 0 to 1.
        /// </summary>
        public static Vec3 ClimbPath(Vec3 from, Vec3 over, Vec3 to, float t)
        {
            float Part(float a, float b)
            {
                float x = Math.Max(0f, Math.Min(1f, (t - a) / (b - a)));
                return x * x * (3f - 2f * x);
            }
            float there = Part(0.12f, 0.52f), beyond = Part(0.48f, 0.92f), up = Part(0.05f, 0.42f), down = Part(0.55f, 0.95f);
            return new Vec3(
                from.X + (over.X - from.X) * there + (to.X - over.X) * beyond,
                from.Y + (over.Y - from.Y) * up + (to.Y - over.Y) * down,
                from.Z + (over.Z - from.Z) * there + (to.Z - over.Z) * beyond);
        }
    }
}
