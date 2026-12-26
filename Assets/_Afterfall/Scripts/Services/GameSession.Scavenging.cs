using System;
using Afterfall.Core;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Progress;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    // The first hours: the starting house and everything found, forced, taken apart and boarded up.
    public sealed partial class GameSession
    {
        partial void CreateScavenging()
        {
            Tech.Coast = World.Settings.IsCoast();
            Scheduler.Register(new AlarmSystem(World, Zombies.Noise), 2);
            // Nobody takes names once the last bus has left.
            Journal = new Journal(World, Content, Events) { Closed = o => o.Target == Deeds.Register && !BusesToCome() };
            Scheduler.Register(Journal, 1);
        }

        /// <summary>
        /// The game hour from which food found around <paramref name="at"/> has lain there: since its people were told to leave, or now
        /// where they still live or nothing has happened.
        /// </summary>
        public double LootDate(Vec3 at)
        {
            double now = World.Clock.GameHours;
            if (Outbreak == null) return now;
            double left = Outbreak.TimeOf(OutbreakTimeline.HourOf(Outbreak.PlaceAt(at.X, at.Z), DistrictStage.Evacuation));
            return Math.Min(now, left / World.Clock.SecondsPerGameHour);
        }

        partial void TickScavenging(double dt)
        {
            StartingHouse.Arrive(World);
            TickLooting(dt);
        }
    }
}
