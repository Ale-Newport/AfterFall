using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    /// <summary>
    /// Survivors met around the world: a name, two trades they are good at, a line about themself
    /// and, for some, something they ask for before joining. Everything follows from the world seed
    /// and the survivor's key, so the same survivor is made every time.
    /// </summary>
    public static class SurvivorSeeds
    {
        private static readonly string[] FirstNames =
        {
            "Ada", "Bram", "Cora", "Dev", "Edith", "Finn", "Greta", "Hal", "Iris", "Jonah", "Kit", "Lena", "Milo", "Nell", "Owen",
            "Petra", "Quinn", "Rosa", "Silas", "Tamsin", "Ugo", "Vera", "Wes", "Yara", "Zeke", "Abel", "Bea", "Cal", "Dora", "Elias",
            "Faye", "Gil", "Hana", "Ivo", "June", "Kasper", "Lior", "Maud", "Nico", "Ottilie"
        };

        private static readonly string[] LastNames =
        {
            "Ashworth", "Bell", "Crane", "Doyle", "Ellery", "Fenn", "Garrow", "Hale", "Ingram", "Jory", "Kemp", "Lowe", "Marsh", "Nash",
            "Orme", "Pryce", "Quill", "Rook", "Sayer", "Thorne", "Vance", "Wren", "Yates", "Okafor", "Novak", "Sandoval", "Lindqvist", "Mehta"
        };

        private static readonly string[] Jobs = { "Build", "Haul", "Farm", "Gather", "Guard", "Mechanic", "Medic" };

        private static readonly string[] Trades = { "a builder", "a delivery driver", "a farmhand", "a forester", "a security guard", "a mechanic", "a nurse" };

        /// <summary>A trade in words ("a nurse") by the name of the work it makes someone good at.</summary>
        internal static string TradeOf(string job)
        {
            int i = System.Array.IndexOf(Jobs, job);
            return Trades[i < 0 ? 0 : i];
        }

        private static readonly string[] Streets = { "survivor:walk:", "survivor:cross:", "survivor:market:", "survivor:ward:", "survivor:street:" };

        /// <summary>Whether someone's day goes on in the streets of the city, at a market or at a bus stop, rather than in a hideout.</summary>
        public static bool OfTheStreets(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            foreach (string start in Streets)
                if (key.StartsWith(start, System.StringComparison.Ordinal)) return true;
            return key.EndsWith(":porter", System.StringComparison.Ordinal);
        }

        private static readonly (string Item, int Count, string Ask)[] Wants =
        {
            ("", 0, "I'll come if you have a bed for me."),
            ("", 0, "Have you got somewhere safe with a bed? Then I'm with you."),
            ("canned_food", 2, "I haven't eaten in two days. Bring me two cans of food and I'll come."),
            ("water_bottle", 2, "The water here made me ill. Two bottles of clean water and I'll follow you."),
            ("bandage", 2, "My leg needs dressing. Two bandages and I can walk to your place."),
            ("medkit", 1, "I'm hurt worse than I look. A medkit, and I'll work for you."),
            ("snack_bar", 3, "Three snack bars and a bed, and you've got yourself a worker.")
        };

        private static readonly HashSet<string> Women = new HashSet<string>(System.StringComparer.Ordinal)
        {
            "Ada", "Cora", "Edith", "Greta", "Iris", "Lena", "Mara", "Nell", "Petra", "Rosa", "Tamsin", "Vera", "Yara", "Bea", "Dora", "Faye", "Hana", "June",
            "Maud", "Ottilie"
        };

        /// <summary>Names that say nothing about who has them.</summary>
        private static readonly HashSet<string> Either = new HashSet<string>(System.StringComparer.Ordinal) { "Kit", "Lior", "Nico", "Quinn" };

        /// <summary>Whether somebody of this name is a woman; null where the name does not tell (or is none: a bus stop's porter).</summary>
        public static bool? IsWoman(string name)
        {
            int end = name.IndexOf(' ');
            string first = end < 0 ? name : name.Substring(0, end);
            return Women.Contains(first) ? true : first == "Porter" || Either.Contains(first) ? (bool?)null : false;
        }

        /// <summary>The first name of the survivor with this key, without making them (<see cref="Make"/>).</summary>
        public static string FirstNameOf(int worldSeed, string key) => FirstNames[DeterministicRandom.Derive(worldSeed, "survivor:" + key).Range(0, FirstNames.Length)];

        /// <summary>A name for the player's survivor.</summary>
        public static string AnyName(DeterministicRandom rng) => FirstNames[rng.Range(0, FirstNames.Length)] + " " + LastNames[rng.Range(0, LastNames.Length)];

        /// <summary>A survivor met <paramref name="where"/> ("in Ashford", "at Miller Farm"), standing at <paramref name="position"/>.</summary>
        public static SurvivorSeed Make(int worldSeed, string key, Vec3 position, string poiId, string where)
        {
            var rng = DeterministicRandom.Derive(worldSeed, "survivor:" + key);
            var s = new SurvivorSeed
            {
                Key = key, Name = FirstNames[rng.Range(0, FirstNames.Length)] + " " + LastNames[rng.Range(0, LastNames.Length)], Position = position, PoiId = poiId
            };
            int best = rng.Range(0, Jobs.Length), second = (best + 1 + rng.Range(0, Jobs.Length - 1)) % Jobs.Length;
            s.Skills[Jobs[best]] = 1.3f + rng.Range(0, 4) * 0.1f;
            s.Skills[Jobs[second]] = 1.1f + rng.Range(0, 3) * 0.1f;
            (string item, int count, string ask) = Wants[rng.Range(0, Wants.Length)];
            s.WantsItem = item;
            s.WantsCount = count;
            string[] openings =
            {
                $"I was {Trades[best]} {where} before all this.",
                $"I've been hiding {where} since it started. I was {Trades[best]}.",
                $"Everyone else left. I stayed {where}. I was {Trades[best]}, I can still be useful.",
                $"You're the first living face I've seen {where} for weeks. I was {Trades[best]}."
            };
            s.Story = openings[rng.Range(0, openings.Length)] + " " + ask;
            return s;
        }

        /// <summary>The first spot near <paramref name="near"/> on dry, gentle ground that none of the layout's props stands on.</summary>
        public static Vec3 ClearSpot(WorldLayout l, Vec3 near, float within = 24f) => ClearSpot(l, near, l.Props, within);

        /// <summary>The same, against <paramref name="props"/> (a chunk's own, on the worker making it).</summary>
        public static Vec3 ClearSpot(WorldLayout l, Vec3 near, List<PropPlacement> props, float within = 24f)
        {
            for (float r = 0f; r <= within; r += 2f)
            {
                int steps = r == 0f ? 1 : (int)(r * 3f);
                for (int i = 0; i < steps; i++)
                {
                    double a = i * System.Math.PI * 2.0 / steps;
                    float x = near.X + (float)System.Math.Cos(a) * r, z = near.Z + (float)System.Math.Sin(a) * r;
                    if (!l.IsInsideMap(x, z, 4f) || l.IsWater(x, z) || l.Height.SlopeDegrees(x, z) > 20f || OnProp(props, x, z)) continue;
                    return l.Ground(x, z);
                }
            }
            return l.Ground(near.X, near.Z);
        }

        private static bool OnProp(List<PropPlacement> props, float x, float z)
        {
            foreach (PropPlacement p in props)
            {
                float reach = System.Math.Max(p.Size.X, p.Size.Z) * 0.5f + 1.5f;
                if (System.Math.Abs(p.Position.X - x) > reach || System.Math.Abs(p.Position.Z - z) > reach) continue;
                Vec3 local = WorldGenerator.Rotate(new Vec3(x - p.Position.X, 0f, z - p.Position.Z), -p.Yaw);
                if (System.Math.Abs(local.X) <= p.Size.X * 0.5f + 1f && System.Math.Abs(local.Z) <= p.Size.Z * 0.5f + 1f) return true;
            }
            return false;
        }
    }
}
