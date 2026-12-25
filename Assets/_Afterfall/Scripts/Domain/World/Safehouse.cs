using System.Collections.Generic;
using System.Text;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;

namespace Afterfall.Domain.World
{
    /// <summary>
    /// A building the survivor has marked as home, with how its street doors and ground floor windows stood when they were last
    /// there. For the map and the journal only: nothing in the simulation goes by it.
    /// </summary>
    public sealed class Safehouse
    {
        /// <summary>Its building plan's id.</summary>
        public string Plan { get; set; } = "";

        /// <summary>One household of a pair or a row, as its rooms' names begin ("No. 178"); "" for the whole building.</summary>
        public string Household { get; set; } = "";

        /// <summary>Its address.</summary>
        public string Name { get; set; } = "";

        /// <summary>Where on the map it is marked: the middle of its rooms.</summary>
        public Vec3 Position { get; set; }

        /// <summary>When the survivor last saw how it stands, in seconds of the clock.</summary>
        public double SeenAt { get; set; }

        /// <summary>What they saw then.</summary>
        public HomeReading Reading { get; set; }

        /// <summary>The household a room belongs to ("No. 178" of "No. 178, kitchen"), "" where the building is one.</summary>
        public static string HouseholdOf(PlanRoom room)
        {
            int comma = room == null || !room.Name.StartsWith("No. ", System.StringComparison.Ordinal) ? -1 : room.Name.IndexOf(',');
            return comma < 0 ? "" : room.Name.Substring(0, comma);
        }

        /// <summary>The address of a household: "178 Elm Avenue" of "178–180 Elm Avenue", else the building's name.</summary>
        public static string AddressOf(BuildingPlan plan, string household)
        {
            int space = plan.Name.IndexOf(' ');
            return household.Length == 0 || space < 0 ? plan.Name : household.Substring("No. ".Length) + plan.Name.Substring(space);
        }
    }

    /// <summary>How a home's street doors and ground floor windows stand.</summary>
    public struct HomeReading
    {
        public int Doors, DoorsBoarded, DoorsLocked, DoorsOpen;
        public int Windows, Boarded, Broken, Open, Drawn;

        /// <summary>Counts them. A door whose floor was never entered counts as shut.</summary>
        public static HomeReading Of(WorldState w, ContentDatabase content, BuildingPlan plan, string household)
        {
            var r = new HomeReading();
            foreach (PlanFixture f in plan.Fixtures)
            {
                if (!FrontDoors.IsStreetDoor(f) || Safehouse.HouseholdOf(plan.RoomAt(0, f.X, f.Z - 1f) ?? plan.RoomAt(0, f.X, f.Z + 1f)) != household) continue;
                r.Doors++;
                Structure door = w.StructureAtKey(f.Key);
                if (door == null) continue;
                if (DoorRules.IsPassable(door, content.Building(door.DefId))) r.DoorsOpen++;
                else if (PlankRules.Boarded(door)) r.DoorsBoarded++;
                else if (door.DoorLocked) r.DoorsLocked++;
            }
            foreach (PlanWindow window in PlanWindows.On(plan, 0))
            {
                if (Safehouse.HouseholdOf(plan.RoomAt(0, window.X - window.OutX * 0.5f, window.Z - window.OutZ * 0.5f)) != household) continue;
                WindowState s = w.WindowAt(window.Key);
                r.Windows++;
                // One thing each, the one that matters most: planks hold whatever is behind them.
                if (WindowRules.Planks(s) > 0) r.Boarded++;
                else if (WindowRules.Broken(s)) r.Broken++;
                else if (WindowRules.Open(s)) r.Open++;
                else if (WindowRules.Drawn(window, s)) r.Drawn++;
            }
            return r;
        }

        /// <summary>Nothing stands open: every door is locked or boarded up, and no window is open or broken without planks.</summary>
        public bool Shut => DoorsLocked + DoorsBoarded == Doors && Broken == 0 && Open == 0;

        /// <summary>In words, what stands open first.</summary>
        public string Describe()
        {
            var text = new StringBuilder();
            void Say(string part) => text.Append(text.Length == 0 ? "" : " ").Append(part).Append('.');
            int unlocked = Doors - DoorsOpen - DoorsLocked - DoorsBoarded;
            if (Doors == 1) Say(DoorsOpen > 0 ? "The street door stands open" : DoorsBoarded > 0 ? "The street door is boarded up" : DoorsLocked > 0 ? "The street door is locked" : "The street door is shut but not locked");
            else if (Doors > 1) Say("Street doors: " + List((DoorsOpen, "open"), (unlocked, "shut but not locked"), (DoorsLocked, "locked"), (DoorsBoarded, "boarded up")));
            if (Windows == 0) return text.ToString();
            int whole = Windows - Broken - Open - Boarded - Drawn;
            if (whole == Windows) Say($"{(Windows == 1 ? "The ground floor window is" : $"The {Windows} ground floor windows are")} shut and in one piece, with nothing across {(Windows == 1 ? "it" : "them")}");
            else Say("Ground floor windows: " + List((Broken, "broken"), (Open, "open"), (whole, "with bare glass"), (Drawn, "with the curtains drawn"), (Boarded, "boarded up")));
            return text.ToString();
        }

        private static string List(params (int Count, string What)[] parts)
        {
            var said = new List<string>();
            foreach ((int count, string what) in parts)
                if (count > 0) said.Add($"{count} {what}");
            return string.Join(", ", said);
        }
    }
}
