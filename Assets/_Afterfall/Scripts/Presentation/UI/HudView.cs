using System.Collections.Generic;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Crafting;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>Third-person HUD: vitals, hotbar, prompt, clock, warnings, crafting and placement info.</summary>
    public sealed partial class HudView
    {
        private readonly UiManager _ui;
        private Inventory _iconInventory;
        private int _iconVersion;
        private readonly GameController _gc;
        private readonly Bar _health, _stamina, _hunger, _thirst, _warmth;
        private readonly Label _carry, _equipped, _clock, _prompt, _mode, _warnings, _craftLabel, _placeTitle, _placeReasons, _caption, _vehicle;
        private readonly Bar _craftBar;
        private readonly VisualElement _crosshair, _craftPanel, _placePanel, _vitals, _hotbarRow, _equippedIcon, _craftIcon, _placeCost;
        private readonly ItemSlot[] _hotbar = new ItemSlot[PlayerState.HotbarSize];
        private readonly List<ItemChip> _costChips = new List<ItemChip>();
        private string _equippedShown = "", _craftShown, _costShown;

        public VisualElement Root { get; }

        public Minimap Minimap { get; }
        public WaypointIndicator Waypoint { get; }

        public HudView(UiManager ui, GameController gc)
        {
            _ui = ui;
            _gc = gc;
            Root = UiKit.Div("layer");
            Root.pickingMode = PickingMode.Ignore;

            _vitals = Root.Put(UiKit.Div("panel", "hud-vitals"));
            _health = _vitals.Put(new Bar(new Color(0.78f, 0.22f, 0.2f)));
            _stamina = _vitals.Put(new Bar(new Color(0.85f, 0.72f, 0.25f)));
            _hunger = _vitals.Put(new Bar(new Color(0.78f, 0.5f, 0.22f)));
            _thirst = _vitals.Put(new Bar(new Color(0.25f, 0.52f, 0.85f)));
            _warmth = _vitals.Put(new Bar(WarmColor));
            _carry = _vitals.Put(UiKit.Text("", "hud-equipped"));
            var hand = _vitals.Put(UiKit.Div("row", "hud-hand"));
            _equippedIcon = hand.Put(UiKit.GlyphIcon("hand", "icon-32"));
            _equipped = hand.Put(UiKit.Text("", "hud-equipped"));

            _clock = Root.Put(UiKit.Text("", "hud-clock"));
            _mode = Root.Put(UiKit.Text("", "hud-mode"));
            _warnings = Root.Put(UiKit.Text("", "hud-warning", "warn"));
            _crosshair = Root.Put(UiKit.Div("hud-crosshair"));
            Waypoint = new WaypointIndicator(gc);
            Root.Add(Waypoint.Root);
            Minimap = new Minimap(gc);
            Root.Add(Minimap.Root);
            _prompt = Root.Put(UiKit.Text("", "hud-prompt"));
            _caption = Root.Put(UiKit.Text("", "hud-caption"));
            _vehicle = Root.Put(UiKit.Text("", "hud-vehicle"));

            _hotbarRow = Root.Put(UiKit.Div("hud-hotbar"));
            for (int i = 0; i < _hotbar.Length; i++)
            {
                var slot = new ItemSlot(i, (i + 1).ToString());
                slot.AddToClassList("slot--hotbar");
                slot.focusable = false;
                slot.Clicked = (s, e) => _gc.Session.SelectHotbar(s.Index);
                _hotbar[i] = _hotbarRow.Put(slot);
            }

            _craftPanel = Root.Put(UiKit.Div("panel", "hud-craft"));
            var craftRow = _craftPanel.Put(UiKit.Div("row"));
            _craftIcon = craftRow.Put(UiKit.ItemIcon(null, "icon-32"));
            var craftCol = craftRow.Put(UiKit.Div("col", "grow"));
            craftCol.style.marginLeft = 6;
            _craftLabel = craftCol.Put(UiKit.Text("", "muted"));
            _craftBar = craftCol.Put(new Bar(new Color(0.75f, 0.6f, 0.3f), 10f));

            _placePanel = Root.Put(UiKit.Div("panel", "hud-placement"));
            _placeTitle = _placePanel.Put(UiKit.Text("", "subtitle"));
            _placeCost = _placePanel.Put(UiKit.Div("formula", "cost-row"));
            _placeReasons = _placePanel.Put(UiKit.Text("", "wrap"));
            _placeKeys = _placePanel.Put(UiKit.Text("", "muted"));
            foreach (VisualElement e in new VisualElement[] { _vitals, _craftPanel, _placePanel }) e.pickingMode = PickingMode.Ignore;
            BuildAreas();
        }

        public void Refresh()
        {
            PlayerState p = _gc.Session.Player;
            SurvivalState v = p.Vitals;
            ItemCatalog items = _gc.Session.Content.Items;
            // Sample survival readouts at 10 Hz. Damage still updates immediately. Keep
            // input feedback, interaction, crafting progress and the crosshair frame-synchronous.
            if (Time.unscaledTime >= _readoutAt || _lastHealth != v.Health)
            {
                _readoutAt = Time.unscaledTime + .1f;
                _lastHealth = v.Health;
                RefreshReadouts(p, v);
            }
            ItemDefinition eq = _gc.Session.EquippedItem;
            _equipped.text = eq == null ? "Bare hands" : $"In hand: {eq.Name}";
            if ((eq?.Id ?? "") != _equippedShown)
            {
                _equippedShown = eq?.Id ?? "";
                _equippedIcon.style.backgroundImage = new StyleBackground(eq != null ? ItemIcons.Get(eq) : ItemIcons.Glyph("hand"));
            }
            // Avoid rasterising the entire catalogue while the player is exploring.
            Inventory pack = p.Inventory;
            if (_iconInventory != pack || _iconVersion != pack.Version)
            {
                _iconInventory = pack;
                _iconVersion = pack.Version;
                for (int i = 0; i < pack.SlotCount; i++)
                {
                    ItemStack stack = pack.GetSlot(i);
                    if (!stack.IsEmpty && items.TryGet(stack.ItemId, out var def)) ItemIcons.Request(items, def);
                }
            }
            ItemIcons.WarmUp(items, 4);

            bool tactical = _gc.CameraRig.TacticalActive;
            bool windows = _ui.AnyWindowOpen;
            UiKit.Show(_hotbarRow, !tactical);
            _gc.Ui.SetToastsBesidePanel(tactical);
            UiKit.Show(_vitals, true);
            UiKit.Show(_crosshair, (!tactical || _gc.Input.UsingPad) && !windows && !v.IsDead);
            Minimap.Refresh(!tactical && !v.IsDead);
            Afterfall.Domain.Vehicles.VehicleState car = _gc.Session.Vehicles.Current;
            UiKit.Show(_vehicle, car != null);
            if (car != null)
            {
                var cdef = _gc.Session.Content.Vehicle(car.DefId);
                float kmh = (_gc.Player.Vehicle != null ? _gc.Player.Vehicle.Speed : 0f) * 3.6f;
                string ignition = car.EngineOn ? "engine running" : "engine off";
                string how = car.KeyInIgnition ? "key in the ignition" : car.Hotwired ? "hotwired" : Afterfall.Domain.Vehicles.VehicleRules.HasKey(p.Inventory, car) ? "your key" : "no key";
                _vehicle.text = $"{cdef?.Name}  {kmh:0} km/h   ·   fuel {car.Fuel:0.0}/{(cdef != null ? Afterfall.Domain.Vehicles.VehicleFitRules.FuelCapacity(car, cdef, _gc.Session.Content.Items) : 0f):0} L   ·   {ignition} ({how})   ·   engine {car.Engine:0}% body {car.Body:0}% tyres {car.Tyres:0}%";
                UiKit.SetClass(_vehicle, "warn", car.Fuel < 2f || car.Body < 25f);
            }
            Waypoint.Refresh(!tactical && !windows && !v.IsDead);
            for (int i = 0; i < _hotbar.Length; i++)
            {
                _hotbar[i].Set(p.Inventory.GetSlot(i), items);
                _hotbar[i].SetActive(i == p.SelectedHotbar);
            }

            string prompt = windows || v.IsDead ? null : _gc.CurrentPrompt;
            _prompt.text = _gc.Input.Hint(prompt) ?? "";
            UiKit.Show(_prompt, !string.IsNullOrEmpty(prompt));

            if (_gc.Player.Flight.Active) _mode.text = $"FREE FLIGHT · {_gc.Player.Flight.CurrentSpeed:0} m/s (cruise {_gc.Player.Flight.Speed:0}) · {(_gc.Input.UsingPad ? PadFlight : KeyFlight)}";
            else if (_gc.Build.IsPlacing) _mode.text = (tactical ? "STRATEGIC VIEW · " : "") + "BUILD MODE";
            else if (tactical) _mode.text = _gc.Input.Hint(_gc.Input.UsingPad ? PadStrategic : KeyStrategic);
            else _mode.text = "";
            UiKit.Show(_mode, _mode.text.Length > 0);

            AudioDirector audio = _gc.Audio;
            bool caption = audio != null && Time.unscaledTime < audio.CaptionUntil && !string.IsNullOrEmpty(audio.Caption);
            _caption.text = caption ? audio.Caption : "";
            UiKit.Show(_caption, caption);

            CraftJob job = p.Crafting.Jobs.Count > 0 ? p.Crafting.Jobs[0] : null;
            ItemDefinition reading = job == null && p.Reading != null && items.TryGet(p.Reading.ItemId, out ItemDefinition rd) ? rd : null;
            UiKit.Show(_craftPanel, job != null || reading != null);
            if (reading != null)
            {
                // The crafting strip doubles as the reading strip: nothing is crafted while reading.
                if (_craftShown != "read:" + reading.Id)
                {
                    _craftShown = "read:" + reading.Id;
                    UiKit.SetIcon(_craftIcon, reading);
                }
                _craftLabel.text = $"Reading {reading.Name} — move to put it down";
                _craftBar.Set(ReadingRules.Progress(p, items), "");
            }
            if (job != null)
            {
                RecipeDefinition r = _gc.Session.Content.Recipe(job.RecipeId);
                if (job.RecipeId != _craftShown)
                {
                    _craftShown = job.RecipeId;
                    UiKit.SetIcon(_craftIcon, r != null ? WindowBase.OutputOf(r, items) : null);
                }
                _craftLabel.text = $"Crafting {r?.Name}{(job.AwaitingSpace ? " — inventory full!" : "")}{(p.Crafting.Jobs.Count > 1 ? $"  (+{p.Crafting.Jobs.Count - 1} queued)" : "")}";
                _craftBar.Set(job.Duration > 0 ? job.Progress / job.Duration : 1f, "");
            }

            UiKit.Show(_placePanel, _gc.Build.IsPlacing);
            if (_gc.Build.IsPlacing) RefreshPlacement();
            RefreshAreas(!tactical && !windows && !v.IsDead);
        }

        private void RefreshPlacement()
        {
            BuildingDefinition def = _gc.Build.Current;
            ItemCatalog items = _gc.Session.Content.Items;
            _placeTitle.text = def.Name;
            _placeKeys.text = _gc.Input.Hint(_gc.Input.UsingPad ? "[LMB] place · [R] rotate · [RMB] cancel" : "[LMB] place · [R] / wheel rotate · [RMB] cancel · [B] change");
            if (def.Id != _costShown)
            {
                // One chip per material, built when the blueprint changes and updated every frame.
                _costShown = def.Id;
                _placeCost.Clear();
                _costChips.Clear();
                _placeCost.Add(UiKit.Text(def.Cost.Count > 0 ? "Cost" : "Free", "muted", "cost-label"));
                for (int k = 0; k < def.Cost.Count; k++) _costChips.Add(_placeCost.Put(new ItemChip("icon-28")));
            }
            for (int i = 0; i < def.Cost.Count && i < _costChips.Count; i++)
            {
                ItemAmount a = def.Cost[i];
                int have = _gc.Session.Player.Inventory.Count(a.ItemId);
                _costChips[i].Set(items.TryGet(a.ItemId, out ItemDefinition d) ? d : null, $"{d?.Name ?? a.ItemId} {Mathf.Min(have, a.Quantity)}/{a.Quantity}", have >= a.Quantity ? "good" : "warn");
            }
            PlacementResult r = _gc.Build.LastResult;
            if (r == null)
            {
                _placeReasons.text = "Aim at the ground.";
                SetTone(_placeReasons, "warn");
            }
            else if (r.Valid)
            {
                _placeReasons.text = r.MissingMaterials.Count > 0 ? "OK — Valid placement — materials can be delivered later." : "OK — Valid placement";
                SetTone(_placeReasons, "good");
            }
            else
            {
                _placeReasons.text = "x " + string.Join("\nx ", r.Reasons);
                SetTone(_placeReasons, "bad");
            }
        }

        private static readonly Color WarmColor = new Color(0.9f, 0.55f, 0.3f);
        private static readonly Color ColdColor = new Color(0.5f, 0.75f, 0.98f);

        private static void SetTone(VisualElement e, string tone) => UiKit.SetTone(e, tone);

        private float _readoutAt, _lastHealth = -1;

        private void RefreshReadouts(PlayerState p, SurvivalState v)
        {
            _health.Set(v.Health / v.MaxHealth, $"Health {v.Health:0}/{v.MaxHealth:0}{(WoundRules.IsBleeding(v) ? "  BLEEDING" : "")}");
            _stamina.Set(v.Stamina / v.MaxStamina, $"Stamina {v.Stamina:0}");
            _hunger.Set(v.Hunger / 100f, $"Food {v.Hunger:0}%{(v.Hunger < 20 ? "  STARVING" : "")}");
            _thirst.Set(v.Thirst / 100f, $"Water {v.Thirst:0}%{(v.Thirst < 20 ? "  THIRSTY" : "")}");
            SurvivalConfig sc = _gc.Session.Content.Survival;
            bool cold = SurvivalRules.IsCold(v, sc);
            string trend = p.FeltTemperatureC < sc.ComfortTemperatureC ? " cooling" : v.Warmth < 99.5f ? " warming" : "";
            _warmth.Set(v.Warmth / 100f, $"Warmth {v.Warmth:0}%{(v.Warmth <= 0f ? " FREEZING" : cold ? " COLD" : "")} · {p.FeltTemperatureC:0} °C{trend}");
            _warmth.SetColor(cold ? ColdColor : WarmColor);
            float carried = _gc.Session.CarriedWeight;
            _carry.text = $"Carrying {carried:0.0} / {PlayerState.CarryMaxKg:0} kg{(carried > PlayerState.CarryComfortKg ? "  (encumbered)" : "")}";
            UiKit.SetClass(_carry, "warn", carried > PlayerState.CarryComfortKg);
            var clock = _gc.Session.World.Clock;
            WeatherReadout weather = _gc.Session.WeatherNow;
            GameSettings gs = _gc.Session.World.Settings;
            string tag = gs.IsCreative() ? "CREATIVE  ·  " : gs.DeveloperTools ? "DEV TOOLS  ·  " : "";
            _clock.text = $"{tag}{clock.FormatTime()}{(clock.IsNight ? " (night)" : "")}  ·  {WeatherTuning.Describe(weather.Kind)}{(weather.ColdSnap > 0.05f ? ", cold snap" : "")}  {weather.OutdoorC:0} °C";

            _warnings.text = Warnings(v, carried);
            RefreshAreaReadouts();
        }

        private string Warnings(SurvivalState v, float carried)
        {
            var lines = new List<string>();
            if (v.Hunger <= 0f) lines.Add("! Starving — you are losing health. Eat now.");
            else if (v.Hunger < 20f) lines.Add("! Hungry");
            if (v.Thirst <= 0f) lines.Add("! Dehydrated — you are losing health. Drink now.");
            else if (v.Thirst < 20f) lines.Add("! Thirsty");
            if (v.Health < 30f && !v.IsDead) lines.Add("! Badly hurt — use a bandage");
            if (v.Bladder >= 85f) lines.Add("Find a toilet");
            if (v.Hygiene <= 20f) lines.Add("Wash at a sink, bath or shower");
            string wounds = WoundRules.Status(v);
            if (wounds.Length > 0 && !v.IsDead)
            {
                // Wounds that are only healing are a note, not a warning.
                string line = char.ToUpperInvariant(wounds[0]) + wounds.Substring(1);
                lines.Add(WoundRules.NeedsCare(v) ? "! " + line + " — treat " + (v.Wounds.Count > 1 ? "them" : "it") + " from the backpack (I)" : line);
            }
            if (carried > PlayerState.CarryComfortKg) lines.Add("! Over-encumbered — moving slower");
            if (v.Warmth <= 0f && !v.IsDead) lines.Add("! Freezing — you are losing health. Get to a fire or under a roof.");
            else if (SurvivalRules.IsCold(v, _gc.Session.Content.Survival)) lines.Add("! Cold — food burns faster and you tire sooner");
            WeatherForecast forecast = _gc.Session.Forecast();
            string by = forecast.ByRadio ? " (radio)" : "";
            if (forecast.StormInHours >= 0) lines.Add($"! A thunderstorm is coming (about {forecast.StormInHours:0.#} h){by}: lightning hits exposed poles, lamps and generators");
            if (forecast.ColdSnapInHours >= 0) lines.Add($"! A cold snap sets in within {forecast.ColdSnapInHours:0.#} h{by}: build a fire, stock fuel, get under a roof");
            if (forecast.ByRadio && forecast.NextInHours >= 0 && forecast.NextKind != WeatherKind.Storm)
                lines.Add($"Radio: {WeatherTuning.Describe(forecast.NextKind).ToLowerInvariant()} {forecast.NextWhen}");
            float heat = _gc.Session.World.Threat.Heat;
            if (heat > 25f) lines.Add($"! Your base is attracting attention (noise {heat:0}%)");
            if (_gc.Session.World.Threat.PendingRaidAt > _gc.Session.Now) lines.Add("!! A group of infected is approaching your base!");
            return string.Join("\n", lines);
        }
    }
}
