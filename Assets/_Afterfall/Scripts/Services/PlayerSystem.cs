using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Crafting;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Domain.Technology;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    /// <summary>
    /// Per-player simulation at 10 Hz: survival needs, the crafting queue, exploration
    /// (fog of war and point-of-interest discovery), item-acquisition knowledge and death.
    /// </summary>
    internal sealed partial class PlayerSystem : ISimulationSystem
    {
        private readonly GameSession _session;
        private double _sinceReveal;
        private bool _deathHandled;
        private float _lastHungerWarn = 100f;
        private float _lastThirstWarn = 100f;
        private float _lastWarmthWarn = 100f;
        private readonly List<string> _lightNotes = new List<string>();

        public PlayerSystem(GameSession session)
        {
            _session = session;
        }

        public string Name => "Player";

        public void Tick(double dt)
        {
            WorldState w = _session.World;
            PlayerState p = w.Player;
            if (p == null) return;

            if (p.Vitals.IsDead)
            {
                if (!_deathHandled)
                {
                    _deathHandled = true;
                    _session.HandleDeath(CauseOf(p.Vitals, "injuries"));
                }
                return;
            }
            _deathHandled = false;

            _session.TickHygiene(dt);
            float loss = SurvivalRules.Tick(p.Vitals, _session.Content.Survival, p.Activity, dt, w.Clock.SecondsPerGameHour, w.Settings.SurvivalDrain, _session.BodyRatesNow());
            ClimateReading climate = _session.ClimateAt(p.Position);
            _session.NoteClimate(climate);
            WeatherReadout weather = WeatherReadout.Of(w);
            // What is worn keeps the survivor warmer, and outdoors keeps part of the rain and storm chill out.
            p.FeltTemperatureC = WearRules.FeltTemperature(climate.TemperatureC, p.Worn, _session.Content.Items, weather.Rain, weather.Storm, climate.Sheltered,
                UmbrellaRules.Held(p.Inventory, _session.Content.Items, p.SelectedHotbar));
            p.Sheltered = climate.Sheltered;
            loss += SurvivalRules.TickWarmth(p.Vitals, _session.Content.Survival, p.FeltTemperatureC, dt, w.Clock.SecondsPerGameHour);
            bool wasBleeding = WoundRules.IsBleeding(p.Vitals);
            int infected = WoundRules.ShowingInfection(p.Vitals);
            loss += WoundRules.Tick(p.Vitals, (float)(dt / w.Clock.SecondsPerGameHour), out int healed, _session.Modifier(Mod.WoundInfection), _session.Modifier(Mod.HealRate));
            if (healed > 0) _session.Events.Publish(new Notification(healed == 1 ? "A wound has healed." : $"{healed} wounds have healed.", Severity.Success));
            if (wasBleeding && !WoundRules.IsBleeding(p.Vitals) && !p.Vitals.IsDead)
                _session.Events.Publish(new Notification("The bleeding has stopped.", Severity.Info));
            if (WoundRules.ShowingInfection(p.Vitals) > infected)
                _session.Events.Publish(new Notification("A wound is red, hot and swollen: it is infected. Uncover it, clean it and dress it again, or take antibiotics.", Severity.Warning));
            if (w.Settings.IsCreative() && w.Settings.CreativeInvulnerable)
            {
                KeepTopped(p.Vitals);
                loss = 0f;
            }
            if (loss > 0f && p.Vitals.IsDead)
            {
                _deathHandled = true;
                _session.HandleDeath(CauseOf(p.Vitals, "the cold"));
                return;
            }
            WarnNeeds(p.Vitals);

            // Nobody crafts in their sleep.
            RecipeDefinition done = _session.Asleep ? null : p.Crafting.Tick(dt, p.Inventory, _session.Content.Recipes);
            if (done != null)
            {
                w.Metrics.ItemsCrafted++;
                _session.Crafted(done);
                _session.Events.Publish(new RecipeCompleted(EntityId.None, done.Id));
                _session.Events.Publish(new Notification(CraftingRules.Finished(done, _session.Content.Items), Severity.Success));
                foreach (ItemAmount o in done.Outputs) _session.Tech.Record(UnlockTrigger.CraftItem, o.ItemId, o.Quantity);
            }

            ItemDefinition read = ReadingRules.Tick(p, _session.Content.Items, dt * _session.Modifier(Mod.ReadSpeed), w.Clock.SecondsPerGameHour, out string stopped);
            if (stopped != null) _session.Events.Publish(new Notification(stopped, Severity.Info));
            if (read != null) _session.Events.Publish(new Notification(_session.FinishReading(read), Severity.Success));

            // Lights that are on use their battery or fuel; a candle or torch burns away.
            _lightNotes.Clear();
            LightRules.Tick(p.Inventory, _session.Content.Items, dt / w.Clock.SecondsPerGameHour, _lightNotes);
            foreach (string note in _lightNotes) _session.Events.Publish(new Notification(note, Severity.Warning));

            // Radios run down their batteries; the walkie-talkie listens for the settlement.
            _session.TickRadios(dt);

            // Smoke chokes, unless a mask with a working filter is worn.
            _session.TickSmoke(dt);

            _session.TickAreas(dt);

            RecordAcquisitions(p.Inventory);

            _sinceReveal += dt;
            // Free flight is a camera: discovery happens on the ground, so flying never reveals the map.
            if (_sinceReveal >= 0.5 && !p.Activity.Flying)
            {
                _sinceReveal = 0;
                w.Exploration.Reveal(p.Position, GameSession.RevealRadius);
                DiscoverPois(w, p);
            }
        }

        /// <summary>Creative mode: the survivor never goes hungry, thirsty, cold, tired or hurt.</summary>
        private static void KeepTopped(Afterfall.Domain.Survival.SurvivalState v)
        {
            v.Health = v.MaxHealth;
            v.Stamina = v.MaxStamina;
            v.Hunger = 100f;
            v.Thirst = 100f;
            v.Warmth = 100f;
            v.Sickness = 0f;
        }

        private void RecordAcquisitions(Inventory inv)
        {
            TechnologyState tech = _session.World.Tech;
            List<string> fresh = null;
            for (int i = 0; i < inv.SlotCount; i++)
            {
                ItemStack st = inv.GetSlot(i);
                if (st.IsEmpty || tech.GetProgress(UnlockTrigger.AcquireItem, st.ItemId) > 0) continue;
                (fresh ?? (fresh = new List<string>())).Add(st.ItemId);
            }
            if (fresh == null) return;
            foreach (string id in fresh)
                if (tech.GetProgress(UnlockTrigger.AcquireItem, id) == 0) _session.Tech.Record(UnlockTrigger.AcquireItem, id);
        }

        private void DiscoverPois(WorldState w, PlayerState p)
        {
            if (w.Layout == null) return;
            foreach (PoiInfo poi in w.Layout.Pois)
            {
                if (w.Exploration.DiscoveredPois.Contains(poi.Id)) continue;
                if (Vec3.DistanceXZ(poi.Center, p.Position) > poi.Radius + 25f) continue;
                w.Exploration.DiscoveredPois.Add(poi.Id);
                _session.Events.Publish(new PoiDiscovered(poi.Id, poi.Name));
                _session.Events.Publish(new Notification($"Discovered: {poi.Name} — {poi.Description}", Severity.Info));
                _session.Tech.Record(UnlockTrigger.DiscoverPoi, poi.Id);
            }
        }

        private static string CauseOf(SurvivalState v, string fallback) =>
            v.Hunger <= 0 ? "starvation" : v.Thirst <= 0 ? "dehydration" : v.Warmth <= 0 ? "the cold" : WoundRules.IsBleeding(v) ? "blood loss" :
            WoundRules.IsInfected(v) ? "an infected wound" : v.Sickness > 0 ? "food poisoning" : fallback;

        private void WarnNeeds(SurvivalState v)
        {
            SurvivalConfig c = _session.Content.Survival;
            if (v.Warmth < c.ColdThreshold && _lastWarmthWarn >= c.ColdThreshold)
                _session.Events.Publish(new Notification("You are getting cold. Find a fire or get under a roof.", Severity.Warning));
            if (v.Warmth <= 0f && _lastWarmthWarn > 0f)
                _session.Events.Publish(new Notification("You are freezing and losing health! Warm up by a fire now.", Severity.Danger));
            _lastWarmthWarn = v.Warmth;
            float low = _session.Content.Survival.LowThreshold;
            if (v.Hunger < low && _lastHungerWarn >= low)
                _session.Events.Publish(new Notification("You are very hungry. Eat something soon.", Severity.Warning));
            if (v.Hunger <= 0f && _lastHungerWarn > 0f)
                _session.Events.Publish(new Notification("You are starving and losing health! Eat now.", Severity.Danger));
            if (v.Thirst < low && _lastThirstWarn >= low)
                _session.Events.Publish(new Notification("You are very thirsty. Find water.", Severity.Warning));
            if (v.Thirst <= 0f && _lastThirstWarn > 0f)
                _session.Events.Publish(new Notification("You are dying of thirst and losing health! Drink now.", Severity.Danger));
            _lastHungerWarn = v.Hunger;
            _lastThirstWarn = v.Thirst;
        }
    }
}
