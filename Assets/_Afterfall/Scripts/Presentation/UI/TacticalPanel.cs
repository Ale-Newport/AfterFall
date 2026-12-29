using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Crafting;
using Afterfall.Domain.Events;
using Afterfall.Domain.Industry;
using Afterfall.Domain.Items;
using Afterfall.Domain.Power;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.UIElements;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation.UI
{
    /// <summary>Strategic overview: resources, energy, threats, known places, selection orders and world labels.</summary>
    public sealed class TacticalPanel
    {
        private readonly UiManager _ui;
        private readonly GameController _gc;
        private readonly VisualElement _left, _right, _selection, _labels, _overview, _orders;
        private readonly MapLine _leads;
        private float _overviewRoom = -1f;
        private readonly Label _resources, _power, _threat, _places, _selTitle, _selStatus, _selDetail;
        private readonly VisualElement _selActions, _recipeList;
        private EntityId _builtFor = EntityId.None;
        private float _slow;
        private readonly List<Label> _labelPool = new List<Label>();
        private readonly ColonyPanel _colony;
        private readonly VisualElement _zones;
        private string _zonesShown;
        private readonly Button _pause;
        private Button _repair;

        public VisualElement Root { get; }

        public TacticalPanel(UiManager ui, GameController gc)
        {
            _ui = ui;
            _gc = gc;
            Root = UiKit.Div("layer");
            Root.pickingMode = PickingMode.Ignore;
            _leads = Root.Put(new MapLine { LineWidth = 1.5f, LineColor = new Color(0.94f, 0.92f, 0.86f, 0.9f), CasingColor = new Color(0f, 0f, 0f, 0.45f) });
            _labels = Root.Put(UiKit.Div("layer"));
            _labels.pickingMode = PickingMode.Ignore;

            _left = Root.Put(UiKit.Div("panel", "tactical-left"));
            _left.Add(UiKit.Text("Settlement", "title"));
            _pause = _left.Put(UiKit.Btn("", () => _gc.ToggleTacticalPause(), "btn--small"));
            _overview = _left;
            _left = _left.Put(Rest());
            _left.Add(UiKit.Text("Backpack and storage", "subtitle", "wrap"));
            _resources = _left.Put(UiKit.Text("", "wrap"));
            _left.Add(UiKit.Text("Electricity", "subtitle"));
            _power = _left.Put(UiKit.Text("", "wrap"));
            _left.Add(UiKit.Text("Threats", "subtitle"));
            _threat = _left.Put(UiKit.Text("", "wrap"));
            var zoneHead = _left.Put(UiKit.Div("row"));
            zoneHead.Add(UiKit.Text("Gathering areas", "subtitle"));
            zoneHead.Add(UiKit.Div("spacer"));
            zoneHead.Add(UiKit.Btn("Mark area…", () => _gc.Tactical.BeginZone(), "btn--small"));
            _zones = _left.Put(UiKit.Div("col"));
            _left.Add(UiKit.Text("Known locations", "subtitle"));
            _places = _left.Put(UiKit.Text("", "muted"));

            _right = Root.Put(UiKit.Div("panel", "tactical-right"));
            _selection = _right;
            _selTitle = _right.Put(UiKit.Text("Nothing selected", "title"));
            _selStatus = _right.Put(UiKit.Text("Choose one of your structures to inspect it and give orders.", "wrap"));
            _orders = _right;
            _right = _right.Put(Rest());
            _selDetail = _right.Put(UiKit.Text("", "muted"));
            _selActions = _right.Put(UiKit.Div("row"));
            _selActions.style.flexWrap = Wrap.Wrap;
            _recipeList = _right.Put(UiKit.Div("col"));
            _colony = new ColonyPanel(gc);
            _right.Add(_colony.Root);
        }

        /// <summary>What stands under the head of a panel: it scrolls when there is more of it than screen.</summary>
        private static ScrollView Rest() => new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };

        public void Refresh()
        {
            bool on = _gc.CameraRig.TacticalActive && !_ui.AnyWindowOpen;
            UiKit.Show(Root, on);
            if (!on) return;
            // Down to the vitals, not over them.
            float room = _ui.Vitals.yMin - _overview.worldBound.yMin - 8f;
            if (room > 120f && Mathf.Abs(room - _overviewRoom) > 0.5f) _overview.style.maxHeight = _overviewRoom = room;
            UpdateLabels();
            UiKit.Show(_pause, _gc.MayPauseTactically);
            _pause.text = _gc.TacticalPaused ? "Let time run on" : "Stop time";
            UiKit.SetClass(_pause, "btn--selected", _gc.TacticalPaused);
            _slow -= Time.unscaledDeltaTime;
            if (_slow > 0f) return;
            _slow = 0.25f;
            RefreshOverview();
            RefreshSelection();
            _colony.Refresh();
        }

        private void RefreshOverview()
        {
            Dictionary<string, int> totals = _gc.Session.ResourceOverview();
            _resources.text = totals.Count == 0 ? "Nothing stored yet." : string.Join("\n", totals.OrderByDescending(k => k.Value).Take(8).Select(k => $"{_gc.Session.Content.Items.NameOf(k.Key)}: {k.Value}"));

            IReadOnlyList<PowerNetworkInfo> nets = _gc.Session.Power.Networks;
            var lines = new List<string>();
            foreach (PowerNetworkInfo n in nets)
            {
                if (n.Members.Count == 0) continue;
                lines.Add($"Grid {n.Id}: {PowerWords.Supply(n)}\n  {n.Status}");
            }
            _power.text = lines.Count == 0 ? "No electrical network yet." : string.Join("\n", lines);
            UiKit.SetClass(_power, "warn", nets.Any(n => n.UnpoweredConsumers > 0));

            ThreatState t = _gc.Session.World.Threat;
            int seen = _gc.Tactical.SeenZombies.Count;
            string raid = t.PendingRaidAt > _gc.Session.Now ? $"\n!! Group approaching — arrives in {t.PendingRaidAt - _gc.Session.Now:0}s" : "";
            Afterfall.Domain.Weather.WeatherReadout weather = _gc.Session.WeatherNow;
            Afterfall.Domain.Weather.WeatherForecast forecast = _gc.Session.Forecast();
            string sky = $"\nWeather: {Afterfall.Domain.Weather.WeatherTuning.Describe(weather.Kind)}, {weather.OutdoorC:0} °C{(forecast.ColdSnapActive ? " (cold snap)" : "")}";
            if (forecast.StormInHours >= 0) sky += $"\n! Storm expected {forecast.StormWhen}";
            if (forecast.ColdSnapInHours >= 0) sky += $"\n! Cold snap expected {forecast.ColdSnapWhen}";
            if (forecast.ByRadio && forecast.NextInHours >= 0 && forecast.NextKind != Afterfall.Domain.Weather.WeatherKind.Storm)
                sky += $"\nRadio: {Afterfall.Domain.Weather.WeatherTuning.Describe(forecast.NextKind).ToLowerInvariant()} {forecast.NextWhen}";
            _threat.text = $"Noise/attention: {t.Heat:0}%\nInfected recently seen: {seen}{raid}{sky}";

            RefreshZones();

            var places = new List<string>();
            foreach (PoiInfo p in _gc.Session.World.Layout.Pois)
                if (_gc.Session.World.Exploration.DiscoveredPois.Contains(p.Id)) places.Add($"{p.Name} ({p.Risk.ToLowerInvariant()} risk)");
            _places.text = places.Count == 0 ? "Explore to discover locations." : string.Join("\n", places);
        }

        /// <summary>One row per gathering area: what it gathers (toggles), what the planner found, and Remove.</summary>
        private void RefreshZones()
        {
            WorldState w = _gc.Session.World;
            var ids = w.WorkZones.Keys.OrderBy(k => k).ToList();
            string shown = string.Join(";", ids.Select(k => $"{k.Value}:{w.WorkZones[k].Gather}:{w.WorkZones[k].Status}"));
            if (shown == _zonesShown) return;
            _zonesShown = shown;
            _zones.Clear();
            if (ids.Count == 0)
            {
                _zones.Add(UiKit.Text("None. Mark an area on explored land, and colonists with Gather work will cut, mine and pick there (tools come from storage).", "muted", "wrap"));
                return;
            }
            int n = 1;
            foreach (EntityId id in ids)
            {
                Afterfall.Domain.Colony.WorkZone z = w.WorkZones[id];
                EntityId zid = id;
                _zones.Add(UiKit.Text($"Area {n++} ({z.Radius:0} m): {z.Status}", "wrap"));
                var row = _zones.Put(UiKit.Div("row"));
                row.style.flexWrap = Wrap.Wrap;
                foreach (Afterfall.Domain.Colony.GatherKinds k in new[] { Afterfall.Domain.Colony.GatherKinds.Wood, Afterfall.Domain.Colony.GatherKinds.Stone, Afterfall.Domain.Colony.GatherKinds.Fiber, Afterfall.Domain.Colony.GatherKinds.Food })
                {
                    Afterfall.Domain.Colony.GatherKinds kind = k;
                    bool on = (z.Gather & kind) != 0;
                    Button b = UiKit.Btn(kind.ToString(), () => { Toast(_gc.Session.SetZoneGather(zid, kind, !on)); _zonesShown = null; }, "btn--small");
                    if (on) b.AddToClassList("btn--selected");
                    row.Add(b);
                }
                row.Add(UiKit.Btn("Focus", () => _gc.CameraRig.Tactical.Focus(z.Center.ToUnity(), 0f), "btn--small"));
                row.Add(UiKit.Btn("Remove", () => { Toast(_gc.Session.RemoveWorkZone(zid)); _zonesShown = null; }, "btn--small", "btn--danger"));
            }
        }

        /// <summary>A button that can do nothing says why, and is gray.</summary>
        private void ShowRepair(Structure s, BuildingDefinition def)
        {
            if (_repair == null) return;
            bool worn = s.IsComplete && s.Health < def.MaxHealth;
            _repair.text = !s.IsComplete ? "Not built yet" : worn ? "Repair" : "No repair needed";
            _repair.SetEnabled(worn);
        }

        private void RefreshSelection()
        {
            EntityId id = _gc.Tactical.Selected;
            if (!id.IsValid || !_gc.Session.World.Structures.TryGetValue(id, out Structure s))
            {
                _selTitle.text = _gc.Tactical.LinkSource.IsValid ? "Running a cable…" : "Nothing selected";
                _selStatus.text = _gc.Tactical.LinkSource.IsValid ? _gc.Input.Hint("Choose the structure to connect to (RMB cancels).") : "Choose one of your structures to inspect it and give orders. Unexplored areas stay hidden.";
                _selDetail.text = "";
                if (_builtFor.IsValid)
                {
                    _selActions.Clear();
                    _recipeList.Clear();
                    _builtFor = EntityId.None;
                }
                return;
            }
            BuildingDefinition def = _gc.Session.Content.Building(s.DefId);
            _selTitle.text = def.Name;
            _selStatus.text = TacticalController.StatusLine(_gc, s);
            UiKit.SetClass(_selStatus, "bad", TacticalController.IsBlocked(s));
            var detail = new List<string> { $"Condition {s.Health:0}/{def.MaxHealth:0}" };
            string power = s.Power == null ? "" : PowerWords.Standing(s.Power, _selStatus.text);
            if (power.Length > 0) detail.Add(power);
            if (!s.IsComplete)
            {
                var remaining = _gc.Session.Construction.RemainingCost(s);
                detail.Add(remaining.Count == 0 ? "All materials delivered — someone must do the construction work." : "Still needs: " + string.Join(", ", remaining.Select(a => Names.Counted(a.Quantity, _gc.Session.Content.Items.NameOf(a.ItemId)))));
                detail.Add(_gc.Input.Hint("Orders are carried out by people: walk there and [Hold E] to build."));
            }
            if (s.Machine != null) detail.Add($"Cycles completed: {s.Machine.CompletedCycles}");
            _selDetail.text = string.Join("\n", detail);

            if (_builtFor == id)
            {
                ShowRepair(s, def);
                return;
            }
            _builtFor = id;
            _repair = null;
            _selActions.Clear();
            _recipeList.Clear();
            if (s.PlayerBuilt && (s.Machine != null || s.Generator != null || s.Heater != null || def.Light != null))
                _selActions.Add(UiKit.Btn("Switch on/off", () => Toast(_gc.Session.ToggleEnabled(id)), "btn--small"));
            if (s.Power != null && s.IsComplete)
            {
                _selActions.Add(UiKit.Btn("Connect cable…", () => _gc.Tactical.BeginLink(id), "btn--small"));
                _selActions.Add(UiKit.Btn("Cut cables", () =>
                {
                    foreach (PowerLink l in _gc.Session.World.PowerLinks.Where(x => x.Involves(id)).ToList()) _gc.Session.DisconnectPower(l.A, l.B);
                    _gc.Toast("Cables removed.");
                }, "btn--small"));
            }
            _selActions.Add(UiKit.Btn("Focus camera", () => _gc.CameraRig.Tactical.Focus(s.Position.ToUnity(), 0f), "btn--small"));
            if (s.PlayerBuilt)
            {
                // Physical actions: the session enforces that the survivor is standing next to it.
                _repair = _selActions.Put(UiKit.Btn("", () => Toast(_gc.Session.Repair(id)), "btn--small"));
                ShowRepair(s, def);
                _selActions.Add(UiKit.Btn(s.IsComplete ? "Demolish" : "Cancel blueprint", () => { Toast(_gc.Session.Demolish(id)); _gc.Tactical.Select(EntityId.None); }, "btn--small", "btn--danger"));
            }
            if (s.PlayerBuilt && s.IsComplete && s.Storage != null && s.Machine == null)
            {
                // Storage designation: which kinds of item colonists put here (designated crates fill first).
                bool all = s.StorageFilter == 0;
                _recipeList.Add(UiKit.Text(all ? "Stores everything" : "Stores only", "subtitle"));
                _recipeList.Add(UiKit.Text(all ? "Choose a kind to keep only that here." : "Choose a kind to add it, or to leave it out. Colonists fill this one first.", "muted", "wrap"));
                foreach (Afterfall.Domain.Items.ItemCategory cat in (Afterfall.Domain.Items.ItemCategory[])System.Enum.GetValues(typeof(Afterfall.Domain.Items.ItemCategory)))
                {
                    Afterfall.Domain.Items.ItemCategory c = cat;
                    bool on = s.Accepts(c);
                    string name = GameSession.CategoryName(c);
                    Button b = UiKit.Btn($"{(on ? "✓" : "–")} {char.ToUpperInvariant(name[0])}{name.Substring(1)}", () =>
                    {
                        // From "everything", a click keeps only that kind; afterwards clicks add and remove kinds.
                        bool general = _gc.Session.World.Structures.TryGetValue(id, out Structure cur) && cur.StorageFilter == 0;
                        if (general)
                            foreach (Afterfall.Domain.Items.ItemCategory other in (Afterfall.Domain.Items.ItemCategory[])System.Enum.GetValues(typeof(Afterfall.Domain.Items.ItemCategory)))
                                if (other != c) _gc.Session.SetStorageAccepts(id, other, false);
                        Toast(general ? _gc.Session.SetStorageAccepts(id, c, true) : _gc.Session.SetStorageAccepts(id, c, !on));
                        _builtFor = EntityId.None;
                    }, "btn--small", "btn--list");
                    if (on && s.StorageFilter != 0) b.AddToClassList("btn--selected");
                    _recipeList.Add(b);
                }
                if (s.StorageFilter != 0)
                    _recipeList.Add(UiKit.Btn("Take everything again", () =>
                    {
                        foreach (Afterfall.Domain.Items.ItemCategory c in (Afterfall.Domain.Items.ItemCategory[])System.Enum.GetValues(typeof(Afterfall.Domain.Items.ItemCategory)))
                            _gc.Session.SetStorageAccepts(id, c, true);
                        _gc.Toast("This storage takes everything again.");
                        _builtFor = EntityId.None;
                    }, "btn--small"));
            }
            if (s.Machine != null && def.Machine != null)
            {
                _recipeList.Add(UiKit.Text("Production order", "subtitle"));
                // As in the window of the machine: the one that is set, what can start now, what lacks something, and last what is not known yet.
                var recipes = new MachineRecipes(_gc.Session, id);
                recipes.Refresh();
                var order = new List<RecipeEntry>();
                recipes.Select(null, order);
                foreach (RecipeDefinition r in order.Select(e => e.Recipe).OrderBy(x => x.Id == s.Machine.RecipeId ? 0 : 1))
                {
                    bool unlocked = _gc.Session.World.Tech.IsUnlocked(r.RequiredTech);
                    string label = $"{r.Name}  ({string.Join(" + ", r.Inputs.Select(a => Names.Counted(a.Quantity, _gc.Session.Content.Items.NameOf(a.ItemId))))} → {string.Join(", ", r.Outputs.Select(a => Names.Counted(a.Quantity, _gc.Session.Content.Items.NameOf(a.ItemId))))})";
                    Button b = UiKit.Btn(unlocked ? label : "Locked: " + r.Name, () => { Toast(_gc.Session.SetMachineRecipe(id, r.Id)); _builtFor = EntityId.None; }, "btn--small", "btn--list");
                    if (s.Machine.RecipeId == r.Id) b.AddToClassList("btn--selected");
                    if (!unlocked) b.AddToClassList("btn--disabled");
                    _recipeList.Add(b);
                }
            }
        }

        private void Toast(Afterfall.Core.OpResult r) => _gc.Toast(r.Message, r.Ok ? Severity.Success : Severity.Warning);

        private readonly SceneLabels _names = new SceneLabels();
        private readonly List<(string Text, string Look)> _asked = new List<(string, string)>();

        private void UpdateLabels()
        {
            Camera cam = _gc.CameraRig.Camera;
            IPanel panel = Root.panel;
            if (panel == null) return;
            WorldState world = _gc.Session.World;
            Vector2 size = panel.visualTree.layout.size;
            _names.Clear(size.x, size.y);
            _asked.Clear();
            KeepFree(_overview);
            KeepFree(_orders);
            _ui.Hud?.KeepClear(_names);
            foreach (VisualElement message in _ui.Toasts.Children()) KeepFree(message);

            Vector3 me = _gc.Player.transform.position;
            KeepFigure(me);
            Ask(0, "You", "overlay-label--good", me + Vector3.up * 2.5f, SceneLabels.Rank.Chosen);
            EntityId selected = _gc.Tactical.Selected;
            foreach (Structure s in world.Structures.Values)
            {
                bool chosen = s.Id == selected;
                if (!chosen && (!s.PlayerBuilt || _asked.Count > 60)) continue;
                BuildingDefinition d = _gc.Session.Content.Building(s.DefId);
                if (d == null || !(chosen || s.Machine != null || s.Generator != null || !s.IsComplete)) continue;
                string text = !s.IsComplete ? $"{d.Name} (blueprint)" : s.Machine != null ? $"{d.Name}: {UiKit.Describe(s.Machine.Status)}"
                    : s.Generator != null ? $"{d.Name}: {(s.Generator.Running ? UiKit.Watts(s.Generator.OutputWatts) : "off")}" : d.Name;
                bool bad = TacticalController.IsBlocked(s) || (s.Generator != null && !s.Generator.Running);
                Ask(s.Id.Value, text, bad ? "overlay-label--bad" : null, s.Position.ToUnity() + Vector3.up * (d.SizeY + 1f), chosen ? SceneLabels.Rank.Chosen : bad ? SceneLabels.Rank.Stopped : SceneLabels.Rank.Machine);
            }
            IReadOnlyList<PoiInfo> pois = world.Layout.Pois;
            for (int i = 0; i < pois.Count; i++)
                if (world.Exploration.DiscoveredPois.Contains(pois[i].Id)) Ask(-1 - i, pois[i].Name, null, pois[i].Center.ToUnity() + Vector3.up * 12f, SceneLabels.Rank.Place);
            foreach (Afterfall.Domain.Colony.WorkZone z in world.WorkZones.Values)
            {
                Vector3 c = z.Center.ToUnity();
                c.y = _gc.GroundHeight(c) + 3f;
                Ask(z.Id.Value, $"Gathering: {Afterfall.Domain.Colony.GatherRules.Describe(z.Gather)}", "overlay-label--good", c, SceneLabels.Rank.Area);
            }
            foreach (KeyValuePair<EntityId, ColonistView> kv in _gc.Sync.Colonists)
            {
                if (kv.Value == null || !world.Colonists.TryGetValue(kv.Key, out Afterfall.Domain.Colony.ColonistState c) || !c.Recruited) continue;
                bool trouble = c.Activity == Afterfall.Domain.Colony.ColonistActivity.Down || c.Status.StartsWith("Fleeing");
                Ask(kv.Key.Value, $"{c.Name}: {c.Activity}", trouble ? "overlay-label--bad" : "overlay-label--good", kv.Value.transform.position + Vector3.up * 2.4f, trouble ? SceneLabels.Rank.Trouble : SceneLabels.Rank.Person);
            }
            int seen = 0;
            foreach (KeyValuePair<EntityId, float> kv in _gc.Tactical.SeenZombies)
            {
                ZombieView v = _gc.Sync.ZombieViewOf(kv.Key);
                if (v == null || ++seen > 30) continue;
                Ask(kv.Key.Value, "!", "overlay-label--threat", v.transform.position + Vector3.up * 2.4f, SceneLabels.Rank.Threat);
            }

            _names.Place();
            int used = 0;
            _leads.Begin();
            bool led = _leads.PointCount > 0;
            for (int i = 0; i < _asked.Count; i++)
            {
                if (_names.Find(i, out float left, out float top)) Write(used++, _asked[i].Text, _asked[i].Look, left, top);
                if (!_names.Lead(i, out float x, out float y, out float toX, out float toY)) continue;
                _leads.Add(new Vector2(x, y));
                _leads.Add(new Vector2(toX, toY));
                _leads.Break();
                led = true;
            }
            if (led) _leads.End();
            for (int i = used; i < _labelPool.Count; i++) UiKit.Show(_labelPool[i], false);

            void KeepFree(VisualElement e)
            {
                if (e.resolvedStyle.display == DisplayStyle.None) return;
                Rect r = e.worldBound;
                _names.KeepFree(new PanelRect(r.x, r.y, r.width, r.height));
            }

            // The survivor and the ring round them stay in sight below their name.
            void KeepFigure(Vector3 feet)
            {
                if (cam.WorldToScreenPoint(feet).z < 0f) return;
                Vector2 foot = OnPanel(cam.WorldToScreenPoint(feet)), name = OnPanel(cam.WorldToScreenPoint(feet + Vector3.up * 2.5f));
                float half = Mathf.Abs(OnPanel(cam.WorldToScreenPoint(feet + cam.transform.right * 0.9f)).x - foot.x), top = name.y + SceneLabels.Line + 4f;
                _names.KeepFree(new PanelRect(foot.x - half, top, half * 2f, foot.y + half * 0.7f - top), false);
            }

            Vector2 OnPanel(Vector3 screen) => RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screen.x, Screen.height - screen.y));

            void Ask(long key, string text, string look, Vector3 at, SceneLabels.Rank rank)
            {
                Vector3 sp = cam.WorldToScreenPoint(at);
                if (sp.z < 0f) return;
                Vector2 p = OnPanel(sp);
                _names.Add(key, text, p.x, p.y, rank);
                _asked.Add((text, look));
            }
        }

        private void Write(int at, string text, string look, float left, float top)
        {
            if (at == _labelPool.Count)
            {
                Label fresh = _labels.Put(UiKit.Text("", "overlay-label"));
                fresh.pickingMode = PickingMode.Ignore;
                _labelPool.Add(fresh);
            }
            Label l = _labelPool[at];
            if (l.text != text) l.text = text;
            foreach (string c in LabelLooks) UiKit.SetClass(l, c, c == look);
            l.style.left = left;
            l.style.top = top;
            UiKit.Show(l, true);
        }

        private static readonly string[] LabelLooks = { "overlay-label--bad", "overlay-label--good", "overlay-label--threat" };
    }
}
