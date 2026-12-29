using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.Items;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using Newtonsoft.Json;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>
    /// The survivor's gear (docs/items/ITEM_SYSTEM.md): firearms loaded from rounds and magazines, fired with noise,
    /// jams and wear, accessories; hand-held lights that drain and let the infected see; and fires lit with a flame.
    /// </summary>
    public class GearTests
    {
        private static GameSession Session()
        {
            GameSession s = TestSupport.NewSession(4242);
            s.Threats.SpawningEnabled = false;
            foreach (ZombieState z in s.World.Zombies.Values.ToList()) s.World.Zombies.Remove(z.Id);
            s.Player.Inventory.ClearAll();
            s.Weather.ForceFront(WeatherKind.Clear, 48, true);
            return s;
        }

        private static int Add(GameSession s, string id, int qty = 1)
        {
            ItemDefinition def = s.Content.Items.Get(id);
            Assert.IsTrue(s.Player.Inventory.TryAdd(id, qty, -1, NewItems.StateOf(def)), "could not add " + id);
            return SlotOf(s, id);
        }

        private static int SlotOf(GameSession s, string id)
        {
            Inventory inv = s.Player.Inventory;
            for (int i = 0; i < inv.SlotCount; i++)
                if (inv.GetSlot(i).ItemId == id) return i;
            return -1;
        }

        private static int RoundsCarried(GameSession s, string ammo, string magazine)
        {
            Inventory inv = s.Player.Inventory;
            int n = inv.Count(ammo);
            for (int i = 0; i < inv.SlotCount; i++)
            {
                ItemStack st = inv.GetSlot(i);
                if (st.IsEmpty) continue;
                if (st.ItemId == magazine) n += FirearmRules.Rounds(st);
                ItemDefinition def = s.Content.Items.Get(st.ItemId);
                if (def.Firearm != null && def.Firearm.Ammo == ammo) n += FirearmRules.Rounds(st);
            }
            return n;
        }

        // ------------------------------------------------------------------ firearms

        [Test]
        public void Pistol_LoadsAMagazine_FiresARoundThatIsHeard_AndUnloadsWithoutLosingRounds()
        {
            GameSession s = Session();
            int gun = Add(s, "pistol");
            Add(s, "pistol_magazine");
            Add(s, "9mm_rounds", 20);
            Assert.IsTrue(s.UseItem(gun).Ok);
            Assert.AreEqual(s.Content.Items.Get("pistol"), s.HeldFirearm);
            Assert.IsFalse(s.HeldFirearmLoaded);
            Assert.AreEqual("empty", s.Fire(null).Code, "an empty pistol clicks");

            s.Player.NextActionTime = 0;
            OpResult r = s.Reload();
            Assert.IsTrue(r.Ok, r.Message);
            ItemStack st = s.Player.Inventory.GetSlot(gun);
            Assert.AreEqual("pistol_magazine", FirearmRules.InsertedMagazine(st));
            Assert.AreEqual(15, FirearmRules.Rounds(st));
            Assert.AreEqual(5, s.Player.Inventory.Count("9mm_rounds"));
            Assert.AreEqual(0, s.Player.Inventory.Count("pistol_magazine"), "the magazine is in the pistol");
            Assert.IsTrue(s.HeldFirearmLoaded);

            Vec3 me = s.Player.Position;
            ZombieState near = s.Zombies.Spawn(s.World.Layout.Ground(me.X + 5f, me.Z), "wanderer", s.Rng);
            ZombieState far = s.Zombies.Spawn(s.World.Layout.Ground(me.X - 30f, me.Z), "wanderer", s.Rng);
            near.Health = 10000f;
            far.Yaw = 180f;
            var shots = new List<ShotFired>();
            s.Events.Subscribe<ShotFired>(e => shots.Add(e));
            s.Zombies.Noise.Expire(double.MaxValue);
            s.Player.NextActionTime = 0;
            r = s.Fire(new[] { near.Id });
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(14, FirearmRules.Rounds(s.Player.Inventory.GetSlot(gun)), "one round used");
            Assert.AreEqual(1, shots.Count);
            float noise = s.HeldShotStats.Noise;
            Assert.IsTrue(s.Zombies.Noise.Events.Any(e => e.Source == "gunshot" && e.Radius >= noise - 0.01f), "the shot is heard");
            Assert.Greater(noise, 30f, "a pistol is heard from 30 m");
            Assert.Less(s.Player.Inventory.GetSlot(gun).Durability, s.Content.Items.Get("pistol").MaxDurability, "firing wears it");
            s.Zombies.Tick(0.1);
            Assert.AreNotEqual(ZombieMode.Idle, far.Mode, "an infected 30 m away, looking away, comes to see");
            Assert.AreNotEqual(ZombieMode.Wander, far.Mode);

            Assert.AreEqual("busy", s.Fire(new[] { near.Id }).Code, "the next shot waits for the cooldown");
            int before = RoundsCarried(s, "9mm_rounds", "pistol_magazine");
            r = s.Unload(gun);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(0, FirearmRules.Rounds(s.Player.Inventory.GetSlot(gun)));
            Assert.IsNull(FirearmRules.InsertedMagazine(s.Player.Inventory.GetSlot(gun)));
            Assert.AreEqual(14, FirearmRules.Rounds(s.Player.Inventory.GetSlot(SlotOf(s, "pistol_magazine"))), "the magazine comes out with its rounds");
            Assert.AreEqual(before, RoundsCarried(s, "9mm_rounds", "pistol_magazine"));
        }

        [Test]
        public void Revolver_LoadsLooseRoundsUpToItsCapacity_AndRefusesWhenFull()
        {
            GameSession s = Session();
            int gun = Add(s, "revolver");
            Add(s, "357_rounds", 10);
            OpResult r = s.Reload(gun);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(6, FirearmRules.Rounds(s.Player.Inventory.GetSlot(gun)));
            Assert.AreEqual(4, s.Player.Inventory.Count("357_rounds"));
            s.Player.NextActionTime = 0;
            Assert.AreEqual("full", s.Reload(gun).Code);
            Assert.AreEqual("no_magazine", FirearmRules.Reload(s.Player.Inventory, Add(s, "pistol"), s.Content.Items).Code, "a pistol needs its magazine");
            Assert.AreEqual("not_firearm", FirearmRules.Reload(s.Player.Inventory, SlotOf(s, "357_rounds"), s.Content.Items).Code);

            r = s.Unload(gun);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(10, s.Player.Inventory.Count("357_rounds"), "every round comes back loose");
        }

        [Test]
        public void Reloading_SwapsInTheFullestMagazine_AndTopsUpFromLooseRounds()
        {
            GameSession s = Session();
            ItemCatalog items = s.Content.Items;
            Inventory inv = s.Player.Inventory;
            int gun = Add(s, "pistol");
            inv.SetSlotRaw(gun, inv.GetSlot(gun).WithState(ItemState.Default.WithMagazine("pistol_magazine", 3)));
            int mag = Add(s, "pistol_magazine");
            inv.SetSlotRaw(mag, inv.GetSlot(mag).WithState((inv.GetSlot(mag).State ?? ItemState.Default).WithRounds(12)));

            OpResult r = FirearmRules.Reload(inv, gun, items);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(12, FirearmRules.Rounds(inv.GetSlot(gun)), "the fuller magazine goes in");
            Assert.AreEqual(3, FirearmRules.Rounds(inv.GetSlot(SlotOf(s, "pistol_magazine"))), "the old one comes out with its rounds");

            inv.TryAdd("9mm_rounds", 2);
            r = FirearmRules.Reload(inv, gun, items);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(14, FirearmRules.Rounds(inv.GetSlot(gun)), "with no fuller magazine the one inside is topped up");
            Assert.AreEqual(0, inv.Count("9mm_rounds"));
            Assert.AreEqual("no_ammo", FirearmRules.Reload(inv, gun, items).Code);
        }

        [Test]
        public void WornFirearms_JamMoreOften_AndReloadingClearsAJam()
        {
            GameSession s = Session();
            ItemDefinition pistol = s.Content.Items.Get("pistol");
            Inventory inv = s.Player.Inventory;
            int gun = Add(s, "pistol");
            ItemStack fresh = inv.GetSlot(gun);
            var worn = new ItemStack(fresh.ItemId, 1, pistol.MaxDurability / 10, fresh.Tag, fresh.State);
            Assert.AreEqual(pistol.Firearm.JamChance, FirearmRules.JamChance(pistol, fresh), 1e-4);
            Assert.Greater(FirearmRules.JamChance(pistol, worn), pistol.Firearm.JamChance + 0.15f, "a worn-out pistol jams often");

            inv.SetSlotRaw(gun, worn.WithState(ItemState.Default.WithMagazine("pistol_magazine", 15)));
            var rng = new DeterministicRandom(7);
            int jams = 0;
            for (int i = 0; i < 200; i++)
            {
                ShotOutcome o = FirearmRules.Shoot(inv, gun, s.Content.Items, rng);
                if (o == ShotOutcome.Jammed)
                {
                    jams++;
                    Assert.AreEqual(ShotOutcome.Jammed, FirearmRules.Shoot(inv, gun, s.Content.Items, rng), "a jammed gun stays jammed");
                    OpResult cleared = FirearmRules.Reload(inv, gun, s.Content.Items);
                    Assert.IsTrue(cleared.Ok && cleared.Message.Contains("jam"), cleared.Message);
                }
                if (FirearmRules.Rounds(inv.GetSlot(gun)) == 0) inv.SetSlotRaw(gun, inv.GetSlot(gun).WithState(inv.GetSlot(gun).State.WithRounds(15)));
            }
            Assert.Greater(jams, 20, "a worn pistol jammed " + jams + " times in 200");
        }

        [Test]
        public void Shotgun_FiresPellets_AndHitsGetWorseWithDistance()
        {
            GameSession s = Session();
            ItemDefinition shotgun = s.Content.Items.Get("shotgun");
            ShotStats st = FirearmRules.Stats(shotgun, new ItemStack("shotgun", 1, shotgun.MaxDurability), s.Content.Items);
            Assert.Greater(st.Pellets, 1);
            Assert.Greater(FirearmRules.HitChance(st, 3f), FirearmRules.HitChance(st, st.Range * 1.8f));
            Assert.AreEqual(st.Damage * 0.6f, FirearmRules.DamageAt(st, st.Range * 1.5f), 1e-3, "beyond its range a shot does less");

            int gun = Add(s, "shotgun");
            Add(s, "shotgun_shells", 10);
            Assert.IsTrue(s.UseItem(gun).Ok);
            Assert.IsTrue(s.Reload().Ok);
            Vec3 me = s.Player.Position;
            var targets = new List<EntityId>();
            for (int i = 0; i < st.Pellets + 2; i++)
            {
                ZombieState z = s.Zombies.Spawn(s.World.Layout.Ground(me.X + 3f + i * 0.4f, me.Z), "wanderer", s.Rng);
                z.Health = 10000f;
                targets.Add(z.Id);
            }
            var perShot = new List<int>();
            s.Events.Subscribe<ShotFired>(e => perShot.Add(e.Hits));
            for (int i = 0; i < 3; i++)
            {
                s.Player.NextActionTime = 0;
                OpResult r = s.Fire(targets);
                if (r.Code == "jammed") s.Reload();
            }
            Assert.Greater(perShot.Sum(), perShot.Count, "close up, one shell hits more than one");
            Assert.IsTrue(perShot.All(h => h <= st.Pellets), "never more hits than pellets");
            for (int i = st.Pellets; i < targets.Count; i++)
                Assert.AreEqual(10000f, s.World.Zombies[targets[i]].Health, "the pellets go to the nearest " + st.Pellets);
        }

        [Test]
        public void Accessories_FitOnlyWhereTheyBelong_OnePerSlot_AndChangeTheShot()
        {
            GameSession s = Session();
            ItemCatalog items = s.Content.Items;
            Inventory inv = s.Player.Inventory;
            int gun = Add(s, "pistol");
            int dot = Add(s, "red_dot");
            ShotStats before = FirearmRules.Stats(items.Get("pistol"), inv.GetSlot(gun), items);
            OpResult r = s.Attach(gun, dot);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(before.Accuracy + 0.1f, FirearmRules.Stats(items.Get("pistol"), inv.GetSlot(gun), items).Accuracy, 1e-4);

            Assert.AreEqual("slot_taken", s.Attach(gun, Add(s, "tritium_sights")).Code, "one optic at a time");
            Assert.AreEqual("does_not_fit", s.Attach(gun, Add(s, "x4_scope")).Code, "rifle scopes do not fit a pistol");
            Assert.AreEqual("does_not_fit", s.Attach(gun, Add(s, "ammo_straps")).Code, "a pistol has no sling");

            int light = Add(s, "gun_light");
            Assert.IsTrue(s.Attach(gun, light).Ok);
            s.Player.SelectedHotbar = gun;
            Assert.AreEqual(12f, s.LightRadius, 1e-3, "a weapon light lights the way while the gun is held");
            Assert.AreEqual(gun, s.LightSlot);

            r = s.Detach(gun, 0);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(1, inv.Count("red_dot"));
            Assert.AreEqual(1, FirearmRules.Parts(inv.GetSlot(gun)).Count);
        }

        [Test]
        public void FirearmState_SurvivesASave_AndOlderSavesLoad()
        {
            GameSession s = Session();
            Inventory inv = s.Player.Inventory;
            int gun = Add(s, "pistol");
            ItemStack st = inv.GetSlot(gun);
            inv.SetSlotRaw(gun, st.WithState(ItemState.Default.WithMagazine("pistol_magazine", 9).WithJammed(true).WithParts(new[] { "red_dot", "laser" })));
            int lamp = Add(s, "flashlight_crafted");
            inv.SetSlotRaw(lamp, inv.GetSlot(lamp).WithState((inv.GetSlot(lamp).State ?? ItemState.Default).WithOn(true).WithSpent(0.25f)));
            int mag = Add(s, "rifle_magazine");
            inv.SetSlotRaw(mag, inv.GetSlot(mag).WithState((inv.GetSlot(mag).State ?? ItemState.Default).WithRounds(17)));

            string text = SaveSerializer.Serialize(s.World, "gear", 0);
            var warnings = new List<string>();
            WorldState back = SaveSerializer.Deserialize(text, s.Content, warnings);
            Assert.IsEmpty(warnings);
            Inventory loaded = back.Player.Inventory;
            foreach (int slot in new[] { gun, lamp, mag })
                Assert.AreEqual(ItemState.StackKey(inv.GetSlot(slot).State), ItemState.StackKey(loaded.GetSlot(slot).State), "slot " + slot);
            Assert.AreEqual(9, FirearmRules.Rounds(loaded.GetSlot(gun)));
            Assert.IsTrue(FirearmRules.IsJammed(loaded.GetSlot(gun)));
            CollectionAssert.AreEqual(new[] { "red_dot", "laser" }, FirearmRules.Parts(loaded.GetSlot(gun)));
            Assert.IsTrue(LightRules.IsOn(loaded.GetSlot(lamp)));
            Assert.AreEqual(0.25f, LightRules.Spent(loaded.GetSlot(lamp)), 1e-3);

            const string old = "{\"Id\":5,\"Label\":\"Old\",\"Slots\":3,\"MaxWeight\":0,\"Items\":[{\"Index\":0,\"ItemId\":\"pistol\",\"Quantity\":1,\"Durability\":200}," +
                               "{\"Index\":1,\"ItemId\":\"revolver\",\"Quantity\":1,\"Durability\":200,\"State\":{\"Rounds\":4,\"Magazine\":\"drum_of_doom\",\"Parts\":[\"red_dot\",\"warp_core\"]}}]}";
            Inventory oldInv = WorldStateMapper.FromDto(JsonConvert.DeserializeObject<InventoryDto>(old, JsonDefaults.Create(false)), s.Content, null, warnings);
            Assert.IsNull(oldInv.GetSlot(0).State, "a firearm from before had no state and loads empty");
            Assert.IsNull(FirearmRules.InsertedMagazine(oldInv.GetSlot(1)), "an unknown magazine is dropped");
            CollectionAssert.AreEqual(new[] { "red_dot" }, FirearmRules.Parts(oldInv.GetSlot(1)), "an unknown accessory is dropped");
            Assert.AreEqual(2, warnings.Count);
        }

        // ------------------------------------------------------------------ lights

        [Test]
        public void Flashlight_DrainsWhileOn_DiesWhenFlat_AndFreshBatteriesBringItBack()
        {
            GameSession s = Session();
            Inventory inv = s.Player.Inventory;
            int lamp = Add(s, "flashlight_crafted");
            ItemDefinition def = s.Content.Items.Get("flashlight_crafted");
            Assert.AreEqual(0f, s.LightRadius);
            OpResult r = s.ToggleCarriedLight();
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(def.Light.Radius, s.LightRadius, 1e-3);

            TestSupport.Run(s, s.World.Clock.SecondsPerGameHour, 0.25);
            Assert.AreEqual(1f / def.Light.Hours, LightRules.Spent(inv.GetSlot(lamp)), 0.02f, "an hour on uses an hour of battery");

            var notes = new List<string>();
            LightRules.Tick(inv, s.Content.Items, def.Light.Hours, notes);
            Assert.IsFalse(LightRules.IsOn(inv.GetSlot(lamp)), "flat batteries switch it off");
            Assert.AreEqual(1, notes.Count);
            Assert.AreEqual(0f, s.LightRadius);
            Assert.AreEqual("spent", s.ToggleLight(lamp).Code);
            Assert.AreEqual("no_refill", s.Refill(lamp).Code);
            Add(s, "battery_box");
            Assert.IsTrue(s.Refill(lamp).Ok);
            Assert.IsTrue(s.ToggleLight(lamp).Ok, "it works again with fresh batteries");
            Assert.IsTrue(s.ToggleCarriedLight().Ok);
            Assert.IsFalse(LightRules.IsOn(inv.GetSlot(lamp)), "the light key switches it off again");
        }

        [Test]
        public void ALightLeftOn_IsPutDownInAVehicle_AndLightsAgainOnGettingOut()
        {
            GameSession s = Session();
            int lamp = Add(s, "hand_torch");
            Assert.IsTrue(s.ToggleCarriedLight().Ok);
            float reach = s.LightRadius;
            Assert.Greater(reach, 0f);
            VehicleState quad = s.World.Vehicles.Values.Single(v => v.SeedKey == "vehicle:dawson_atv");
            s.Player.Position = quad.Position + new Vec3(1.8f, 0f, 0f);
            OpResult seated = s.Vehicles.Enter(quad.Id);
            Assert.IsTrue(seated.Ok, seated.Message);
            Assert.AreEqual(0f, s.LightRadius, "nothing shines over the wheel, and nobody is seen by it");
            Assert.IsTrue(LightRules.IsOn(s.Player.Inventory.GetSlot(lamp)), "it stays switched on");
            Assert.IsTrue(s.Vehicles.Exit().Ok);
            Assert.AreEqual(reach, s.LightRadius, 1e-3, "on foot it lights the way again");
        }

        [Test]
        public void Candle_NeedsAFlame_UsesAMatch_AndBurnsAway()
        {
            GameSession s = Session();
            Inventory inv = s.Player.Inventory;
            int candle = Add(s, "candle");
            Assert.AreEqual("no_flame", s.ToggleLight(candle).Code);
            int matches = Add(s, "matchbox");
            ItemDefinition box = s.Content.Items.Get("matchbox");
            OpResult r = default;
            for (int i = 0; i < 10 && !LightRules.IsOn(inv.GetSlot(candle)); i++) r = s.ToggleLight(candle);
            Assert.IsTrue(LightRules.IsOn(inv.GetSlot(candle)), r.Message);
            Assert.Less(FireStartRules.UsesLeft(box, inv.GetSlot(matches)), box.FireStarter.Uses, "each try uses a match");

            int usesBefore = FireStartRules.UsesLeft(box, inv.GetSlot(matches));
            Assert.AreEqual(candle, FireStartRules.FindFlame(inv, s.Content.Items, candle), "a burning candle is a flame");
            Assert.AreEqual(matches, FireStartRules.FindFlame(inv, s.Content.Items), "matches are preferred to blowing on a candle");
            Assert.IsTrue(FireStartRules.Strike(inv, candle, s.Content.Items, s.Rng, 0f, out _), "lighting from a candle always works");
            Assert.AreEqual(usesBefore, FireStartRules.UsesLeft(box, inv.GetSlot(matches)));

            var notes = new List<string>();
            LightRules.Tick(inv, s.Content.Items, s.Content.Items.Get("candle").Light.Hours + 0.1, notes);
            Assert.AreEqual(0, inv.Count("candle"), "a candle burns away");
            StringAssert.Contains("burned away", notes[0]);
        }

        [Test]
        public void ACarriedLight_LetsTheInfectedSeeYouAtNight()
        {
            GameSession s = Session();
            s.World.Clock.Advance((1.0 - s.World.Clock.TimeOfDay01) * s.World.Clock.DayLengthSeconds);
            Assert.Less(s.World.Clock.Daylight01, 0.2f, "midnight");
            ZombieArchetype a = s.Content.Archetype("wanderer");
            float sight = a.SightRange * WeatherReadout.Of(s.World).SightFactor;
            float d = sight * 0.75f;
            Assert.Greater(d, a.ProximitySense);
            Vec3 me = s.Player.Position;
            ZombieState z = s.Zombies.Spawn(s.World.Layout.Ground(me.X, me.Z + d), "wanderer", s.Rng);
            z.Position = new Vec3(me.X, me.Y, me.Z + d);
            z.Yaw = 180f;
            s.Zombies.Tick(0.1);
            Assert.AreNotEqual(ZombieMode.Chase, z.Mode, "in the dark it does not see the survivor at " + d.ToString("0") + " m");

            Add(s, "flashlight_crafted");
            Assert.IsTrue(s.ToggleCarriedLight().Ok);
            z.Position = new Vec3(me.X, me.Y, me.Z + d);
            z.Yaw = 180f;
            s.Zombies.Tick(0.1);
            Assert.AreEqual(ZombieMode.Chase, z.Mode, "with a torch on, it does");
        }

        // ------------------------------------------------------------------ fire

        private static Structure LaidFire(GameSession s)
        {
            Vec3 p = s.Player.Position;
            OpResult placed = s.Construction.PlaceBlueprint("campfire", new Vec3(p.X + 2f, p.Y, p.Z), 0f, new PlacementProbe { Distance = 2f }, null, out Structure fire);
            Assert.IsTrue(placed.Ok, placed.Message);
            s.Construction.Complete(fire);
            return fire;
        }

        [Test]
        public void ANewCampfire_IsLaidUnlit_AndMatchesLightIt()
        {
            GameSession s = Session();
            Structure fire = LaidFire(s);
            Assert.IsFalse(fire.Enabled, "a new fire is laid, not lit");
            Assert.AreEqual("no_fuel", s.LightFire(fire.Id).Code);
            fire.Heater.Fuel.TryAdd("wood", 2);
            Assert.AreEqual("no_flame", s.LightFire(fire.Id).Code);
            Assert.AreEqual("no_flame", s.ToggleEnabled(fire.Id).Code, "switching a fire on means lighting it");
            Assert.AreSame(fire, s.UnlitFireNear(s.Player.Position));

            int matches = Add(s, "matches");
            ItemDefinition def = s.Content.Items.Get("matches");
            OpResult r = default;
            for (int i = 0; i < 10 && !fire.Enabled; i++)
            {
                s.Player.NextActionTime = 0;
                r = s.ToggleEnabled(fire.Id);
            }
            Assert.IsTrue(fire.Enabled, r.Message);
            Assert.Less(FireStartRules.UsesLeft(def, s.Player.Inventory.GetSlot(matches)), def.FireStarter.Uses);
            TestSupport.Run(s, 2, 0.25);
            Assert.IsTrue(fire.Heater.Lit, "it burns");
            Assert.AreNotSame(fire, s.UnlitFireNear(s.Player.Position), "a burning fire needs no lighting");
            s.Player.NextActionTime = 0;
            Assert.AreEqual("lit", s.LightFire(fire.Id).Code);
            Assert.IsTrue(s.ToggleEnabled(fire.Id).Ok);
            Assert.IsFalse(fire.Enabled, "putting it out needs nothing");

            s.Player.Position = s.Player.Position + new Vec3(20f, 0f, 0f);
            s.Player.NextActionTime = 0;
            Assert.AreEqual("too_far", s.LightFire(fire.Id).Code, "a fire is lit by hand, not from afar");
        }

        [Test]
        public void ABurntOutFire_GoesCold_AndMustBeRelit()
        {
            GameSession s = Session();
            Structure fire = LaidFire(s);
            fire.Heater.Fuel.TryAdd("wood", 1);
            fire.Enabled = true;
            TestSupport.Run(s, 1, 0.25);
            Assert.IsTrue(fire.Heater.Lit);
            TestSupport.Run(s, 200, 0.25);
            Assert.IsFalse(fire.Heater.Lit);
            Assert.IsFalse(fire.Enabled, "a fire that burnt out is cold");
            StringAssert.Contains("add logs or charcoal, then light it", fire.Heater.Status);
            fire.Heater.Fuel.TryAdd("wood", 1);
            TestSupport.Run(s, 5, 0.25);
            Assert.IsFalse(fire.Heater.Lit, "new wood does not light itself");
            Add(s, "lighter");
            OpResult r = default;
            for (int i = 0; i < 10 && !fire.Enabled; i++)
            {
                s.Player.NextActionTime = 0;
                r = s.LightFire(fire.Id);
            }
            Assert.IsTrue(fire.Enabled, r.Message);
            TestSupport.Run(s, 2, 0.25);
            Assert.IsTrue(fire.Heater.Lit);
        }

        [Test]
        public void RainBlowsOutMoreFlames_AndAnEmptyBoxIsThrownAway_WhileALighterIsRefilled()
        {
            ContentDatabase db = TestSupport.Content;
            Inventory inv = TestSupport.NewInventory(4);
            var rng = new DeterministicRandom(11);
            int dry = 0, wet = 0;
            for (int i = 0; i < 400; i++)
            {
                inv.ClearAll();
                inv.TryAdd("lighter", 1, -1, NewItems.StateOf(db.Items.Get("lighter")));
                if (FireStartRules.Strike(inv, 0, db.Items, rng, 0f, out _)) dry++;
                if (FireStartRules.Strike(inv, 0, db.Items, rng, 1f, out string msg)) wet++;
                else StringAssert.Contains("rain", msg);
            }
            Assert.Greater(dry, wet + 100, $"dry {dry} vs rain {wet} of 400");

            inv.ClearAll();
            inv.TryAdd("matches", 1, -1, NewItems.StateOf(db.Items.Get("matches")));
            int uses = db.Items.Get("matches").FireStarter.Uses;
            for (int i = 0; i < uses; i++) FireStartRules.Strike(inv, 0, db.Items, rng, 0f, out _);
            Assert.AreEqual(0, inv.Count("matches"), "an empty match box is thrown away");

            inv.ClearAll();
            inv.TryAdd("lighter", 1, -1, NewItems.StateOf(db.Items.Get("lighter")));
            ItemDefinition lighter = db.Items.Get("lighter");
            for (int i = 0; i < lighter.FireStarter.Uses; i++) FireStartRules.Strike(inv, 0, db.Items, rng, 0f, out _);
            Assert.AreEqual(1, inv.Count("lighter"), "an empty lighter is kept");
            Assert.AreEqual(0, FireStartRules.UsesLeft(lighter, inv.GetSlot(0)));
            Assert.AreEqual(-1, FireStartRules.FindFlame(inv, db.Items));
            inv.TryAdd("lighter_fluid", 1);
            Assert.IsTrue(LightRules.Refill(inv, 0, db.Items).Ok);
            Assert.AreEqual(lighter.FireStarter.Uses, FireStartRules.UsesLeft(lighter, inv.GetSlot(0)));
        }
    }
}
