using System;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Events;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    // Bodies on the bumper (ImpactRules): the infected, survivors and colonists, the people of the streets.
    public sealed partial class VehicleService
    {
        /// <summary>What a body on the bumper or under the wheels costs the vehicle.</summary>
        private void WearFromBody(VehicleState v, float speed)
        {
            VehicleDefinition def = Def(v);
            v.Body = Math.Max(0f, v.Body - ImpactRules.BodyWear(speed, def?.Mass ?? 1350f) * VehicleFitRules.CrashFactor(v, _s.Content.Items));
            v.Tyres = Math.Max(0f, v.Tyres - ImpactRules.TyreWear);
        }

        /// <summary>A bumper that hardly moves shoves an infected aside.</summary>
        public OpResult ShoveInfected(EntityId vehicleId, EntityId zombieId)
        {
            VehicleState v = Get(vehicleId);
            if (v == null || !World.Zombies.TryGetValue(zombieId, out ZombieState z) || z.IsDead || z.IsDown) return OpResult.Fail("none", "");
            _s.Zombies.Push(zombieId, v.Position, new HitImpact { Kind = HitKind.Shove, Force = ImpactRules.ShoveMetres });
            return OpResult.Success("Shoved.");
        }

        /// <summary>The vehicle ran into a survivor or a colonist at <paramref name="speed"/> m/s.</summary>
        public OpResult HitPerson(EntityId vehicleId, EntityId colonistId, float speed)
        {
            VehicleState v = Get(vehicleId);
            if (v == null || speed < ImpactRules.KnockFrom || !World.Colonists.TryGetValue(colonistId, out ColonistState c) || c.Activity == ColonistActivity.Down)
                return OpResult.Fail("none", "");
            Vec3 struck = c.Position;
            _s.Colony.DamageColonist(colonistId, ImpactRules.Harm(speed), VehicleWords.A(Def(v), false));
            WearFromBody(v, speed);
            // Whoever died of it has been told already.
            bool killed = c.Activity == ColonistActivity.Down;
            if (killed)
            {
                c.Fall = ImpactRules.FallAt(speed);
                c.FellForward = CorpseRules.FallsOnFace(c.Yaw, struck - v.Position);
                // Beside those who lie there already, the way the car has thrown them.
                c.Position = struck;
                _s.Colony.FallBeside(c);
            }
            if (!killed) _s.Events.Publish(new Notification($"You have hit {c.Name} with the {Def(v).Name.ToLowerInvariant()}.", Severity.Danger));
            return OpResult.Success(killed ? "Killed." : "Hit.");
        }

        /// <summary>The vehicle ran into somebody of the streets (<see cref="StreetTraffic.TryInPath"/>) going <paramref name="velocity"/>.</summary>
        public OpResult HitWalker(EntityId vehicleId, int key, Vec3 velocity)
        {
            VehicleState v = Get(vehicleId);
            float speed = new Vec3(velocity.X, 0f, velocity.Z).Magnitude;
            if (v == null || speed < ImpactRules.KnockFrom || !_s.Traffic.TryLocate(key, out _)) return OpResult.Fail("none", "");
            bool killed = _s.Traffic.RunOver(key, v.Position, velocity);
            WearFromBody(v, speed);
            string who = key < StreetPerson.DriverKey ? _s.Traffic.Districts[key].Name : "somebody";
            _s.Events.Publish(new Notification(killed ? $"You have run {who} over." : $"You have knocked {who} down.", Severity.Danger));
            return OpResult.Success(killed ? "Killed." : "Hit.");
        }
    }
}
