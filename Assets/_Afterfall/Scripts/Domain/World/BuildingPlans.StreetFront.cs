using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    /// <summary>What a city building's ground floor is to a passer-by.</summary>
    public enum GroundTrade
    {
        /// <summary>Homes (or a shed, or a church): no shopfront.</summary>
        None,
        Shop,
        Cafe,
        Pub,

        /// <summary>An arcade of small shops.</summary>
        Market,

        /// <summary>The lobby of an office tower or a hotel.</summary>
        Lobby,

        /// <summary>A public building: hospital, school, library, station.</summary>
        Public
    }

    /// <summary>A city building's ground floor as seen from the street, known without laying out its rooms.</summary>
    public sealed class StreetFront
    {
        public GroundTrade Trade;

        /// <summary>The building's name, for the ones whose name depends on nothing else ("" for houses).</summary>
        public string Name = "";

        /// <summary>The ground floor has tall windows (0.6 to 2.9 m) on every side.</summary>
        public bool Glazed;

        /// <summary>The front itself has tall windows: every glazed ground floor, and a market of the newest coast.</summary>
        public bool TallFront;

        /// <summary>True for a trade behind display windows.</summary>
        public bool Displays => Trade != GroundTrade.None && Trade != GroundTrade.Public;

        /// <summary>Whether a place along the front is behind a shop's glass.</summary>
        public bool Behind(float x) => Displays && x > From && x < To;

        /// <summary>The front doors' middles, in the building's frame (1.6 m wide, 2.3 m high).</summary>
        public readonly List<float> Doors = new List<float>();

        /// <summary>The stretch of the front that belongs to the trade (a corner shop is the first house of its row).</summary>
        public float From, To;

        /// <summary>The middles of the front's bays that have a window: those clear of the doors.</summary>
        public readonly List<float> Bays = new List<float>();

        /// <summary>The windows the finished plan has in those bays (a partition can take one away); null when only the block is known.</summary>
        public List<float> Windows;

        /// <summary>Those of them that fill their bay, as wide as the shopfront's glass.</summary>
        public readonly List<float> Wide = new List<float>();

        /// <summary>How far along the front from a door the nearest tall window of a shop, a café or a market is; 0 where there is none.</summary>
        public float ShownBeside(float door)
        {
            float nearest = 0f;
            if (!TallFront || Trade == GroundTrade.Lobby) return nearest;
            foreach (float bay in Bays)
                if (bay >= From && bay <= To && (nearest == 0f || Math.Abs(bay - door) < Math.Abs(nearest))) nearest = bay - door;
            return nearest;
        }

        /// <summary>Whether a bay's window is there to look through, as far as is known.</summary>
        public bool HasWindow(float bay)
        {
            if (Windows == null) return true;
            foreach (float x in Windows)
                if (Math.Abs(x - bay) < 0.1f) return true;
            return false;
        }
    }

    public static partial class BuildingPlans
    {
        /// <summary>
        /// The ground floor of a city block from the street. It repeats the first decisions of
        /// <see cref="MakeCityBuilding"/> (the tests compare it with the finished plans), so the far view of a
        /// building shows the shop, the name and the doors it has when somebody walks up to it.
        /// </summary>
        public static StreetFront FrontOf(PropPlacement b)
        {
            CityShape s = ShapeOf(b);
            var front = new StreetFront { From = -s.Width * 0.5f, To = s.Width * 0.5f };
            bool shops = (b.Variant & 8) != 0;
            var rng = DeterministicRandom.Derive(9091, LayoutKey(CityBlockPlanId(b)));
            string street = Streets[rng.Range(0, Streets.Length)];
            List<float> edges = null;
            switch (b.Kind)
            {
                case "city_tower":
                    front.Trade = GroundTrade.Lobby;
                    front.Name = street + " Tower";
                    break;
                case "city_midrise":
                    rng.Range(0, 3); // the kind of tower, drawn for every building
                    int programme = b.Variant >> 4;
                    var use = programme > 0 && programme < ProgrammeNames.Length ? (Programme)programme : Programme.Standard;
                    front.Name = street + " " + (use == Programme.Standard ? "Mansions" : ProgrammeNames[programme]);
                    switch (use)
                    {
                        case Programme.Standard:
                            if (shops || rng.NextFloat() < 0.4f) front.Trade = rng.NextFloat() < 0.35f ? GroundTrade.Cafe : GroundTrade.Shop;
                            break;
                        case Programme.Store: front.Trade = GroundTrade.Shop; break;
                        case Programme.Pub: front.Trade = GroundTrade.Pub; break;
                        case Programme.Hotel:
                        case Programme.Hostel: front.Trade = GroundTrade.Lobby; break;
                        case Programme.MarketHall: front.Trade = GroundTrade.Market; break;
                        case Programme.Flats: break;
                        default: front.Trade = GroundTrade.Public; break;
                    }
                    break;
                case "city_terrace":
                case "city_semi":
                    edges = HouseEdges(s.Width, b.Kind == "city_semi", b.MetreKey);
                    if (shops)
                    {
                        front.Trade = GroundTrade.Shop;
                        if (edges.Count > 2) front.To = edges[1];
                    }
                    break;
                case "city_shed": front.Doors.Add(-2f); return front;
                default: front.Doors.Add(0f); return front;
            }
            front.Glazed = Glazes(front.Trade);
            front.TallFront = front.Glazed || (front.Trade == GroundTrade.Market && b.InteriorRevision >= 5);

            // The entrance is in the walkway beside the stair of each section, as in Section().
            float hx = s.Width * 0.5f, offX = BayOffset(s.Width);
            if (edges == null) edges = new List<float> { -hx, hx };
            for (int i = 0; i + 1 < edges.Count; i++)
            {
                float xa = i == 0 ? -hx + Ext : edges[i] + Part * 0.5f;
                float core = -hx + offX;
                while (core < xa + StairWidth + 1.7f) core += CityBay;
                front.Doors.Add((xa + StairWidth + core) * 0.5f);
            }
            ClearBays(front, s.Width);
            return front;
        }

        // The same margins as Windows().
        private static void ClearBays(StreetFront front, float width)
        {
            foreach (float u in BayCentres(width))
            {
                float x = u - width * 0.5f;
                bool clear = true;
                foreach (float door in front.Doors)
                    if (Math.Abs(door - x) < 0.8f + 1f) clear = false;
                if (clear) front.Bays.Add(x);
            }
        }

        /// <summary>The same, read off the finished building: what stands in front of its built and unbuilt floors.</summary>
        public static StreetFront FrontOf(BuildingPlan p)
        {
            float hx = p.Width * 0.5f;
            var front = new StreetFront { From = -hx, To = hx, Name = p.PitchedRoof ? "" : p.Name, Windows = new List<float>() };
            foreach (PlanRoom r in p.Rooms)
            {
                if (r.Floor != 0) continue;
                if (r.Name == "Shop") front.Trade = GroundTrade.Shop;
                else if (r.Name == "Café") front.Trade = p.Use == Programme.Pub ? GroundTrade.Pub : GroundTrade.Cafe;
                else if (r.Name == "Lobby") front.Trade = GroundTrade.Lobby;
            }
            if (front.Trade == GroundTrade.None && p.Use == Programme.MarketHall) front.Trade = GroundTrade.Market;
            else if (front.Trade == GroundTrade.None && p.Use != Programme.Standard && p.Use != Programme.Flats) front.Trade = GroundTrade.Public;
            front.Glazed = Glazes(front.Trade);
            front.TallFront = front.Glazed || (front.Trade == GroundTrade.Market && p.Hillside);
            if (p.PitchedRoof && front.Trade == GroundTrade.Shop)
            {
                List<float> edges = HouseEdges(p.Width, p.HippedRoof, p.Coastal);
                if (edges.Count > 2) front.To = edges[1];
            }
            foreach (PlanWall w in p.Walls)
            {
                if (w.Floor != 0 || !w.Exterior || !w.AlongX || w.Z0 < 0f) continue;
                float start = Math.Min(w.X0, w.X1);
                foreach (PlanOpening o in w.Openings)
                {
                    (o.Kind == PlanOpeningKind.Window ? front.Windows : front.Doors).Add(start + o.Center);
                    if (o.Kind == PlanOpeningKind.Window && o.Width > 2f) front.Wide.Add(start + o.Center);
                }
            }
            front.Doors.Sort();
            ClearBays(front, p.Width);
            return front;
        }

        /// <summary>The glass of a shopfront's bay: from inside its windows are as wide as the street sees them.</summary>
        public const float DisplayWidth = 3.1f;

        /// <summary>
        /// How wide the window of a bay can be that begins and ends clear of the building's corners: in the first and the last bay of a
        /// front that is whole bays long a few centimetres are missing, which the posts of the shopfront hide. 0 where so much is
        /// missing that the bay keeps a narrow window with a painted side light on either hand.
        /// </summary>
        internal static float DisplayAt(StreetFront front, float at)
        {
            float half = Math.Min(DisplayWidth * 0.5f, Math.Min(at - front.From, front.To - at) - Ext);
            return half > 1.45f ? half * 2f : 0f;
        }

        // Opens the windows behind a shopfront to their full width, wherever no door, party wall or corner is in the way.
        private static void OpenDisplays(BuildingPlan p)
        {
            if (!p.Hillside) return;
            StreetFront front = FrontOf(p);
            if (!front.TallFront) return;
            foreach (PlanWall w in p.Walls)
            {
                if (w.Floor != 0 || !w.Exterior || !w.AlongX || w.Z0 < 0f) continue;
                float start = Math.Min(w.X0, w.X1);
                foreach (PlanOpening o in w.Openings)
                {
                    float at = start + o.Center, width = DisplayAt(front, at), half = width * 0.5f;
                    if (o.Kind != PlanOpeningKind.Window || at < front.From || at > front.To) continue;
                    bool clear = width > 0f;
                    foreach (PlanOpening other in w.Openings)
                        if (other != o) clear &= Math.Abs(other.Center - o.Center) > half + (other.Kind == PlanOpeningKind.Door ? other.Width * 0.5f + 0.1f : half + 0.1f);
                    foreach (PlanWall inner in p.Walls)
                        if (inner.Floor == 0 && !inner.Exterior && !inner.AlongX && Math.Max(inner.Z0, inner.Z1) > w.Z0 - 0.6f) clear &= Math.Abs(inner.X0 - at) > half + inner.Thickness * 0.5f;
                    if (clear) o.Width = width;
                    // A market's stalls had the low windows of the rest of the building behind their tall fronts.
                    o.Bottom = 0.6f;
                    o.Top = 2.9f;
                }
            }
        }

        private static bool Glazes(GroundTrade t) => t == GroundTrade.Shop || t == GroundTrade.Cafe || t == GroundTrade.Pub || t == GroundTrade.Lobby;
    }
}
