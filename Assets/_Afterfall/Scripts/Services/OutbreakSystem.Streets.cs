using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Threats;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    /// <summary>Asks the streets four times a second who is afraid (<see cref="StreetTraffic.Panic"/>).</summary>
    internal sealed class StreetPanicSystem : ISimulationSystem
    {
        private readonly StreetTraffic _traffic;
        private readonly StreetHost _host;

        public StreetPanicSystem(StreetTraffic traffic, StreetHost host)
        {
            _traffic = traffic;
            _host = host;
        }

        public string Name => "Street panic";

        public void Tick(double dt)
        {
            _traffic.Panic(dt);
            _host.RaiseTheCaught();
        }
    }

    /// <summary>What the streets need from the rest of the game while people run in them, with or without an outbreak.</summary>
    internal sealed class StreetHost : IStreetHost
    {
        private readonly GameSession _s;

        public StreetHost(GameSession session)
        {
            _s = session;
        }

        private WorldState World => _s.World;

        public void Cry(string clip, Vec3 at, float noise, string source)
        {
            if (noise > 0) _s.EmitNoise(at, noise, source);
            _s.Events.Publish(new StreetSound(clip, at));
        }

        public void Bite(Vec3 at, Vec3 from, float damage) => _s.Events.Publish(new PersonStruck(at, from, damage, true));

        public bool Seen(Vec3 at) => _s.PlaceInView?.Invoke(at + new Vec3(0, 1, 0)) == true;

        public bool? LetsIn(string door)
        {
            Structure s = World.StructureAtKey(door);
            if (s != null)
            {
                BuildingDefinition def = _s.Content.Building(s.DefId);
                return def == null || DoorRules.IsPassable(s, def) || !(s.DoorLocked || PlankRules.Boarded(s));
            }
            // Its storey was made, and there is no door in it any more.
            int end = door.IndexOf(":f0:", System.StringComparison.Ordinal);
            return end > 0 && World.SeededFloors.Contains(CityInteriors.FloorKey(door.Substring(0, end), 0)) ? true : (bool?)null;
        }

        /// <summary>
        /// With the infection about, whoever they kill gets up, however far from the survivor that is. Never in the water, and
        /// never beside the survivor's base: nobody turns up inside a wall that kept the infected out.
        /// </summary>
        public bool CanRise(Vec3 at) =>
            World.Settings.Infection != InfectionMode.Off && !World.Layout.IsWater(at.X, at.Z) && !_s.Threats.NearBase(at, ThreatDirector.BaseExclusionRadius);

        public void Rise(StreetPerson person) => Rise(person, 0f);

        public void LieDead(StreetPerson person)
        {
            Vec3 at = World.Layout.Ground(person.At.X, person.At.Z);
            CorpseState body = CorpseRules.Of(World.Ids.Allocate(), person.Look, at, person.Yaw, World);
            body.Fall = person.Fall;
            body.OnFace = person.OnFace;
            body.Bitten = person.Bitten;
            World.AddCorpse(body);
        }

        private void Rise(StreetPerson person, float lying)
        {
            var rng = DeterministicRandom.Derive(World.Seed, "outbreak:turned:" + person.Look);
            ZombieState z = _s.Zombies.Spawn(World.Layout.Ground(person.At.X, person.At.Z), rng.Chance(.2f) ? "runner" : "wanderer", rng);
            z.Look = person.Look;
            z.Yaw = person.Yaw;
            z.Down = lying;
            if (lying > 0f)
            {
                // On the ground as they fell: nobody turns over in the moment they turn.
                z.Fall = person.Fall;
                z.FellForward = person.OnFace;
            }
            // Up and swaying for a moment before they notice anyone.
            z.IdleTimer = rng.Range(1.5f, 3f);
            // The street puts their body away in this frame; theirs as an infected must be there in the same one.
            World.MarkChanged();
        }

        /// <summary>
        /// Named people the infected killed get up again when their time has come, one at a time. Where nobody can, the body
        /// stays where it lies.
        /// </summary>
        public void RaiseTheCaught()
        {
            OutbreakState streets = World.Outbreak;
            if (streets.Lying.Count == 0 || World.Player == null) return;
            foreach (KeyValuePair<long, double> kv in streets.Lying)
            {
                if (_s.Now < kv.Value) continue;
                bool there = World.Colonists.TryGetValue(new EntityId(kv.Key), out ColonistState c);
                if (there)
                {
                    bool turns = CanRise(c.Position) && _s.Traffic.RoomForTurned(World.Player.Position);
                    if (turns) Rise(new StreetPerson { Look = CorpseRules.LookOf(c), At = c.Position, Yaw = c.Yaw, Fall = c.Fall, OnFace = c.FellForward }, ZombieSystem.GetUpSeconds + .5f);
                    World.Colonists.Remove(c.Id);
                    if (!turns) World.AddCorpse(CorpseRules.Of(c, World));
                    streets.Gone.Add(c.SeedKey);
                    World.MarkChanged();
                }
                streets.Lying.Remove(kv.Key);
                return;
            }
        }

        public bool LeaveCar(StreetTraffic.Car car, bool inPanic)
        {
            VehicleState source = car.Vehicle;
            VehicleDefinition def = _s.Content.Vehicle(source.DefId);
            if (def == null || !_s.Traffic.Active(car)) return false;
            VehicleState left = VehicleService.Create(World, _s.Content, def, World.Layout.Ground(source.Position.X, source.Position.Z), source.Yaw);
            Wear(left, source);
            left.KeyInIgnition = inPanic;
            left.DoorsOpen = inPanic ? 1 : 0;
            left.Locked = !inPanic && def.Doors > 0;
            // A driver who gets out now was on their way with fresh goods.
            using (ItemClock.At(car.LongLeft ? _s.LootDate(left.Position) : ItemClock.Now)) VehicleLoot.Load(World, _s.Content, left, car.LoadTable);
            World.AddVehicle(left);
            _s.Traffic.Retire(car, left);
            return true;
        }

        /// <summary>A commuter's car as it really is: some fuel, some wear, its own colour and lock.</summary>
        private void Wear(VehicleState left, VehicleState source)
        {
            var rng = DeterministicRandom.Derive(World.Seed, "outbreak:car:" + source.SeedKey);
            left.SeedKey = source.SeedKey;
            left.Paint = source.Paint;
            left.Fuel *= rng.Range(.1f, 1.2f);
            left.Engine = rng.Range(45f, 90f);
            left.Body = rng.Range(45f, 90f);
            left.Tyres = rng.Range(50f, 90f);
            left.Battery = rng.Range(40f, 90f);
            string word = FleetRules.Word(source.DefId);
            left.LockId = $"{char.ToUpperInvariant(word[0])}{word.Substring(1)} · {NumberPlates.Of(source)}";
        }
    }
}
