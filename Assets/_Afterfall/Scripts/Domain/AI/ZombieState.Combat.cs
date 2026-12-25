using Afterfall.Core;

namespace Afterfall.Domain.AI
{
    /// <summary>Where an infected is in a fight: raising its arms to strike, reeling from a blow, or on the ground. All of it is saved.</summary>
    public sealed partial class ZombieState
    {
        /// <summary>Seconds until the blow it has started lands (0 = none started).</summary>
        public float WindUp { get; set; }

        /// <summary>The colonist the blow is meant for; None with <see cref="WindUpPrey"/> below zero means the survivor.</summary>
        public EntityId WindUpTarget { get; set; }

        /// <summary>The street walker the blow is meant for (the key of <see cref="IPreySource"/>), or -1.</summary>
        public int WindUpPrey { get; set; } = -1;

        /// <summary>Seconds it still reels from a blow.</summary>
        public float Stagger { get; set; }

        /// <summary>Seconds until it is back on its feet; the last <see cref="ZombieSystem.GetUpSeconds"/> of them it is getting up.</summary>
        public float Down { get; set; }

        /// <summary>Metres a blow still has to throw the body. Whoever moves the body takes them (<see cref="TakePush"/>).</summary>
        public float PushX { get; set; }

        public float PushZ { get; set; }

        /// <summary>Staggers in a row; the second one steadies it for a while (<see cref="Steady"/>).</summary>
        public int Staggers { get; set; }

        /// <summary>Seconds after a stagger during which the next one counts as in a row, or, once steady, none happens.</summary>
        public float StaggerClock { get; set; }

        /// <summary>How far it has made out the survivor it sees (0..1): at 1 it hunts. One that hunts at less is after somebody else.</summary>
        public float Awareness { get; set; }

        /// <summary>Lying on the ground or getting up.</summary>
        public bool IsDown => Down > 0f && !IsDead;

        /// <summary>It has just been staggered twice running or got up: it takes the next blows standing.</summary>
        public bool Steady => Staggers >= ZombieSystem.StaggersInARow && Stagger <= 0f && StaggerClock > 0f;

        /// <summary>Takes up to <paramref name="metres"/> of what is left of the push (a sideways offset).</summary>
        public Vec3 TakePush(float metres)
        {
            var push = new Vec3(PushX, 0f, PushZ);
            float left = push.Magnitude;
            if (left <= 1e-4f || metres <= 0f) return Vec3.Zero;
            Vec3 step = left <= metres ? push : push * (metres / left);
            PushX = left <= metres ? 0f : PushX - step.X;
            PushZ = left <= metres ? 0f : PushZ - step.Z;
            return step;
        }
    }
}
