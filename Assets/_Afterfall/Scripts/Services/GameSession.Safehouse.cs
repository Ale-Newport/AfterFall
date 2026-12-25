using Afterfall.Core;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    // The building the survivor calls home: marked by them, read by them, and used by nothing else.
    public sealed partial class GameSession
    {
        /// <summary>How near a home the survivor sees how it stands, in metres from its middle.</summary>
        private const float HomeSight = 25f;

        /// <summary>The building the survivor is inside of, with the part of it that is one household (null when out of doors).</summary>
        public PlacedPlan HouseAround(out string household)
        {
            household = "";
            foreach (PlacedPlan b in World.Layout.Plans)
            {
                if (Vec3.DistanceXZ(b.Origin, Player.Position) > 60f || !b.ToPlan(Player.Position, out float x, out float z, out int floor)) continue;
                PlanRoom room = b.Plan.RoomAt(floor, x, z);
                if (room == null) continue;
                household = Safehouse.HouseholdOf(room);
                return b;
            }
            return null;
        }

        /// <summary>Whether the survivor stands in the home they marked.</summary>
        public bool AtMarkedHome => World.Safehouse != null && HouseAround(out string household) is PlacedPlan b && b.Plan.Id == World.Safehouse.Plan && household == World.Safehouse.Household;

        /// <summary>Marks the building the survivor is in as home, on the map and in the journal. One at a time: the last one marked.</summary>
        public OpResult MarkHome()
        {
            PlacedPlan house = HouseAround(out string household);
            if (house == null) return OpResult.Fail("outside", "Go into a building first: home is a place with walls.");
            if (AtMarkedHome) return OpResult.Fail("home", "This is your home already.");
            string name = Safehouse.AddressOf(house.Plan, household);
            World.Safehouse = new Safehouse { Plan = house.Plan.Id, Household = household, Name = name, Position = MiddleOf(house, household) };
            LookAtHome(house);
            return OpResult.Success($"{name} is your home now: it is on your map, and the journal says how its doors and windows stand.");
        }

        /// <summary>Takes the mark off again.</summary>
        public OpResult ForgetHome()
        {
            if (World.Safehouse == null) return OpResult.Fail("none", "You have not marked a home.");
            string name = World.Safehouse.Name;
            World.Safehouse = null;
            return OpResult.Success($"{name} is no longer marked as your home.");
        }

        private static Vec3 MiddleOf(PlacedPlan house, string household)
        {
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            foreach (PlanRoom r in house.Plan.Rooms)
            {
                if (r.Floor != 0 || Safehouse.HouseholdOf(r) != household) continue;
                x0 = System.Math.Min(x0, System.Math.Min(r.X0, r.X1));
                x1 = System.Math.Max(x1, System.Math.Max(r.X0, r.X1));
                z0 = System.Math.Min(z0, System.Math.Min(r.Z0, r.Z1));
                z1 = System.Math.Max(z1, System.Math.Max(r.Z0, r.Z1));
            }
            return x0 > x1 ? house.Origin : house.ToWorld((x0 + x1) * 0.5f, (z0 + z1) * 0.5f, 0);
        }

        private void LookAtHome(PlacedPlan house)
        {
            World.Safehouse.Reading = HomeReading.Of(World, Content, house.Plan, World.Safehouse.Household);
            World.Safehouse.SeenAt = Now;
        }

        // What has happened to it while they were away shows when they are back, not before.
        partial void TickWindows(double dt)
        {
            Safehouse home = World.Safehouse;
            if (home == null || Now < home.SeenAt + 1.0) return;
            if (Vec3.DistanceXZ(home.Position, Player.Position) > HomeSight) return;
            foreach (PlacedPlan b in World.Layout.Plans)
                if (b.Plan.Id == home.Plan)
                {
                    LookAtHome(b);
                    return;
                }
        }
    }
}
