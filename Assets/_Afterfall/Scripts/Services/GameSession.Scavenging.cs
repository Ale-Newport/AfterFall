using System;
using Afterfall.Core;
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
            Journal = new Journal(World, Content, Events);
            Scheduler.Register(Journal, 1);
        }

        partial void TickScavenging(double dt)
        {
            StartingHouse.Arrive(World);
            TickLooting(dt);
        }
    }
}
