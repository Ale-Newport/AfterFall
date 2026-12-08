using System;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Items;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>Towing (<see cref="TowRules"/>): hitching a car that will not drive behind another with a tow chain, pulling it, and letting it go.</summary>
    public sealed class TowingTests
    {
        private static VehicleState Place(GameSession s, string defId, Vec3 at, float yaw)
        {
            VehicleState v = VehicleService.Create(s.World, s.Content, s.Content.Vehicle(defId), at, yaw);
            s.World.AddVehicle(v);
            return v;
        }

        /// <summary>A pickup facing +Z, and a sedan with an empty tank parked behind it, its front <paramref name="gap"/> m from the pickup's back.</summary>
        private static void Pair(GameSession s, float gap, out VehicleState pickup, out VehicleState sedan)
        {
            Vec3 at = s.Player.Position + new Vec3(30f, 0f, 30f);
            pickup = Place(s, "pickup", at, 0f);
            float back = s.Content.Vehicle("pickup").SizeZ * 0.5f + gap + s.Content.Vehicle("sedan").SizeZ * 0.5f;
            sedan = Place(s, "sedan", at - new Vec3(0f, 0f, back), 0f);
            sedan.Fuel = 0f;
        }

        private static float Gap(GameSession s, VehicleState towed, VehicleState tower) =>
            TowRules.Gap(towed, s.Content.Vehicle(towed.DefId), tower, s.Content.Vehicle(tower.DefId));

        /// <summary>Drives <paramref name="v"/> forward by <paramref name="metres"/> in half-metre steps, turning <paramref name="turn"/> degrees over the way.</summary>
        private static void Drive(GameSession s, VehicleState v, float metres, float turn, float speed = 8f)
        {
            int steps = (int)Math.Ceiling(metres / 0.5f);
            for (int i = 0; i < steps; i++)
            {
                float yaw = v.Yaw + turn / steps;
                double a = yaw * Math.PI / 180.0;
                Vec3 p = v.Position + new Vec3((float)Math.Sin(a), 0f, (float)Math.Cos(a)) * (metres / steps);
                s.Vehicles.ReportDriving(v.Id, p, yaw, metres / steps, 0.6f, 0.05, speed);
                TowedStaysOnItsChain(s, v);
            }
        }

        private static void TowedStaysOnItsChain(GameSession s, VehicleState tower)
        {
            VehicleState towed = s.Vehicles.TowedBehind(tower);
            if (towed != null) Assert.LessOrEqual(Gap(s, towed, tower), TowRules.ChainLength + 1e-3f, "the chain never stretches");
        }

        [Test]
        public void ATowChain_HitchesACarBehindAnother_ThatPullsItRoundACorner_AndUnhitchesWithItsWear()
        {
            GameSession s = TestSupport.NewSession(5521);
            Inventory bag = s.Player.Inventory;
            bag.ClearAll();
            Pair(s, 2.5f, out VehicleState pickup, out VehicleState sedan);
            s.Player.Position = sedan.Position + new Vec3(1.8f, 0f, 0f);

            // Refused without a chain, and with nothing parked in front.
            OpResult none = s.Vehicles.Hitch(sedan.Id);
            Assert.AreEqual("no_chain", none.Code, none.Message);
            Assert.IsTrue(bag.TryAdd("heavy_chain", 1));
            Vec3 parked = pickup.Position;
            pickup.Position += new Vec3(0f, 0f, 6f);
            OpResult far = s.Vehicles.Hitch(sedan.Id);
            Assert.AreEqual("no_tower", far.Code, far.Message);
            pickup.Position = parked;

            // Hitched: the chain leaves the backpack worn once, and the sedan cannot be got into.
            ItemDefinition chain = s.Content.Items.Get("heavy_chain");
            OpResult hitched = s.Vehicles.Hitch(sedan.Id);
            Assert.IsTrue(hitched.Ok, hitched.Message);
            Assert.AreEqual(0, bag.Count("heavy_chain"));
            Assert.AreEqual(pickup.Id, sedan.TowedBy);
            Assert.AreEqual(sedan.Id, pickup.Towing);
            Assert.AreEqual("heavy_chain", sedan.TowChain);
            Assert.AreEqual(chain.MaxDurability - chain.Tool.WearPerUse, sedan.TowChainDurability);
            Assert.AreEqual("towed", s.Vehicles.Enter(sedan.Id).Code);
            StringAssert.Contains("tow chain", s.Vehicles.EnterProblem(sedan.Id));
            Assert.AreEqual("busy", s.Vehicles.Hitch(sedan.Id).Code, "a towed car is not hitched twice");

            // Pulled 20 m ahead, a quarter turn to the right and 15 m on: it follows on its chain and ends up facing the way the pickup went.
            pickup.EngineOn = true;
            float fuel = pickup.Fuel;
            Drive(s, pickup, 20f, 0f);
            Assert.AreEqual(TowRules.ChainLength, Gap(s, sedan, pickup), 0.01f, "the chain is taut behind the pickup");
            Assert.AreEqual(0f, sedan.Yaw, 0.5f, "pulled straight, it stays straight");
            Drive(s, pickup, 16f, 90f);
            Drive(s, pickup, 15f, 0f);
            Assert.AreEqual(90f, pickup.Yaw, 0.01f);
            Assert.AreEqual(90f, sedan.Yaw, 12f, "round the corner it turned after the pickup");
            Assert.Greater(sedan.OdometerMetres, 40.0, "its wheels turned the whole way");
            Assert.AreEqual(0f, sedan.Fuel, "its empty tank is still empty");
            float towing = fuel - pickup.Fuel;

            // Towing drinks more fuel: the same drive with nothing behind uses less.
            VehicleState lone = Place(s, "pickup", pickup.Position + new Vec3(0f, 0f, 40f), 0f);
            lone.EngineOn = true;
            lone.Fuel = fuel;
            Drive(s, lone, 20f, 0f);
            Drive(s, lone, 16f, 90f);
            Drive(s, lone, 15f, 0f);
            float alone = fuel - lone.Fuel;
            Assert.Greater(towing, alone * 1.3f, $"towing {towing:0.000} L, alone {alone:0.000} L");
            Assert.AreEqual(lone.OdometerMetres, pickup.OdometerMetres, 0.01, "the odometer counts the metres, not the fuel");

            // Saved and loaded, the tow holds, the pickup's side rebuilt from the sedan's.
            WorldState loaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(s.World, "tow", 0), TestSupport.Content, null);
            VehicleState sedan2 = loaded.Vehicles[sedan.Id], pickup2 = loaded.Vehicles[pickup.Id];
            Assert.AreEqual(pickup.Id, sedan2.TowedBy);
            Assert.AreEqual(sedan.Id, pickup2.Towing);
            Assert.AreEqual("heavy_chain", sedan2.TowChain);
            Assert.AreEqual(sedan.TowChainDurability, sedan2.TowChainDurability);
            Assert.AreEqual(sedan.Yaw, sedan2.Yaw, 1e-3f);

            // Unhitched from the pickup's side, the chain comes back with its wear and the sedan is free.
            s.Player.Position = pickup.Position + new Vec3(0f, 0f, 1.5f);
            OpResult unhitched = s.Vehicles.Unhitch(pickup.Id);
            Assert.IsTrue(unhitched.Ok, unhitched.Message);
            Assert.AreEqual(1, bag.Count("heavy_chain"));
            Assert.AreEqual(chain.MaxDurability - chain.Tool.WearPerUse, bag.GetSlot(Enumerable.Range(0, bag.SlotCount).First(i => bag.GetSlot(i).ItemId == "heavy_chain")).Durability);
            Assert.IsFalse(sedan.TowedBy.IsValid || pickup.Towing.IsValid);
            Vec3 left = sedan.Position;
            Drive(s, pickup, 10f, 0f);
            Assert.AreEqual(left, sedan.Position, "unhitched, it stays where it was left");
            s.Player.Position = sedan.Position + new Vec3(1.8f, 0f, 0f);
            Assert.AreEqual("", s.Vehicles.EnterProblem(sedan.Id));
        }

        [Test]
        public void AChainIsRefusedForARunningCarOrAThirdVehicle_AWornOneSnaps_AndATowIsLetGoWhenItsTowerIsGone()
        {
            GameSession s = TestSupport.NewSession(5522);
            Inventory bag = s.Player.Inventory;
            bag.ClearAll();
            Pair(s, 2f, out VehicleState pickup, out VehicleState sedan);
            s.Player.Position = sedan.Position + new Vec3(1.8f, 0f, 0f);
            ItemDefinition hook = s.Content.Items.Get("heavy_chain_hook");
            Assert.IsTrue(hook.Tool.Can(TowRules.Action) && s.Content.Items.Get("large_hook").Tool.Can(TowRules.Action));

            // A running engine is switched off first; a chain worn through snaps and is lost.
            sedan.EngineOn = true;
            Assert.IsTrue(bag.TryAdd("heavy_chain_hook", 1, 1));
            Assert.AreEqual("running", s.Vehicles.Hitch(sedan.Id).Code);
            sedan.EngineOn = false;
            OpResult snapped = s.Vehicles.Hitch(sedan.Id);
            Assert.AreEqual("snapped", snapped.Code, snapped.Message);
            Assert.AreEqual(0, bag.Count("heavy_chain_hook"));
            Assert.IsFalse(sedan.TowedBy.IsValid);

            // Hitched with a sound hook; a third vehicle cannot join the tow, from either end.
            Assert.IsTrue(bag.TryAdd("heavy_chain_hook", 2));
            Assert.IsTrue(s.Vehicles.Hitch(sedan.Id).Ok);
            VehicleDefinition sedanDef = s.Content.Vehicle("sedan");
            VehicleState third = Place(s, "atv", sedan.Position - new Vec3(0f, 0f, sedanDef.SizeZ * 0.5f + 2f + s.Content.Vehicle("atv").SizeZ * 0.5f), 0f);
            s.Player.Position = third.Position + new Vec3(1.5f, 0f, 0f);
            OpResult train = s.Vehicles.Hitch(third.Id);
            Assert.AreEqual("busy", train.Code, train.Message);
            s.Creative.EnableDeveloperTools();
            Assert.AreEqual("towed", s.Creative.MoveVehicle(sedan.Id, sedan.Position + new Vec3(5f, 0f, 0f), 0f).Code, "a car in a tow is not moved from the panel");

            // A tow to a vehicle no longer in the save is let go, its chain put in the towed car's trunk.
            s.World.Vehicles.Remove(pickup.Id);
            WorldState loaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(s.World, "tow", 0), TestSupport.Content, null);
            VehicleState sedan2 = loaded.Vehicles[sedan.Id];
            Assert.IsFalse(sedan2.TowedBy.IsValid);
            Assert.AreEqual("", sedan2.TowChain);
            Assert.AreEqual(1, sedan2.Storage.Count("heavy_chain_hook"));
        }
    }
}
