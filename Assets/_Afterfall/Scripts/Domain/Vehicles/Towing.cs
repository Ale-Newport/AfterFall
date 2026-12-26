using System;
using Afterfall.Core;
using Afterfall.Domain.Items;

namespace Afterfall.Domain.Vehicles
{
    /// <summary>
    /// Towing a vehicle that will not drive. A tow chain (an item with the <see cref="Action"/> tool action: a heavy chain, a
    /// chain with a hook, a large hook) hitches a vehicle's front to the back of another parked within
    /// <see cref="HitchReach"/>. As the tower drives, the towed vehicle is pulled after it at the chain's length and turns
    /// after it like a trailer (<see cref="Follow"/>). Each vehicle has a weight it can pull; towing burns its fuel faster and
    /// caps its speed, the more the nearer it is to that. The towed vehicle cannot be got into until it is unhitched, and the chain then comes back with its wear.
    /// </summary>
    public static class TowRules
    {
        /// <summary>The tool action of a tow chain.</summary>
        public const string Action = "tow";

        /// <summary>Metres of chain between the tower's back and the towed vehicle's front.</summary>
        public const float ChainLength = 3f;

        /// <summary>How close the tower's back must be to the towed vehicle's front to hitch them (m).</summary>
        public const float HitchReach = 4.5f;

        /// <summary>What it tows as a share of the most it can (<see cref="VehicleDefinition.TowMass"/>).</summary>
        public static float Load(VehicleDefinition tower, VehicleDefinition towed) => Math.Max(0f, Math.Min(1f, towed.Mass / Math.Max(1f, tower.TowMass)));

        /// <summary>The tower burns this many times its fuel while it tows: 1.6 for a pickup with a sedan behind it.</summary>
        public static float FuelFactor(VehicleDefinition tower, VehicleDefinition towed) => 1f + 1.33f * Load(tower, towed);

        /// <summary>The tower's top speed while it tows (km/h, in fives): above it the engine gives no more. A pickup with a sedan does 50.</summary>
        public static float MaxKmh(VehicleDefinition tower, VehicleDefinition towed) => 5f * (float)Math.Round((60f - 22f * Load(tower, towed)) / 5f);

        /// <summary>The middle of the vehicle's front, on its centre's height.</summary>
        public static Vec3 Front(VehicleState v, VehicleDefinition def) => VehicleRules.Local(v, 0f, 0f, def.SizeZ * 0.5f);

        /// <summary>The middle of the vehicle's back, where a chain is hitched to tow.</summary>
        public static Vec3 Back(VehicleState v, VehicleDefinition def) => VehicleRules.Local(v, 0f, 0f, -def.SizeZ * 0.5f);

        /// <summary>Metres along the ground from the tower's back to the towed vehicle's front.</summary>
        public static float Gap(VehicleState towed, VehicleDefinition towedDef, VehicleState tower, VehicleDefinition towerDef) =>
            Vec3.DistanceXZ(Back(tower, towerDef), Front(towed, towedDef));

        /// <summary>Why <paramref name="v"/> cannot take part in a new tow ("" if it can).</summary>
        public static string Busy(VehicleState v)
        {
            if (v.TowedBy.IsValid) return "It is already on a tow chain.";
            if (v.Towing.IsValid) return "It is already towing a vehicle.";
            return "";
        }

        /// <summary>
        /// Hitches <paramref name="towed"/> behind <paramref name="tower"/> with the first tow chain in <paramref name="inv"/>:
        /// the chain leaves the backpack, worn once, and stays on the hitch.
        /// </summary>
        public static OpResult Hitch(VehicleState towed, VehicleDefinition towedDef, VehicleState tower, VehicleDefinition towerDef, Inventory inv)
        {
            string busy = Busy(towed);
            if (busy.Length > 0) return OpResult.Fail("busy", busy);
            if (towed.EngineOn) return OpResult.Fail("running", "Switch its engine off first.");
            if (tower == null || towerDef == null)
                return OpResult.Fail("no_tower", $"Park a vehicle with its back within {HitchReach:0.#} m of this one's front to tow it.");
            if (Busy(tower).Length > 0) return OpResult.Fail("busy", $"The {towerDef.Name} is already in a tow.");
            float gap = Gap(towed, towedDef, tower, towerDef);
            if (gap > HitchReach) return OpResult.Fail("too_far", $"The {towerDef.Name}'s back is {gap:0.#} m from this one's front: a chain reaches {HitchReach:0.#} m.");
            if (towedDef.Mass > towerDef.TowMass)
                return OpResult.Fail("too_heavy", $"The {towerDef.Name.ToLowerInvariant()} pulls {towerDef.TowMass:0} kg at most, and this weighs {towedDef.Mass:0} kg.");
            ToolRef chain = ToolActions.Find(Action, new[] { inv });
            if (!chain.Found) return OpResult.Fail("no_chain", "You need a tow chain: a heavy chain, a chain with a hook or a large hook.");
            ItemDefinition def = inv.Catalog.Get(chain.ItemId);
            ItemStack taken = inv.TakeFromSlot(chain.Slot, 1);
            if (taken.IsEmpty) return OpResult.Fail("reserved", $"The {def.Name} is set aside.");
            int durability = taken.Durability;
            if (def.HasDurability)
            {
                durability -= Math.Max(1, def.Tool?.WearPerUse ?? 1);
                if (durability <= 0) return OpResult.Fail("snapped", $"The {def.Name} is worn through and snaps as you pull it tight.");
            }
            towed.TowedBy = tower.Id;
            towed.TowChain = taken.ItemId;
            towed.TowChainDurability = durability;
            tower.Towing = towed.Id;
            return OpResult.Success($"You hitch the {towedDef.Name.ToLowerInvariant()} behind the {towerDef.Name.ToLowerInvariant()} with the {def.Name}: drive it and the {towedDef.Name.ToLowerInvariant()} follows.");
        }

        /// <summary>Unhitches <paramref name="towed"/> from its tower (null if it is gone) and gives the chain back to <paramref name="inv"/>.</summary>
        public static OpResult Unhitch(VehicleState towed, VehicleState tower, Inventory inv)
        {
            if (!towed.TowedBy.IsValid) return OpResult.Fail("none", "It is not on a tow chain.");
            string chain = towed.TowChain ?? "";
            if (chain.Length > 0 && !inv.TryAdd(chain, 1, towed.TowChainDurability > 0 ? towed.TowChainDurability : -1))
                return OpResult.Fail("full", $"No room in your backpack for the {inv.Catalog.NameOf(chain)}.");
            towed.TowedBy = EntityId.None;
            towed.TowChain = "";
            towed.TowChainDurability = 0;
            if (tower != null && tower.Towing == towed.Id) tower.Towing = EntityId.None;
            return OpResult.Success(chain.Length > 0 ? $"You unhitch the {inv.Catalog.NameOf(chain)} and coil it into your backpack." : "You unhitch the tow.");
        }

        /// <summary>
        /// Pulls a towed vehicle after its tower once the chain is taut: its front comes to the chain's length from the tower's
        /// back and it turns about its own back toward the pull, as a trailer does. The distance runs up its odometer. True if it moved.
        /// </summary>
        public static bool Follow(VehicleState towed, VehicleDefinition towedDef, VehicleState tower, VehicleDefinition towerDef)
        {
            Vec3 hitch = Back(tower, towerDef);
            Vec3 front = Front(towed, towedDef);
            float dx = front.X - hitch.X, dz = front.Z - hitch.Z;
            float gap = (float)Math.Sqrt(dx * dx + dz * dz);
            if (gap <= ChainLength || gap < 1e-4f) return false;
            // The front is pulled straight toward the hitch until the chain is its length again.
            float k = ChainLength / gap;
            float fx = hitch.X + dx * k, fz = hitch.Z + dz * k;
            // The back stays where it is and the body swings round to point at the new front.
            float half = towedDef.SizeZ * 0.5f;
            Vec3 back = Back(towed, towedDef);
            float hx = fx - back.X, hz = fz - back.Z;
            float len = (float)Math.Sqrt(hx * hx + hz * hz);
            if (len < 1e-4f) return false;
            hx /= len;
            hz /= len;
            Vec3 before = towed.Position;
            towed.Position = new Vec3(fx - hx * half, towed.Position.Y, fz - hz * half);
            towed.Yaw = (float)(Math.Atan2(hx, hz) * 180.0 / Math.PI);
            towed.OdometerMetres += Vec3.DistanceXZ(before, towed.Position);
            return true;
        }
    }
}
