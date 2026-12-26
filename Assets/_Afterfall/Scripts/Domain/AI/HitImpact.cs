namespace Afterfall.Domain.AI
{
    /// <summary>What struck an infected. <see cref="None"/> is harm nobody feels as a blow (fire, wire).</summary>
    public enum HitKind
    {
        None,
        Fist,
        Blunt,
        Blade,
        Stab,
        Shot,
        Shove,
        Stomp,
        Blast,
        Thrown
    }

    public enum HitZone
    {
        Torso,
        Head,
        Legs
    }

    /// <summary>What a blow does besides the harm: how far it throws a body back and whether it staggers or fells it.</summary>
    public struct HitImpact
    {
        public HitKind Kind;
        public HitZone Zone;

        /// <summary>Metres the body is thrown back; against its poise this also decides whether it staggers.</summary>
        public float Force;

        /// <summary>Chance (0..1) that the body goes down.</summary>
        public float KnockdownChance;

        /// <summary>The least time a stagger from this blow lasts (seconds); 0 leaves it to the force.</summary>
        public float MinStagger;

        public bool Critical;

        /// <summary>The blow of a big or charged weapon: felt harder by whoever strikes.</summary>
        public bool Heavy;

        /// <summary>Dealt by the survivor's own hand.</summary>
        public bool ByPlayer;

        /// <summary>No one dealt it (fire, wire): it tells the infected nothing about where anybody is.</summary>
        public bool FromNobody;

        /// <summary>A vehicle went over it.</summary>
        public bool RunOver;

        /// <summary>A vest or a helmet took most of it (set where the blow lands).</summary>
        public bool Glanced;
    }
}
