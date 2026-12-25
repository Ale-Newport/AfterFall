using Afterfall.Core;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    // What happens in the city by itself: a helicopter, sirens, shots, a bell, fires.
    public sealed partial class GameSession
    {
        internal CityEventSystem CityEventSystem { get; private set; }

        partial void CreateCityEvents()
        {
            if (Outbreak == null) return;
            CityEventSystem = new CityEventSystem(this);
            if (World.Settings.CityEvents != CityEventRate.Off) CityEventSystem.PrepareRoads();
            Scheduler.Register(CityEventSystem, 1);
            CreateEvacuation();
        }

        /// <summary>Whether a point is inside a house that is on fire: the smoke is in every room of it.</summary>
        public bool InBurningHouse(Vec3 at)
        {
            if (World.CityEvents.Fires.Count == 0) return false;
            long house = Buildings.At(World.Layout, at);
            if (house == BuildingFootprints.Outside) return false;
            foreach (CityFire f in World.CityEvents.Fires)
                if (Vec3.DistanceXZ(f.At, at) < 80f && Buildings.At(World.Layout, f.At + new Vec3(0f, 1f, 0f)) == house) return true;
            return false;
        }
    }
}
