using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    /// <summary>Asks the streets four times a second who is afraid (<see cref="StreetTraffic.Panic"/>).</summary>
    internal sealed class StreetPanicSystem : ISimulationSystem
    {
        private readonly StreetTraffic _traffic;

        public StreetPanicSystem(StreetTraffic traffic)
        {
            _traffic = traffic;
        }

        public string Name => "Street panic";
        public void Tick(double dt) => _traffic.Panic(dt);
    }

    // What the streets need from the rest of the game while people run in them.
    internal sealed partial class OutbreakSystem : IStreetHost
    {
        public void Cry(string clip, Vec3 at, float noise, string source)
        {
            if (noise > 0) _s.EmitNoise(at, noise, source);
            _s.Events.Publish(new StreetSound(clip, at));
        }

        public bool Seen(Vec3 at) => _s.PlaceInView?.Invoke(at + new Vec3(0, 1, 0)) == true;

        public bool CanRise(Vec3 at) => _s.Threats.IsValidSpawn(at, 0f);

        public void Rise(StreetPerson person)
        {
            var rng = DeterministicRandom.Derive(World.Seed, "outbreak:turned:" + person.Look);
            ZombieState z = _s.Zombies.Spawn(World.Layout.Ground(person.At.X, person.At.Z), rng.Chance(.2f) ? "runner" : "wanderer", rng);
            z.Look = person.Look;
            z.Yaw = person.Yaw;
            // Up and swaying for a moment before they notice anyone.
            z.IdleTimer = rng.Range(1.5f, 3f);
            // The street puts their body away in this frame; theirs as an infected must be there in the same one.
            World.MarkChanged();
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
            left.LockId = $"{(source.DefId == "pickup" ? "Pickup" : "Sedan")} · KC-{1000 + rng.Range(0, 9000)}";
        }
    }
}
