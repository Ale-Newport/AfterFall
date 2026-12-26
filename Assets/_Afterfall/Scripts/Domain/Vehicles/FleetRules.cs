using System;
using Afterfall.Core;

namespace Afterfall.Domain.Vehicles
{
    /// <summary>What a place is like, for the vehicles that stand and drive there.</summary>
    public enum FleetQuarter
    {
        /// <summary>City streets of houses and flats.</summary>
        Homes,

        /// <summary>Shops, offices, towers.</summary>
        Centre,

        /// <summary>Workshops, sheds, docks.</summary>
        Works,

        /// <summary>Round a station, a landing or an airfield.</summary>
        Station,

        /// <summary>A small town or a village.</summary>
        Town,

        Country
    }

    /// <summary>
    /// Which kinds of vehicle a place has and how much room each takes. The world generator and the traffic ask here and know no
    /// content file; <c>FleetTests</c> holds the figures against vehicles.json.
    /// </summary>
    public static class FleetRules
    {
        public const string Sedan = "sedan", Hatchback = "hatchback", Wagon = "wagon", Suv = "suv", Pickup = "pickup", Van = "van",
                            Taxi = "taxi", Police = "police", Ambulance = "ambulance", Quad = "atv";

        private readonly struct Kind
        {
            public readonly string Id, Word;
            public readonly float HalfWidth, HalfLength, Tank;

            public Kind(string id, string word, float width, float length, float tank)
            {
                Id = id;
                Word = word;
                HalfWidth = width * 0.5f;
                HalfLength = length * 0.5f;
                Tank = tank;
            }
        }

        private static readonly Kind[] Kinds =
        {
            new Kind(Hatchback, "hatchback", 1.70f, 3.95f, 38f), new Kind(Sedan, "sedan", 1.80f, 4.50f, 45f), new Kind(Wagon, "station wagon", 1.80f, 4.75f, 55f),
            new Kind(Suv, "off-roader", 1.92f, 4.60f, 80f), new Kind(Pickup, "pickup", 1.85f, 4.60f, 70f), new Kind(Van, "panel van", 1.98f, 5.20f, 70f),
            new Kind(Taxi, "taxi", 1.80f, 4.50f, 60f), new Kind(Police, "police cruiser", 1.85f, 4.70f, 68f), new Kind(Ambulance, "ambulance", 2.10f, 5.80f, 85f),
            new Kind(Quad, "quad bike", 1.20f, 2.10f, 12f)
        };

        // How many in a hundred, in the order of the kinds above: standing at the kerb, and driving past.
        private static readonly int[][] Standing =
        {
            /* Homes   */ new[] { 34, 26, 20, 7, 6, 5, 2, 0, 0, 0 },
            /* Centre  */ new[] { 24, 28, 10, 5, 3, 16, 14, 0, 0, 0 },
            /* Works   */ new[] { 6, 8, 6, 4, 26, 50, 0, 0, 0, 0 },
            /* Station */ new[] { 14, 18, 8, 3, 2, 10, 45, 0, 0, 0 },
            /* Town    */ new[] { 25, 24, 18, 9, 14, 8, 2, 0, 0, 0 },
            /* Country */ new[] { 7, 12, 12, 22, 34, 4, 0, 0, 0, 9 }
        };

        private static readonly int[][] Driving =
        {
            /* Homes   */ new[] { 33, 26, 20, 6, 4, 6, 3, 1, 1, 0 },
            /* Centre  */ new[] { 22, 24, 8, 4, 2, 14, 20, 4, 2, 0 },
            /* Works   */ new[] { 9, 12, 6, 3, 22, 46, 1, 1, 0, 0 },
            /* Station */ new[] { 15, 18, 8, 3, 2, 10, 42, 2, 0, 0 },
            /* Town    */ new[] { 26, 24, 18, 8, 13, 8, 2, 1, 0, 0 },
            /* Country */ new[] { 10, 14, 13, 22, 32, 8, 0, 1, 0, 0 }
        };

        /// <summary>The widest and longest of what stands or drives in a street.</summary>
        public const float WidestHalf = 1.05f, LongestHalf = 2.9f;

        /// <summary>A vehicle that belongs to a place is not made with an end nearer than this to the survivor (m).</summary>
        public const float ClearOfSurvivor = 5f;

        /// <summary>Half the length and width of the sedan that stopping places and gaps were first measured for.</summary>
        public const float PlainHalf = 2.25f, PlainWide = 0.9f;

        public static float HalfWidth(string id) => Of(id).HalfWidth;
        public static float HalfLength(string id) => Of(id).HalfLength;
        public static float Tank(string id) => Of(id).Tank;

        /// <summary>The kind as it is written on a key: "panel van".</summary>
        public static string Word(string id) => Of(id).Word;

        /// <summary>Metres a vehicle reaches further out at each end than a sedan (0 for one that is shorter).</summary>
        public static float Overhang(string id) => Math.Max(0f, HalfLength(id) - PlainHalf);

        /// <summary>Metres a vehicle is wider to each side than a sedan (0 for a narrower one).</summary>
        public static float Overwidth(string id) => Math.Max(0f, HalfWidth(id) - PlainWide);

        /// <summary>The kind for a place, by a roll 0..1.</summary>
        public static string Parked(FleetQuarter quarter, float roll) => Pick(Standing[(int)quarter], roll);
        public static string OnTheRoad(FleetQuarter quarter, float roll) => Pick(Driving[(int)quarter], roll);

        /// <summary>The loot table of what a vehicle carries, by its kind and where it stands or was going.</summary>
        public static string Load(string id, FleetQuarter quarter, float roll)
        {
            switch (id)
            {
                case Police: return "vehicle_police";
                case Ambulance: return "vehicle_ambulance";
                case Taxi: return "vehicle_taxi";
                case Quad: return "";
                case Van:
                    // Builders and fitters work everywhere; deliveries go to the shops.
                    return roll < (quarter == FleetQuarter.Works || quarter == FleetQuarter.Country ? 0.8f : quarter == FleetQuarter.Homes || quarter == FleetQuarter.Town ? 0.6f : 0.25f) ? "vehicle_tools" : "vehicle_goods";
                case Wagon:
                case Suv: return roll < 0.55f ? "vehicle_camping" : "vehicle_car";
                case Pickup: return quarter == FleetQuarter.Works ? "vehicle_tools" : quarter == FleetQuarter.Country || quarter == FleetQuarter.Town ? "vehicle_farm" : "vehicle_car";
                default: return "vehicle_car";
            }
        }

        /// <summary>How many in a hundred of a kind stand in a place.</summary>
        public static int Share(FleetQuarter quarter, string id, bool driving)
        {
            int[] shares = (driving ? Driving : Standing)[(int)quarter];
            return shares[Array.FindIndex(Kinds, k => k.Id == id)];
        }

        private static string Pick(int[] shares, float roll)
        {
            float at = Math.Max(0f, Math.Min(0.99999f, roll)) * 100f;
            for (int i = 0; i < shares.Length; i++)
            {
                if (at < shares[i]) return Kinds[i].Id;
                at -= shares[i];
            }
            return Sedan;
        }

        private static Kind Of(string id)
        {
            foreach (Kind k in Kinds)
                if (k.Id == id) return k;
            return Kinds[1];
        }

        /// <summary>Whether two boxes on the ground touch: each by its middle, its yaw and half its width and length.</summary>
        public static bool Touch(Vec3 a, float yawA, float wideA, float longA, Vec3 b, float yawB, float wideB, float longB)
        {
            float dx = b.X - a.X, dz = b.Z - a.Z;
            double ra = yawA * Math.PI / 180.0, rb = yawB * Math.PI / 180.0;
            float sa = (float)Math.Sin(ra), ca = (float)Math.Cos(ra), sb = (float)Math.Sin(rb), cb = (float)Math.Cos(rb);
            float across = Math.Abs(ca * cb + sa * sb), along = Math.Abs(ca * sb - sa * cb);
            // Parted along one of the four sides' directions, they do not touch.
            return Math.Abs(dx * ca - dz * sa) < wideA + wideB * across + longB * along
                && Math.Abs(dx * sa + dz * ca) < longA + wideB * along + longB * across
                && Math.Abs(dx * cb - dz * sb) < wideB + wideA * across + longA * along
                && Math.Abs(dx * sb + dz * cb) < longB + wideA * along + longA * across;
        }
    }
}
