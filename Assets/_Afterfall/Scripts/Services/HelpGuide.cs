using System.Text;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    /// <summary>
    /// The help window's guide to the first days, for the world being played (or for any world from the main menu). Its keys
    /// are written for <see cref="ControlHints"/>.
    /// </summary>
    public static class HelpGuide
    {
        public static string Text(GameSession session)
        {
            var sb = new StringBuilder("Getting started\n");
            StartingHome home = session?.World.Home;
            bool coast = session != null && session.World.Settings.IsCoast();
            if (home != null)
                sb.Append($"1. Go home: {home.Name} is marked on your map [M]. There is food and water in the kitchen, and a bag upstairs.\n");
            else if (coast) sb.Append("1. Look for food, water and a bag in the houses around your stop.\n");
            else if (session != null) sb.Append("1. Loot the supply crate at your camp.\n");
            else sb.Append("1. Search the crate at your camp, or go home if you started on the coast: your house is marked on the map [M].\n");
            sb.Append("2. Gather branches, stones and fiber by hand. Craft rope and a stone axe [I].\n");
            sb.Append("3. With an axe, a hammer or a crowbar, hold X at wooden furniture to take it apart for planks and nails.\n");
            sb.Append("4. Nail planks across a closed door by holding F at it. Build a workbench [B], then walls and a crate.\n");
            sb.Append(coast ? "5. Find iron ore in rust-brown rocks in open country outside the towns (it needs a pickaxe) to unlock furnaces.\n"
                : session != null ? "5. Find iron ore at the Old Quarry in the north (it needs a pickaxe) to unlock furnaces.\n"
                : "5. Find iron ore (it needs a pickaxe) to unlock furnaces.\n");
            sb.Append(coast ? "6. A generator schematic turns up in the bookshelves and studies of the bigger houses. Smelt ingots and build the generator.\n"
                : session != null ? "6. Smelt ingots. Recover the generator schematic at the Ridge Substation (dangerous) and build the generator.\n"
                : "6. Smelt ingots. Recover a generator schematic and build the generator.\n");
            sb.Append("7. Build a Machine Workshop beside it and make gears in it to unlock the electric water pump: clean water for good.\n");
            sb.Append("Your journal [J] says what to do next. [G] shows every container within reach, and the floor, in one window.\n");
            sb.Append("Noise and light attract the infected. Night is dangerous. Machines explain why they stop.\n");
            // An older save has none of them, and a new game can leave them out.
            if (session == null || session.World.Settings.UncommonInfected)
            {
                sb.Append("From the third day some infected are different. Stamp on a crawler [V]. Step back when a bloated one falls: it bursts. Hit a screamer while it draws breath. ");
                sb.Append("Knock an armored one down first, or shoot its legs.\n");
            }
            sb.Append("The dead stay where they fall. With a body: [Hold E] to search it, [R] to drag it (no firearm in hand), [Hold X] to bury it (shovel), [Hold F] to burn it. Bodies left near your base make people ill.\n\n");
            sb.Append("Locked doors: a crowbar opens them quietly enough, an axe or a sledgehammer goes through them loudly, and a shoulder is a last resort (hold X). ");
            sb.Append("A yellow bell box over the door means an alarm: hold E at the ringing panel inside to silence it.\n\n");
            sb.Append("Vehicles: aim at a part. [E] opens a door, gets in through the driver's door, opens the glovebox through the passenger's, ");
            sb.Append("opens the trunk, a van's rear doors or the hood; [F] closes them again. Fuel: [E] at a gas station pump fills a vehicle or a jerrycan; ");
            sb.Append("[E] at the filler pours a jerrycan in, [F] siphons. Burnt-out wrecks are scrap: hold E to salvage them.");
            return sb.ToString();
        }
    }
}
