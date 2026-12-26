using System;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    /// <summary>Somewhere to sleep: what it is, where, and the bed it is, if it is one.</summary>
    public struct SleepSpot
    {
        public SleepPlace Place;
        public Vec3 Position;
        public EntityId Bed;

        /// <summary>How good the bedding itself is, 0..3.</summary>
        public float Bedding;
    }

    /// <summary>A sleep in progress. It is not saved: a game loaded from a save made while asleep begins awake.</summary>
    public sealed class SleepState
    {
        public SleepSpot Spot { get; set; }

        /// <summary>Game hours when it began and when it is to end.</summary>
        public double From { get; set; }

        public double Until { get; set; }

        /// <summary>Sleeping until rested: it also ends once no fatigue is left.</summary>
        public bool UntilRested { get; set; }

        public float Quality { get; set; }

        internal float Health, Hunger, Thirst, Warmth, Bladder;
    }

    // Sleeping: where, when it is refused, how well, and what wakes the survivor.
    public sealed partial class GameSession
    {
        /// <summary>The sleep in progress, or null while awake.</summary>
        public SleepState Sleep { get; private set; }

        public bool Asleep => Sleep != null;

        /// <summary>Whether the survivor tires and needs sleep; otherwise sleeping only passes the time.</summary>
        public bool SleepNeeded => World.Settings.SleepNeeded && !(World.Settings.IsCreative() && World.Settings.CreativeInvulnerable);

        /// <summary>Lying down, the survivor is as hard to see as crouching.</summary>
        private PlayerActivity SleepingActivity => new PlayerActivity { Crouching = !Player.InVehicle, Driving = Player.InVehicle };

        /// <summary>The floor or ground where the survivor stands, or the seat of the vehicle they are in.</summary>
        public SleepSpot SpotHere() =>
            new SleepSpot { Place = Player.InVehicle ? SleepPlace.CarSeat : SleepPlace.Floor, Position = Player.Position };

        /// <summary>What the survivor would sleep on by its own name ("Simple Bed", "Sleeping Bag"), or the kind of place.</summary>
        public string NameOf(SleepSpot spot)
        {
            if (spot.Bed.IsValid && World.Structures.TryGetValue(spot.Bed, out Structure bed))
                return string.IsNullOrEmpty(bed.SourceItem) ? Content.Building(bed.DefId)?.Name ?? "Bed" : Content.Items.NameOf(bed.SourceItem);
            string place = SleepRules.Name(spot.Place);
            return char.ToUpperInvariant(place[0]) + place.Substring(1);
        }

        /// <summary>A simple bed, sleeping bag or tent of the world, or a bed set down there.</summary>
        public SleepSpot SpotOn(Structure bed)
        {
            var def = Content.Building(bed.DefId);
            SleepPlace place = def != null && def.Shelter ? SleepPlace.Tent : bed.DefId == "bed" || bed.DefId == "laid_sleeping_bag" ? SleepPlace.Bedroll : SleepPlace.Bed;
            return new SleepSpot { Place = place, Position = bed.Position, Bed = bed.Id, Bedding = CampRules.BedComfort(Content, bed, out _) };
        }

        /// <summary>A bed or sofa of a building's furnishings; false for anything nobody sleeps on.</summary>
        public static bool TrySpotOn(string fitting, Vec3 position, out SleepSpot spot)
        {
            spot = new SleepSpot { Position = position };
            switch (fitting)
            {
                case "bed": spot.Place = SleepPlace.Bed; return true;
                case "sofa": spot.Place = SleepPlace.Sofa; return true;
                default: return false;
            }
        }

        /// <summary>How well the survivor would sleep there now.</summary>
        public float SleepQuality(SleepSpot spot)
        {
            ConditionState c = Player.Condition;
            return SleepRules.Quality(spot.Place, spot.Bedding, spot.Place == SleepPlace.Tent || Player.Sheltered, Player.FeltTemperatureC, WearRules.Wetness(Player.Worn),
                World.Settings.Nerves ? ConditionRules.Pain(Player.Vitals, c) : 0f, c?.Stress ?? 0f, c != null && c.WakefulHours > 0f, c != null && c.SleepAidHours > 0f);
        }

        /// <summary>Game hours from now until <paramref name="hour"/> o'clock.</summary>
        public double HoursUntil(double hour) => ((hour - World.Clock.Hours24) % 24.0 + 24.0) % 24.0;

        /// <summary>Whether the survivor can go to sleep there now, and why not.</summary>
        public OpResult CanSleep(SleepSpot spot)
        {
            PlayerState p = Player;
            SurvivalState v = p.Vitals;
            if (v.IsDead) return OpResult.Fail("dead", DeadReason);
            if (Asleep) return OpResult.Fail("asleep", "You are asleep.");
            if (p.Activity.Flying) return OpResult.Fail("flying", "Land first.");
            if (p.InVehicle != (spot.Place == SleepPlace.CarSeat)) return OpResult.Fail("vehicle", p.InVehicle ? "Get out first, or sleep in the seat." : "Get into the vehicle first.");
            if (p.InVehicle)
            {
                VehicleState vehicle = Vehicles.Current;
                if (vehicle != null && vehicle.EngineOn) return OpResult.Fail("engine", "Stop and switch the engine off first.");
            }
            else
            {
                if (spot.Place != SleepPlace.Floor && Vec3.Distance(spot.Position, p.Position) > InteractRange + 1f) return OpResult.Fail("too_far", "Move closer.");
                if (spot.Bed.IsValid && (!World.Structures.TryGetValue(spot.Bed, out Structure bed) || !bed.IsComplete)) return OpResult.Fail("not_bed", "That is not a finished bed.");
                if (spot.Place == SleepPlace.Floor && World.Layout != null && World.Layout.IsWater(p.Position.X, p.Position.Z) && !p.Sheltered) return OpResult.Fail("water", "You cannot lie down in the water.");
                if (spot.Place != SleepPlace.Tent && !p.Sheltered && WeatherNow.Raining) return OpResult.Fail("rain", "You cannot sleep in the rain. Find a roof.");
            }
            if (InSmoke) return OpResult.Fail("smoke", "Not in this smoke.");
            if (DangerNear(out _)) return OpResult.Fail("danger", "You cannot sleep: the infected are too close.");
            if (WoundRules.IsBleeding(v)) return OpResult.Fail("bleeding", "You are bleeding. Dress the wound first.");
            if (SurvivalRules.IsCold(v, Content.Survival)) return OpResult.Fail("cold", "You are too cold to sleep. Warm up first.");
            ConditionState c = p.Condition;
            if (c != null && World.Settings.Nerves)
            {
                if (c.Panic >= SleepRules.TooMuchPanic) return OpResult.Fail("panic", "Your heart is racing. Calm down first.");
                if (c.SleepAidHours <= 0f && ConditionRules.Pain(v, c) >= SleepRules.TooMuchPain) return OpResult.Fail("pain", "The pain keeps you awake. Treat the wound or take a painkiller.");
            }
            if (SleepNeeded && ConditionRules.FeltFatigue(c) < SleepRules.NotTired) return OpResult.Fail("not_tired", "You are not tired enough to sleep.");
            return OpResult.Success();
        }

        /// <summary>
        /// Falls asleep for <paramref name="hours"/> game hours, or until rested when it is 0 or less. The simulation goes on as
        /// ever while the survivor sleeps; the presentation only runs it faster.
        /// </summary>
        public OpResult GoToSleep(SleepSpot spot, double hours)
        {
            OpResult can = CanSleep(spot);
            if (!can.Ok) return can;
            float quality = SleepQuality(spot);
            bool rested = hours <= 0.0;
            if (rested) hours = SleepRules.HoursToRest(Player.Condition?.Fatigue ?? 0f, quality);
            hours = Math.Max(0.25, Math.Min(SleepRules.MaxHours, hours));
            SurvivalState v = Player.Vitals;
            StopReading();
            StopResting();
            Fuel.Stop("you lie down.");
            double now = World.Clock.GameHours;
            Sleep = new SleepState
            {
                Spot = spot, From = now, Until = now + hours, UntilRested = rested, Quality = quality,
                Health = v.Health, Hunger = v.Hunger, Thirst = v.Thirst, Warmth = v.Warmth, Bladder = v.Bladder
            };
            Player.Activity = SleepingActivity;
            // Whoever sleeps in a bed wakes up in it after a death as well.
            if (spot.Bed.IsValid) WakeIn(spot.Bed);
            Rested();
            return OpResult.Success($"You fall asleep on the {SleepRules.Name(spot.Place)}.");
        }

        /// <summary>Sits down on a bed or seat for a moment without sleeping (<see cref="RestDuration"/>); a built bed becomes the respawn point.</summary>
        public OpResult RestOn(SleepSpot spot)
        {
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            if (!Player.InVehicle && spot.Place != SleepPlace.Floor && Vec3.Distance(spot.Position, Player.Position) > InteractRange + 1f) return OpResult.Fail("too_far", "Move closer.");
            OpResult r = SitDown(spot.Place == SleepPlace.Bed || spot.Place == SleepPlace.Tent || spot.Place == SleepPlace.Bedroll ? 55f : spot.Place == SleepPlace.Floor ? 15f : 25f, 3f, 0f, "You sit down and catch your breath.");
            if (r.Ok) Rested();
            if (r.Ok && spot.Bed.IsValid) WakeIn(spot.Bed);
            return r;
        }

        /// <summary>The bed the survivor wakes up in after a death. It counts as touched, so its floor is not dropped when they go far away.</summary>
        private void WakeIn(EntityId bed)
        {
            Player.SpawnStructureId = bed;
            if (World.Structures.TryGetValue(bed, out Structure s)) s.Touched = true;
        }

        /// <summary>Wakes the survivor; <paramref name="disturbed"/> when something other than the sleep's end did.</summary>
        public void WakeUp(string reason, bool disturbed)
        {
            SleepState s = Sleep;
            if (s == null) return;
            Sleep = null;
            Player.Activity = new PlayerActivity { Driving = Player.InVehicle };
            Player.Vitals.Stamina = Math.Max(Player.Vitals.Stamina, Player.Vitals.MaxStamina * 0.8f);
            Events.Publish(new SurvivorWoke(reason, disturbed, World.Clock.GameHours - s.From));
        }

        private void TickSleep()
        {
            SleepState s = Sleep;
            if (s == null) return;
            SurvivalState v = Player.Vitals;
            if (v.IsDead)
            {
                Sleep = null;
                return;
            }
            string disturbed = null;
            if (DangerNear(out string danger)) disturbed = danger;
            else if (LoudNoise()) disturbed = "A loud noise wakes you.";
            else if (v.Health < s.Health - SleepRules.HealthWake) disturbed = "You wake up feeling much worse.";
            else if (v.Thirst < 5f && s.Thirst >= 5f) disturbed = "You wake up with a parched throat.";
            else if (v.Hunger < 5f && s.Hunger >= 5f) disturbed = "You wake up starving.";
            else if (v.Warmth < 20f && s.Warmth >= 20f) disturbed = "You wake up shivering.";
            else if (v.Bladder >= 97f && s.Bladder < 97f) disturbed = "You wake up: you need a toilet.";
            else if (!Player.InVehicle && s.Spot.Place != SleepPlace.Tent && !Player.Sheltered && WeatherNow.Rain > 0.15f) disturbed = "Rain wakes you.";
            if (disturbed != null)
            {
                WakeUp(disturbed, true);
                return;
            }
            float fatigue = Player.Condition?.Fatigue ?? 0f;
            if (s.UntilRested && SleepNeeded && fatigue <= 1f) WakeUp("You wake up rested.", false);
            else if (World.Clock.GameHours >= s.Until)
                WakeUp(!SleepNeeded ? "You wake up." : fatigue < SleepRules.NotTired ? "You wake up rested." : fatigue < ConditionRules.FatigueSteps[1] ? "You wake up, still a little tired." : "You wake up, still tired.", false);
        }

        /// <summary>
        /// Something nobody sleeps through: an infected on the hunt close by, one with nothing between it and the survivor, or one
        /// battering a door or wall near them. Infected behind walls that know of nobody do not count.
        /// </summary>
        public bool DangerNear(out string what)
        {
            Vec3 at = Player.Position;
            foreach (ZombieState z in World.Zombies.Values)
            {
                if (z.IsDead) continue;
                float d = Vec3.Distance(z.Position, at);
                if (d > SleepRules.HuntedRange) continue;
                if (z.Mode == ZombieMode.Chase || z.Mode == ZombieMode.Attack)
                {
                    what = "The infected are hunting close by!";
                    return true;
                }
                if ((z.BreachTarget.IsValid || z.AtWindow.Length > 0) && d <= SleepRules.BatteringRange)
                {
                    what = "Something is battering its way in!";
                    return true;
                }
                if (d <= SleepRules.NearRange && Zombies.Sees(z, at))
                {
                    what = "Something moves close by!";
                    return true;
                }
            }
            what = "";
            return false;
        }

        /// <summary>A shot, a horn, an alarm or a blast heard from where the survivor sleeps.</summary>
        private bool LoudNoise()
        {
            var events = Zombies.Noise.Events;
            for (int i = 0; i < events.Count; i++)
            {
                NoiseEvent e = events[i];
                if (e.Source != "gunshot" && e.Source != "car horn" && e.Source != "device" && e.Source != "alarm" &&
                    e.Source != CarAlarmRules.AlarmNoise && e.Source != CarAlarmRules.CrashNoise) continue;
                if (Vec3.Distance(e.Position, Player.Position) <= e.Radius * 0.6f) return true;
            }
            return false;
        }
    }
}
