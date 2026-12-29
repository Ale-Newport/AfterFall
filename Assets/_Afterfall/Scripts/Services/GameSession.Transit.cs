using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    public sealed partial class GameSession
    {
        public TransitStop StopFor(string key)
        {
            if (key != null && key.StartsWith("transit:", StringComparison.Ordinal) && World.Layout.Chunks is BasinWorld basin)
                foreach (var stop in basin.Stops)
                    if (stop.Key == key) return stop;
            return null;
        }

        /// <summary>Wait until the next clock departure, then allow two minutes for boarding and unloading.</summary>
        public OpResult Timetable(TransitStop from, TransitStop to, out int journey, out double wait)
        {
            journey = 0;
            wait = 0;
            int metres = World.Layout.Chunks is BasinWorld basin ? basin.ServiceMetres(from, to) : 0;
            if (metres <= 0) return OpResult.Fail("route", "No direct service between those stops.");
            double minute = World.Clock.Hours24 * 60;
            wait = Math.Ceiling(minute / from.Interval) * from.Interval - minute;
            journey = 2 + (int)Math.Ceiling(metres * .06 / from.Speed);
            return CheckService(from, to, wait);
        }

        /// <summary>Where the services of a stop go, the shortest ride first.</summary>
        public List<TransitStop> Destinations(TransitStop from)
        {
            var found = new List<(int Ride, TransitStop Stop)>();
            if (World.Layout.Chunks is BasinWorld basin)
                foreach (TransitStop stop in basin.Stops)
                {
                    if (stop == from || stop.Mode != from.Mode) continue;
                    Timetable(from, stop, out int ride, out _);
                    // Without a service it stands at the end, with the reason beside it.
                    found.Add((ride > 0 ? ride : int.MaxValue, stop));
                }
            found.Sort((a, b) => a.Ride != b.Ride ? a.Ride.CompareTo(b.Ride) : string.CompareOrdinal(a.Stop.Name, b.Stop.Name));
            return found.ConvertAll(f => f.Stop);
        }

        public OpResult CheckDeparture(TransitStop from, TransitStop to, out double due)
        {
            due = 0;
            var result = Timetable(from, to, out int journey, out double wait);
            if (!result.Ok) return result;
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            Structure s = World.StructureAtKey(from.Key);
            if (s?.Storage == null || !s.IsComplete || s.Health <= 0 || s.StorageLocked ||
                Vec3.DistanceXZ(Player.Position, from.Position) > 4 || Math.Abs(Player.Position.Y - from.Position.Y) > 3)
                return OpResult.Fail("stop", "Stand by the dispatch desk to use the service.");
            due = Now + (wait + journey) * World.Clock.SecondsPerGameHour / 60;
            return OpResult.Success();
        }

        /// <summary>An infected on the survivor's heels within this many metres reaches them before any service comes.</summary>
        public const float HuntedAtStop = 15f;

        /// <summary>
        /// <see cref="CheckDeparture"/> for the survivor's own journey, which starts with a wait at the stop; <paramref name="departs"/>
        /// is when that wait ends and the ride begins.
        /// </summary>
        public OpResult CheckBoarding(TransitStop from, TransitStop to, out double departs, out double due)
        {
            departs = 0;
            OpResult result = CheckDeparture(from, to, out due);
            if (!result.Ok) return result;
            Timetable(from, to, out int journey, out _);
            departs = due - journey * World.Clock.SecondsPerGameHour / 60;
            return CanWaitHere();
        }

        /// <summary>Whether the survivor can stand and wait: not with an infected that has noticed them on their heels.</summary>
        public OpResult CanWaitHere()
        {
            foreach (ZombieState z in World.Zombies.Values)
                if (!z.IsDead && z.Awareness >= 1f && (z.Mode == ZombieMode.Chase || z.Mode == ZombieMode.Attack) && Vec3.Distance(z.Position, Player.Position) <= HuntedAtStop)
                    return OpResult.Fail("hunted", "You cannot wait here with the infected on your heels.");
            return OpResult.Success();
        }

        public OpResult Dispatch(TransitStop from, TransitStop to)
        {
            var check = CheckDeparture(from, to, out double due);
            if (!check.Ok) return check;
            var source = World.StructureAtKey(from.Key);
            if (source.Storage.IsEmpty) return OpResult.Fail("empty", "Load the dispatch crate first.");
            var cargo = new Inventory(World.Ids.Allocate(), Content.Items, source.Storage.SlotCount, 0, null, "Freight");
            if (InventoryTransfers.TransferAll(source.Storage, cargo) == 0) return OpResult.Fail("reserved", "No available cargo.");
            source.Touched = true;
            World.Freight.Add(new Consignment { Destination = to.Key, Due = due, Contents = cargo });
            World.MarkChanged();
            return OpResult.Success($"Sent {cargo.TotalWeight:0.0} kg to {to.Name}. Reserved items stay here.");
        }

        private double _nextUnload;
        private void UnloadFreight()
        {
            if (Now < _nextUnload) return;
            _nextUnload = Now + .5;
            for (int i = 0; i < World.Freight.Count; i++)
            {
                var load = World.Freight[i];
                if (Now < load.Due) continue;
                // Never generate a distant chunk. A full or unloaded locker keeps its manifest.
                Structure berth = World.StructureAtKey(load.Destination);
                if (berth?.Storage == null || !berth.IsComplete || berth.Health <= 0 || berth.StorageLocked) continue;
                if (InventoryTransfers.TransferAll(load.Contents, berth.Storage) == 0) continue;
                berth.Touched = true;
                if (load.Contents.IsEmpty) World.Freight.RemoveAt(i--);
                World.MarkChanged();
            }
        }
    }
}
