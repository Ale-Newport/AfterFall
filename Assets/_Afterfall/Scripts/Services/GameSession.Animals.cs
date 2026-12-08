using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Animals;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;

namespace Afterfall.Services
{
    // Livestock: leading sheep home on a leash, feeding and watering them, shearing them and dressing a prize one.
    public sealed partial class GameSession
    {
        /// <summary>Every animal's day (<see cref="LivestockRules"/>).</summary>
        public AnimalSystem Animals { get; private set; }

        private void CreateAnimals()
        {
            Animals = new AnimalSystem(World, Content, Events);
            if (Animals.Movement is DirectAnimalMovement walk) walk.GroundHeight = p => World.Layout.HeightAt(p.X, p.Z);
        }

        /// <summary>The animal with id <paramref name="id"/>, or null.</summary>
        public AnimalState Animal(EntityId id) => World.Animals.TryGetValue(id, out AnimalState a) ? a : null;

        /// <summary>The animal on the survivor's lead, or null.</summary>
        public AnimalState LedAnimal()
        {
            foreach (AnimalState a in World.Animals.Values)
                if (a.Led) return a;
            return null;
        }

        /// <summary>Why the survivor cannot handle animal <paramref name="id"/> now ("" if they can).</summary>
        private string AnimalProblem(EntityId id, out AnimalState a)
        {
            a = Animal(id);
            if (Player.Vitals.IsDead) return DeadReason;
            if (a == null) return "There is no animal there.";
            if (Player.InVehicle) return "Get out first.";
            if (Vec3.DistanceXZ(a.Position, Player.Position) > LivestockRules.Reach) return $"Walk up to {a.Name} first.";
            return "";
        }

        /// <summary>Clips a leash on animal <paramref name="id"/> (or takes up the one it trails) and leads it.</summary>
        public OpResult LeadAnimal(EntityId id)
        {
            string problem = AnimalProblem(id, out AnimalState a);
            if (problem.Length > 0) return OpResult.Fail("animal", problem);
            return LivestockRules.Lead(World, a, Player.Inventory);
        }

        /// <summary>Lets the animal on the lead go where it stands; the leash comes back to the backpack.</summary>
        public OpResult LetAnimalGo(EntityId id)
        {
            AnimalState a = Animal(id);
            if (a == null || !a.Led) return OpResult.Fail("not_led", "It is not on your lead.");
            OpResult r = LivestockRules.LetGo(World, a, Player.Inventory);
            if (r.Ok && a.Kept) Events.Publish(new Notification(r.Message, Severity.Success));
            return r;
        }

        /// <summary>Why the survivor cannot shear animal <paramref name="id"/> now ("" if they can).</summary>
        public string ShearProblem(EntityId id)
        {
            string problem = AnimalProblem(id, out AnimalState a);
            if (problem.Length > 0) return problem;
            if (a.Fleece < LivestockRules.MinFleece) return $"{a.Name}'s fleece is too short to shear ({a.Fleece * 100f:0} % grown).";
            return LivestockRules.FindShears(new List<Inventory> { Player.Inventory }, out string why).Found ? "" : why;
        }

        /// <summary>Shears animal <paramref name="id"/> with sheep shears from the backpack; the wool goes in it (or on the ground).</summary>
        public OpResult ShearAnimal(EntityId id)
        {
            string problem = AnimalProblem(id, out AnimalState a);
            if (problem.Length > 0) return OpResult.Fail("animal", problem);
            OpResult r = LivestockRules.Shear(a, new List<Inventory> { Player.Inventory }, out ItemAmount wool);
            if (!r.Ok) return r;
            GiveToPlayerOrDrop(wool, "Wool");
            World.MarkChanged();
            return r;
        }

        /// <summary>Ties the bow tie in <paramref name="slot"/> on animal <paramref name="id"/>.</summary>
        public OpResult DressAnimal(EntityId id, int slot)
        {
            string problem = AnimalProblem(id, out AnimalState a);
            if (problem.Length > 0) return OpResult.Fail("animal", problem);
            return LivestockRules.Dress(World, a, Player.Inventory, slot);
        }

        /// <summary>Ties the bow tie in <paramref name="slot"/> on the nearest animal within reach.</summary>
        public OpResult DressNearestAnimal(int slot)
        {
            AnimalState a = NearestAnimal(LivestockRules.Reach);
            if (a == null) return OpResult.Fail("no_animal", "Walk up to an animal kept at the settlement to tie it on.");
            return DressAnimal(a.Id, slot);
        }

        /// <summary>Takes animal <paramref name="id"/>'s bow tie off into the backpack.</summary>
        public OpResult UndressAnimal(EntityId id)
        {
            string problem = AnimalProblem(id, out AnimalState a);
            if (problem.Length > 0) return OpResult.Fail("animal", problem);
            return LivestockRules.Undress(World, a, Player.Inventory);
        }

        /// <summary>The animal nearest the survivor within <paramref name="radius"/>, or null.</summary>
        public AnimalState NearestAnimal(float radius)
        {
            AnimalState best = null;
            float bestD = radius;
            foreach (AnimalState a in World.Animals.Values)
            {
                float d = Vec3.DistanceXZ(a.Position, Player.Position);
                if (d > bestD || (d == bestD && best != null && a.Id.Value > best.Id.Value)) continue;
                best = a;
                bestD = d;
            }
            return best;
        }

        /// <summary>Why the survivor cannot pour water into dish <paramref name="dishId"/> now ("" if they can).</summary>
        public string DishProblem(EntityId dishId)
        {
            if (Player.Vitals.IsDead) return DeadReason;
            if (!World.Structures.TryGetValue(dishId, out Structure dish)) return "There is no dish there.";
            if (Vec3.DistanceXZ(dish.Position, Player.Position) > InteractRange) return "Walk up to the dish first.";
            return LivestockRules.DishProblem(Content, dish, Player.Inventory);
        }

        /// <summary>Pours water the survivor carries into a water dish set down for the animals.</summary>
        public OpResult FillWaterDish(EntityId dishId)
        {
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            if (!World.Structures.TryGetValue(dishId, out Structure dish)) return OpResult.Fail("missing", "There is no dish there.");
            if (Vec3.DistanceXZ(dish.Position, Player.Position) > InteractRange) return OpResult.Fail("too_far", "Walk up to the dish first.");
            OpResult r = LivestockRules.FillDish(Content, dish, Player.Inventory);
            if (r.Ok) World.MarkChanged();
            return r;
        }
    }
}
