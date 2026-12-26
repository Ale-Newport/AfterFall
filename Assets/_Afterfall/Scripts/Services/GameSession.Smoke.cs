using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;

namespace Afterfall.Services
{
    /// <summary>Breathing smoke (<see cref="MaskRules"/>): choking in a smoke cloud, and the masks and filters that stop it.</summary>
    public sealed partial class GameSession
    {
        private float _smokeSeconds, _sinceCough = MaskRules.CoughEvery;

        /// <summary>True while the survivor stands in smoke.</summary>
        public bool InSmoke { get; private set; }

        /// <summary>True while the survivor stands in smoke breathing through a mask whose filter works.</summary>
        public bool BreathingFiltered { get; private set; }

        /// <summary>
        /// Chokes the survivor standing in smoke without a working mask: stamina drains, a cough is heard every few seconds and
        /// health falls after a few seconds. A worn mask with a filter keeps it off and uses its filter up.
        /// </summary>
        internal void TickSmoke(double dt)
        {
            InSmoke = !Player.Vitals.IsDead && (Devices.SmokeAt(Player.Position) || InBurningHouse(Player.Position));
            BreathingFiltered = false;
            if (!InSmoke)
            {
                // The first breath of smoke brings a cough at once.
                _smokeSeconds = 0f;
                _sinceCough = MaskRules.CoughEvery;
                return;
            }
            float s = (float)dt;
            int mask = MaskRules.WornMask(Player.Worn, Content.Items, out bool working);
            if (mask >= 0 && working)
            {
                BreathingFiltered = true;
                _smokeSeconds = 0f;
                UseFilter(mask, s);
                return;
            }
            if (_smokeSeconds <= 0f)
                Events.Publish(new Notification(mask >= 0
                    ? "The smoke comes through the clogged filter: get out of it."
                    : "The smoke catches in your throat: get out of it, or wear a mask with a filter.", Severity.Warning));
            _smokeSeconds += s;
            // Coughing: stamina drains and does not come back while the survivor is in the smoke.
            Player.Vitals.Stamina = System.Math.Max(0f, Player.Vitals.Stamina - MaskRules.StaminaPerSecond * s);
            Player.Vitals.SinceExertion = 0f;
            _sinceCough += s;
            if (_sinceCough >= MaskRules.CoughEvery)
            {
                _sinceCough = 0f;
                Cough();
            }
            if (_smokeSeconds > MaskRules.GraceSeconds) DamagePlayer(MaskRules.HealthPerSecond * s, "smoke");
        }

        /// <summary>What gives the survivor away is always heard by the player too.</summary>
        private void Cough()
        {
            EmitNoise(Player.Position, MaskRules.CoughNoise, "cough");
            Events.Publish(new SurvivorCoughs(Player.Position));
        }

        /// <summary>Breathes through the worn mask in slot <paramref name="mask"/> and says so when its filter gives out.</summary>
        private void UseFilter(int mask, float seconds)
        {
            ItemDefinition def = Content.Items.Get(Player.Worn.GetSlot(mask).ItemId);
            if (MaskRules.Breathe(Player.Worn, mask, def, seconds))
                Events.Publish(new Notification($"Your {def.Name}'s filter is clogged: take it off and fit {MaskRules.Takes(def, Content.Items)}.", Severity.Warning));
        }

        /// <summary>Fits a new filter from the backpack into the mask in backpack slot <paramref name="slot"/>.</summary>
        public OpResult FitFilter(int slot)
        {
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            return MaskRules.FitFilter(Player.Inventory, slot, Player.Inventory, Content.Items);
        }
    }
}
