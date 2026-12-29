using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Items;

namespace Afterfall.Domain.Corpses
{
    /// <summary>What brought a body down, which is how it lies.</summary>
    public enum BodyFall
    {
        /// <summary>Struck until it fell over.</summary>
        Toppled,

        /// <summary>A shot or a blow to the head: it dropped where it stood, with its legs under it.</summary>
        Dropped,

        /// <summary>Thrown by a blast, its limbs flung out.</summary>
        Thrown,

        /// <summary>Run over.</summary>
        Crushed
    }

    /// <summary>
    /// Somebody dead: an infected that was killed, or a person who never rose. It lies where it fell until it is moved, buried,
    /// burnt or, long after, gone. What it has on it is made up when it is first searched (<see cref="CorpseLoot"/>).
    /// </summary>
    public sealed class CorpseState
    {
        /// <summary>The id it had when it was alive.</summary>
        public EntityId Id { get; set; }

        /// <summary>The kind of infected it was; "" for a person who never turned.</summary>
        public string Kind { get; set; } = "";

        /// <summary>Whose clothes and face it has (<see cref="AI.ZombieState.Look"/>); "" for nobody known.</summary>
        public string Look { get; set; } = "";

        /// <summary>What they were called, if anybody knew ("").</summary>
        public string Name { get; set; } = "";

        public Vec3 Position { get; set; }
        public float Yaw { get; set; }
        public BodyFall Fall { get; set; }

        /// <summary>It lies on its face (the feet at <see cref="Position"/>, the head the way it looked), not on its back.</summary>
        public bool OnFace { get; set; }

        /// <summary>A person whom the infected killed: there is the blood of the bite on their clothes.</summary>
        public bool Bitten { get; set; }

        public double DiedAt { get; set; }

        /// <summary>What kind of place it died in (<see cref="CorpseRules.PlaceOf"/>), wherever it is carried afterwards.</summary>
        public string Place { get; set; } = "";

        public bool Searched { get; set; }

        /// <summary>What is on it; null until it has been searched.</summary>
        public Inventory Contents { get; set; }

        /// <summary>The survivor has hold of it and drags it along.</summary>
        public bool Held { get; set; }

        /// <summary>Seconds it still burns; 0 when it is not on fire.</summary>
        public float FireLeft { get; set; }

        /// <summary>It was one of the infected.</summary>
        public bool WasInfected => Kind.Length > 0;

        public bool Burning => FireLeft > 0f;
    }

    /// <summary>What is left where a body was buried or burnt.</summary>
    public enum GraveKind
    {
        Mound,

        /// <summary>A mound with a wooden cross at its head.</summary>
        Marked,
        Ashes
    }

    public sealed class GraveState
    {
        public Vec3 Position { get; set; }
        public float Yaw { get; set; }
        public GraveKind Kind { get; set; }
        public double MadeAt { get; set; }
    }
}

namespace Afterfall.Domain.AI
{
    public sealed partial class ZombieState
    {
        /// <summary>What knocked it down or killed it.</summary>
        public BodyFall Fall { get; set; }

        /// <summary>The last time it went down it fell on its face.</summary>
        public bool FellForward { get; set; } = true;
    }
}

namespace Afterfall.Domain.World
{
    public sealed partial class WorldState
    {
        /// <summary>The dead that lie about. The bodies of the last few seconds are still among <see cref="Zombies"/>.</summary>
        public Dictionary<EntityId, CorpseState> Corpses { get; } = new Dictionary<EntityId, CorpseState>();

        /// <summary>Graves and the ashes of pyres, oldest first.</summary>
        public List<GraveState> Graves { get; } = new List<GraveState>();

        /// <summary>Counts every change to the dead that can be seen. They have a count of their own: a kill rebuilds no other view.</summary>
        public int CorpseVersion { get; private set; }

        public void CorpsesChanged() => CorpseVersion++;

        public void AddCorpse(CorpseState c)
        {
            Corpses[c.Id] = c;
            Ids.EnsureAbove(c.Id);
            RegisterInventory(c.Contents, c.Id);
            CorpsesChanged();
        }

        public void RemoveCorpse(EntityId id)
        {
            if (!Corpses.TryGetValue(id, out CorpseState c)) return;
            UnregisterInventory(c.Contents);
            Corpses.Remove(id);
            CorpsesChanged();
        }

        public void AddGrave(GraveState g)
        {
            Graves.Add(g);
            CorpsesChanged();
            if (Graves.Count <= CorpseRules.MostGraves) return;
            int old = Graves.FindIndex(o => o.Kind == GraveKind.Ashes);
            if (old < 0) old = Graves.FindIndex(o => o.Kind == GraveKind.Mound);
            if (old >= 0) Graves.RemoveAt(old);
        }
    }
}
