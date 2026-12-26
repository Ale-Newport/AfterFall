using System;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;

namespace Afterfall.Services
{
    /// <summary>The gas of bodies that burst (<see cref="GasCloud"/>): it makes whoever breathes it ill, unless through a filter.</summary>
    public sealed partial class GameSession
    {
        private bool _wasInGas;
        private float _gasCough;

        /// <summary>True while the survivor stands in the gas of a burst body.</summary>
        public bool InGas { get; private set; }

        /// <summary>Whether a point lies in such a cloud.</summary>
        public bool GasAt(Vec3 p)
        {
            foreach (GasCloud g in World.GasClouds)
                if (g.Hangs && Vec3.Distance(g.Position, p) <= GasCloud.Radius) return true;
            return false;
        }

        internal void TickGas(float dt)
        {
            InGas = false;
            if (World.GasClouds.Count == 0)
            {
                _wasInGas = false;
                return;
            }
            for (int i = World.GasClouds.Count - 1; i >= 0; i--)
            {
                GasCloud g = World.GasClouds[i];
                if (g.BurstsIn > 0f)
                {
                    if (World.Zombies.TryGetValue(g.Body, out ZombieState body)) g.Position = GasCloud.MiddleOf(body);
                    g.BurstsIn -= dt;
                    if (g.BurstsIn > 0f) continue;
                    g.BurstsIn = 0f;
                    EmitNoise(g.Position, GasCloud.BurstNoise, "burst");
                    Events.Publish(new BodyBurst(g.Position, GasCloud.Radius));
                }
                else if ((g.Left -= dt) <= 0f) World.GasClouds.RemoveAt(i);
            }
            foreach (ColonistState c in World.Colonists.Values)
                if (c.Recruited && GasAt(c.Position)) c.Vitals.Sickness = Sickened(c.Vitals.Sickness, dt);
            if (!Player.Vitals.IsDead && !Player.InVehicle && GasAt(Player.Position)) BreatheGas(dt);
            _wasInGas = InGas;
        }

        private void BreatheGas(float dt)
        {
            int mask = MaskRules.WornMask(Player.Worn, Content.Items, out bool working);
            if (mask >= 0 && working)
            {
                MaskRules.Breathe(Player.Worn, mask, Content.Items.Get(Player.Worn.GetSlot(mask).ItemId), dt);
                return;
            }
            InGas = true;
            if (!_wasInGas)
            {
                _gasCough = 0f;
                Events.Publish(new Notification("The gas burns in your lungs. Get away from the body.", Severity.Danger));
            }
            _gasCough -= dt;
            if (_gasCough <= 0f)
            {
                _gasCough = MaskRules.CoughEvery;
                EmitNoise(Player.Position, MaskRules.CoughNoise, "cough");
            }
            Player.Vitals.Sickness = Sickened(Player.Vitals.Sickness, dt);
            DamagePlayer(GasCloud.Damage * dt, "the gas of a dead body");
        }

        private static float Sickened(float now, float dt) => now >= GasCloud.MostSickness ? now : Math.Min(GasCloud.MostSickness, now + GasCloud.Sickness * dt);
    }
}
