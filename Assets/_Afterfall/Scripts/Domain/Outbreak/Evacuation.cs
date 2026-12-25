using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Outbreak
{
    /// <summary>How far along an evacuation post is.</summary>
    public enum PostStage
    {
        /// <summary>Not set up yet.</summary>
        Planned,

        /// <summary>Its table takes names and its buses leave.</summary>
        Open,

        /// <summary>The last bus has gone and the district falls.</summary>
        Closed,

        /// <summary>Overrun with the district: what the army could not carry away is still there.</summary>
        Abandoned
    }

    /// <summary>A place where the army takes people out of the region before the district around it falls.</summary>
    public sealed class EvacuationPost
    {
        internal EvacuationPost(TransitStop stop, OutbreakTimeline.Place place, Vec3 at, float yaw)
        {
            Stop = stop;
            Place = place;
            At = at;
            Yaw = yaw;
        }

        public TransitStop Stop { get; }
        public OutbreakTimeline.Place Place { get; }
        public string Name => Stop.Name;

        /// <summary>The middle of its ground, and the way its table faces (degrees).</summary>
        public Vec3 At { get; }
        public float Yaw { get; }

        /// <summary>Key of its fixtures, which are kept like the furniture of a building.</summary>
        public string Key => EvacuationRules.KeyMark + Name + ":";

        /// <summary>Hours of the outbreak at which it opens and at which its last bus leaves.</summary>
        public double OpensAt => LeavesAt - EvacuationRules.OpenHours;
        public double LeavesAt => Place.FallsAt - EvacuationRules.LeavesBefore;

        public PostStage StageAt(double hours) =>
            hours < OpensAt ? PostStage.Planned : hours <= LeavesAt ? PostStage.Open : hours < Place.FallsAt + OutbreakTimeline.FallingHours ? PostStage.Closed : PostStage.Abandoned;
    }

    /// <summary>What a game remembers of the evacuation (saved).</summary>
    public sealed class EvacuationState
    {
        /// <summary>The post that took the survivor's name, "" while none has.</summary>
        public string Registered { get; set; } = "";

        /// <summary>What has been said of each post, by its name.</summary>
        public SortedDictionary<string, PostNews> Told { get; } = new SortedDictionary<string, PostNews>(StringComparer.Ordinal);

        /// <summary>How much of each post has been put up, by its name.</summary>
        public SortedDictionary<string, PostStage> Built { get; } = new SortedDictionary<string, PostStage>(StringComparer.Ordinal);

        /// <summary>The posts whose infected have been met or passed by, by name.</summary>
        public SortedSet<string> Overrun { get; } = new SortedSet<string>(StringComparer.Ordinal);

        /// <summary>The post the survivor left the region from; such a game is over and is not saved.</summary>
        public EvacuationPost Left { get; set; }

        public bool Marked => Registered.Length > 0 || Told.Count > 0 || Built.Count > 0 || Overrun.Count > 0;
    }

    /// <summary>What the survivor has heard about a post.</summary>
    public enum PostNews
    {
        None,

        /// <summary>That it opens, and when its last bus leaves.</summary>
        Opening,

        /// <summary>That the last bus leaves within the hour or two.</summary>
        LastCall,

        /// <summary>That it has gone.</summary>
        Gone
    }

    /// <summary>The survivor got out: the run is over, and not by death.</summary>
    public sealed class SurvivorEvacuated : IGameEvent
    {
        public SurvivorEvacuated(EvacuationPost from)
        {
            From = from;
        }

        public EvacuationPost From { get; }
    }

    /// <summary>
    /// The way out of Kessel Coast: three posts, in the city, in the port and inland, one after the other as the fall reaches
    /// them. Everything follows from the seed and the clock.
    /// </summary>
    public static class EvacuationRules
    {
        public const string KeyMark = "evac:";
        public const string Table = "table";

        /// <summary>How long a post stands open, and how long before its district falls the last bus leaves (hours at normal pace).</summary>
        public const double OpenHours = 12, LeavesBefore = 1;

        /// <summary>The radio tells of a post this long before it opens, and calls for the last bus this long before it leaves.</summary>
        public const double ToldAhead = 12, LastCall = 2;

        /// <summary>From how far the tents and the bus tell their own story (m).</summary>
        public const float Noticed = 60f;

        /// <summary>How many infected wander about an abandoned post when somebody comes near it.</summary>
        public const int Strays = 5;

        /// <summary>Whether a fixture is the table where names are taken.</summary>
        public static bool IsTable(string seedKey) => seedKey != null && seedKey.StartsWith(KeyMark, StringComparison.Ordinal) && seedKey.EndsWith(":" + Table, StringComparison.Ordinal);

        private static readonly string[] Towns = { "Northbridge", "Gullhaven", "Greater Millbrook" };

        /// <summary>The posts of a world, in the order in which they close; none where nothing falls.</summary>
        public static List<EvacuationPost> Posts(WorldLayout layout, OutbreakTimeline timeline)
        {
            var posts = new List<EvacuationPost>();
            if (timeline == null || !(layout?.Chunks is BasinWorld basin)) return posts;
            foreach (string town in Towns)
                foreach (TransitStop stop in basin.Stops)
                {
                    if (stop.Mode != "Bus" || stop.Name != town) continue;
                    OutbreakTimeline.Place place = timeline.PlaceAt(stop.Position.X, stop.Position.Z);
                    if (place != null && !place.HoldsOut && basin.PostSite(stop, out Vec3 at, out float yaw)) posts.Add(new EvacuationPost(stop, place, at, yaw));
                    break;
                }
            posts.Sort((a, b) => a.LeavesAt != b.LeavesAt ? a.LeavesAt.CompareTo(b.LeavesAt) : string.CompareOrdinal(a.Name, b.Name));
            return posts;
        }

        /// <summary>One thing that stands at a post: from the middle of its ground, turned with it.</summary>
        public readonly struct Piece
        {
            public Piece(string key, string def, float x, float z, float yaw, string loot = "", params string[] inside)
            {
                Key = key;
                Def = def;
                X = x;
                Z = z;
                Yaw = yaw;
                Loot = loot;
                Inside = inside;
            }

            public string Key { get; }
            public string Def { get; }
            public float X { get; }
            public float Z { get; }
            public float Yaw { get; }
            public string Loot { get; }
            public string[] Inside { get; }
        }

        /// <summary>What the army puts up: a table to queue at, two tents, and sandbags at the corners.</summary>
        public static readonly Piece[] Camp =
        {
            new Piece(Table, "loot_desk", 0f, 2.2f, 0f),
            new Piece("tent1", "pitched_tent", -4.6f, -2.6f, 90f),
            new Piece("tent2", "pitched_tent", 4.6f, -2.6f, -90f),
            new Piece("bags1", "sandbag_wall", -4.9f, 4.2f, 0f),
            new Piece("bags2", "sandbag_wall", 4.9f, 4.2f, 0f),
            new Piece("bags3", "sandbag_wall", -6.6f, 1.2f, 90f),
            new Piece("bags4", "sandbag_wall", 6.6f, 1.2f, 90f)
        };

        /// <summary>What it leaves behind.</summary>
        public static readonly Piece[] Stores =
        {
            new Piece("rations", "loot_crate", -1.6f, -2.8f, 8f, "store", "canned_food", "canned_food", "canned_food", "canned_food", "water_bottle", "water_bottle", "water_bottle"),
            new Piece("medicine", "loot_crate", 0f, -3.2f, -4f, "medical", "medkit", "medkit", "bandage", "bandage", "antibiotics", "antibiotics", "painkillers"),
            new Piece("equipment", "loot_crate", 1.7f, -2.7f, 12f, "electrical", "battery", "battery", "hat_gas_mask")
        };

        /// <summary>Handed over the table once, to everyone who puts their name down.</summary>
        public static readonly (string Item, int Count)[] Rations = { ("canned_food", 2), ("water_bottle", 2), ("bandage", 2) };
    }
}

namespace Afterfall.Domain.World
{
    public sealed partial class WorldState
    {
        /// <summary>The way out of the region (see <see cref="Afterfall.Domain.Outbreak.EvacuationRules"/>).</summary>
        public Afterfall.Domain.Outbreak.EvacuationState Evacuation { get; } = new Afterfall.Domain.Outbreak.EvacuationState();
    }
}
