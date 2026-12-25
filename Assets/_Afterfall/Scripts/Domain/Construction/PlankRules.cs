using System;
using Afterfall.Core;
using Afterfall.Domain.Items;

namespace Afterfall.Domain.Construction
{
    /// <summary>
    /// Planks nailed across a closed door, up to four. A boarded door opens for nobody, from either side; whoever wants
    /// through breaks the planks first, then the door. They come off with a crowbar or a hammer, half of them whole.
    /// </summary>
    public static class PlankRules
    {
        public const int MaxPlanks = 4, NailsEach = 2;
        public const float PlankHealth = 100f;

        /// <summary>Seconds to nail one up and to take one off, and how far each is heard.</summary>
        public const float BoardSeconds = 2.5f, RemoveSeconds = 1.5f, BoardNoise = 8f, RemoveNoise = 10f;

        /// <summary>What takes planks off (an axe only breaks them).</summary>
        public const string RemoveTools = "pry|hammer";

        /// <summary>How many planks are still across it (a battered one counts until it gives).</summary>
        public static int Count(Structure s) => s == null ? 0 : Count(s.PlankHealth);

        public static int Count(float health) => health <= 0f ? 0 : Math.Min(MaxPlanks, (int)Math.Ceiling(health / PlankHealth));

        public static bool Boarded(Structure s) => s != null && s.PlankHealth > 0f;

        /// <summary>Why a plank cannot go on the door, or "".</summary>
        public static string BoardProblem(Structure s, BuildingDefinition def, Inventory bag)
        {
            if (!DoorRules.IsDoor(s, def)) return "Planks only go across a door.";
            if (DoorRules.IsBroken(s, def)) return "The door is broken off its hinges. Repair it before boarding it up.";
            if (s.DoorOpen) return "Close the door before boarding it up.";
            return RoomProblem(s.PlankHealth, bag);
        }

        /// <summary>Why no plank goes on over what is left of those there, whatever they are nailed to; or "".</summary>
        public static string RoomProblem(float health, Inventory bag)
        {
            if (Count(health) >= MaxPlanks && health > (MaxPlanks - 1) * PlankHealth + PlankHealth * .5f) return "There is no room for another plank.";
            if (bag == null || bag.Available(DismantleRules.PlankItem) < 1 || bag.Available(DismantleRules.NailItem) < NailsEach)
                return $"Each plank takes one wooden plank and {NailsEach} nails.";
            return "";
        }

        /// <summary>Nails one plank across a closed door (the materials are used up).</summary>
        public static OpResult Board(Structure s, BuildingDefinition def, Inventory bag)
        {
            string problem = BoardProblem(s, def, bag);
            if (problem.Length > 0) return OpResult.Fail("cannot_board", problem);
            if (!Use(bag)) return OpResult.Fail("materials", $"Each plank takes one wooden plank and {NailsEach} nails.");
            s.PlankHealth = WithOneMore(s.PlankHealth);
            s.Touched = true;
            int n = Count(s);
            return OpResult.Success(n == 1 ? "Nailed a plank across the door." : $"Nailed a plank across the door ({n} of {MaxPlanks}).");
        }

        /// <summary>Uses up what one plank takes.</summary>
        public static bool Use(Inventory bag) => bag.TryConsume(new[] { new ItemAmount(DismantleRules.PlankItem, 1), new ItemAmount(DismantleRules.NailItem, NailsEach) });

        public static float WithOneMore(float health) => Math.Min(MaxPlanks * PlankHealth, health + PlankHealth);

        /// <summary>What comes back of <paramref name="n"/> planks: half of them whole, with their nails.</summary>
        public static void Saved(int n, out int planks, out int nails)
        {
            planks = (n + 1) / 2;
            nails = n;
        }

        /// <summary>Takes every plank off; half of them come away whole, with their nails.</summary>
        public static void TakeDown(Structure s, out int planks, out int nails)
        {
            Saved(Count(s), out planks, out nails);
            s.PlankHealth = 0f;
            s.Touched = true;
        }

        /// <summary>The planks take a blow before the door does; returns what is left for the door.</summary>
        public static float Absorb(Structure s, float amount)
        {
            if (!Boarded(s)) return amount;
            s.Touched = true;
            float left = Math.Max(0f, amount - s.PlankHealth);
            s.PlankHealth = Math.Max(0f, s.PlankHealth - amount);
            return left;
        }

        /// <summary>"boarded up with 3 planks".</summary>
        public static string Describe(Structure s)
        {
            int n = Count(s);
            return n == 0 ? "" : $"boarded up with {n} plank{(n == 1 ? "" : "s")}";
        }
    }
}
