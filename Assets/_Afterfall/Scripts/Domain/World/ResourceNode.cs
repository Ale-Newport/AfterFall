using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Items;

namespace Afterfall.Domain.World
{
    public sealed class ResourceYield
    {
        public string ItemId { get; set; } = "";
        public int Min { get; set; } = 1;
        public int Max { get; set; } = 1;

        /// <summary>Probability per harvest action that this yield drops at all.</summary>
        public float Chance { get; set; } = 1f;
    }

    /// <summary>A harvestable world object type: tree, rock, ore deposit, scrap pile, bush...</summary>
    public sealed class ResourceNodeDefinition
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public List<ResourceYield> Yields { get; set; } = new List<ResourceYield>();

        /// <summary>Harvest actions available before the node is depleted.</summary>
        public int Harvests { get; set; } = 3;

        /// <summary>Tool that improves yield (GatherPower multiplier).</summary>
        public ToolType PreferredTool { get; set; }

        /// <summary>Tool without which harvesting is impossible (None = bare hands work).</summary>
        public ToolType RequiredTool { get; set; }

        /// <summary>Seconds until a depleted node regrows; 0 = never.</summary>
        public float RespawnSeconds { get; set; }

        /// <summary>Seconds one harvest action takes by hand (tools halve it).</summary>
        public float ActionSeconds { get; set; } = 1.2f;

        /// <summary>Noise radius of one harvest action.</summary>
        public float NoiseRadius { get; set; } = 6f;

        public string Verb { get; set; } = "Gather";

        /// <summary>
        /// Seconds the interact key must be held before each harvest (0 = a click). Used for car
        /// wrecks, so salvaging one is a deliberate act and never what a stray click does.
        /// </summary>
        public float HoldSeconds { get; set; }
        public string Visual { get; set; } = "rock";
    }

    public sealed class ResourceNodeState
    {
        public EntityId Id { get; set; }
        public string DefId { get; set; } = "";
        public Vec3 Position { get; set; }
        public float Yaw { get; set; }
        public float Scale { get; set; } = 1f;
        public int RemainingHarvests { get; set; }
        public bool Depleted { get; set; }

        /// <summary>The layout key of a node in a chunked world ("" otherwise): untouched keyed nodes are not saved but remade from the layout.</summary>
        public string SeedKey { get; set; } = "";

        /// <summary>Harvested at least once (so it must be saved even when keyed).</summary>
        public bool Touched { get; set; }

        /// <summary>Simulation time at which a depleted node regrows (if its definition allows).</summary>
        public double RespawnAt { get; set; }

        /// <summary>A fuel pump's litres left in its station tank (-1 until first used; see FuelRules.EnsurePump).</summary>
        public float FuelLitres { get; set; } = -1f;

        /// <summary>
        /// Which of so many looks it has. An untouched node is put away with its chunk and comes back with another id, so its key says
        /// it, and where it has none its place.
        /// </summary>
        public int LookOf(int looks)
        {
            string name = SeedKey.Length > 0 ? SeedKey : $"{(int)Math.Round(Position.X * 10f)} {(int)Math.Round(Position.Z * 10f)}";
            return DeterministicRandom.Derive(0, "look:" + name).Range(0, looks);
        }
    }

    /// <summary>Items lying in the world: dropped stacks, the player's lost belongings, debris.</summary>
    public sealed class WorldDrop
    {
        public EntityId Id { get; set; }
        public Vec3 Position { get; set; }
        public Inventory Contents { get; set; }
        public string Label { get; set; } = "Dropped items";

        /// <summary>The player's belongings after death (highlighted, never despawns).</summary>
        public bool IsBelongings { get; set; }

        /// <summary>What things are put into and taken from: "Sack has no room for 3 Logs".</summary>
        public string Holder => IsBelongings ? "Lost Backpack" : "Sack";

        /// <summary>What it is, over what is in it: "Sack: Round Table". The label alone would name a sack after the thing it holds.</summary>
        public string Title => IsBelongings ? "Your belongings" : string.IsNullOrEmpty(Label) ? Holder : "Sack: " + Label;

        /// <summary>What can be done with it, after "[E]".</summary>
        public string Offer => IsBelongings ? "Look through your belongings" : string.IsNullOrEmpty(Label) ? "Open sack" : "Open sack: " + Label;
    }
}
