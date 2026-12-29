using System.Collections.Generic;
using System.Globalization;
using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.UIElements;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation.UI
{
    /// <summary>
    /// The world map (M): the cartographic overview with fog over unexplored land, labels for
    /// discovered places, the player, settlement, survivors, markers and the waypoint. Drag to
    /// pan, wheel to zoom around the cursor; left-click sets the waypoint, right-click places a
    /// named marker. The game keeps running underneath.
    /// </summary>
    public sealed partial class WorldMapWindow : IWindow
    {
        private const float DragThreshold = 5f;

        private readonly UiManager _ui;
        private readonly GameController _gc;
        private readonly VisualElement _viewport, _image, _detail, _fog, _symbols;
        private readonly OutbreakMapLayer _outbreak;
        private readonly MapLine _route;
        private readonly Label _cursorInfo, _waypointInfo, _exploreInfo, _zoomInfo;
        private readonly VisualElement _scaleBar;
        private readonly TextField _markerName;
        private readonly VisualElement _markerList;
        private readonly Button _clearWaypoint;
        private readonly HomeNote _home;
        private readonly Toggle _reveal, _rotate;
        private readonly List<MapSymbol> _found = new List<MapSymbol>();
        private readonly MapLabels _names = new MapLabels();
        private readonly List<(VisualElement Symbol, int Name)> _named = new List<(VisualElement, int)>();
        private float _cx, _cz, _mpp;
        private bool _dragging, _pressed;
        private int _button;
        private Vector2 _pressAt, _lastPointer;
        private int _markersVersion = -1;

        public WorldMapWindow(UiManager ui, GameController gc)
        {
            _ui = ui;
            _gc = gc;
            Root = UiKit.Div("window", "map-window");
            var body = Root.Put(UiKit.Div("row", "grow"));
            body.style.alignItems = Align.Stretch;

            // The side panel is on the left, clear of the toasts in the top-right corner.
            var side = body.Put(UiKit.Div("col", "map-side"));
            _viewport = body.Put(UiKit.Div("map-viewport", "grow"));
            _image = _viewport.Put(UiKit.Div("map-layer"));
            _detail = _viewport.Put(UiKit.Div("map-layer"));
            _fog = _viewport.Put(UiKit.Div("map-layer"));
            _route = _viewport.Put(new MapLine { LineWidth = 5f });
            _symbols = _viewport.Put(UiKit.Div("map-layer"));
            foreach (VisualElement e in new[] { _image, _detail, _fog, _symbols }) e.pickingMode = PickingMode.Ignore;
            _viewport.RegisterCallback<PointerDownEvent>(OnDown);
            _viewport.RegisterCallback<PointerMoveEvent>(OnMove);
            _viewport.RegisterCallback<PointerUpEvent>(OnUp);
            _viewport.RegisterCallback<WheelEvent>(OnWheel);
            _viewport.RegisterCallback<GeometryChangedEvent>(_ => Layout());

            var head = side.Put(UiKit.Div("row"));
            head.Add(UiKit.Text("Map", "title", "grow"));
            head.Add(UiKit.Btn("", () => _ui.CloseWindow(), "btn--small", "window-close").Keyed(() => $"Close ({gc.Input.Name(gc.Input.UsingPad ? gc.Input.Back : gc.Input.WorldMap)})"));
            var zoomRow = side.Put(UiKit.Div("row"));
            zoomRow.Add(UiKit.Btn("+", () => ZoomAround(0.66f, null), "btn--small"));
            zoomRow.Add(UiKit.Btn("−", () => ZoomAround(1.5f, null), "btn--small"));
            zoomRow.Add(UiKit.Btn("Center on me", CenterOnPlayer, "btn--small"));
            zoomRow.Add(UiKit.Btn("Whole map", FitAll, "btn--small"));
            var scale = side.Put(UiKit.Div("row", "map-scale"));
            _scaleBar = scale.Put(UiKit.Div("map-scale-bar"));
            _zoomInfo = scale.Put(UiKit.Text("", "muted"));
            _cursorInfo = side.Put(UiKit.Text("", "muted"));

            // Everything below the head scrolls together: with the outbreak, or a large interface, it is longer than the window.
            VisualElement panel = side;
            var rest = panel.Put(new ScrollView(ScrollViewMode.Vertical));
            rest.AddToClassList("map-rest");
            rest.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            side = rest.contentContainer;
            if (gc.Session.World.Settings.BasinParcelRevision >= 2)
            {
                var credit = panel.Put(UiKit.Div("row", "map-credit"));
                credit.Add(UiKit.Text("Map data © OpenStreetMap contributors, Overture Maps and Microsoft ML Buildings · ODbL 1.0", "map-credit-text"));
                credit.Add(UiKit.Btn("Sources", () => Application.OpenURL(
                    "https://github.com/Ale-Newport/AfterFall/tree/main/tools/geography"), "btn--small"));
            }

            side.Add(UiKit.Text("Waypoint", "subtitle"));
            _waypointInfo = side.Put(UiKit.Text("", "wrap"));
            var wpRow = side.Put(UiKit.Div("row"));
            _clearWaypoint = wpRow.Put(UiKit.Btn("Clear waypoint", () => Report(_gc.Session.ClearWaypoint()), "btn--small"));
            side.Add(UiKit.Text("", "muted").Keyed(() => gc.Input.UsingPad
                ? $"{gc.Input.Name(gc.Input.WindowPick)} sets the waypoint at the ring in the middle. {gc.Input.Name(gc.Input.WindowUse)} places a marker with the name below."
                : "Left-click the map to set the waypoint. Right-click to place a marker with the name below."));
            _markerName = side.Put(new TextField { value = "" });

            _home = side.Put(new HomeNote(gc, true));
            side.Add(UiKit.Text("Your markers", "subtitle"));
            _markerList = side.Put(UiKit.Div("col"));

            side.Add(UiKit.Text("Exploration", "subtitle"));
            _exploreInfo = side.Put(UiKit.Text("", "wrap"));
            _rotate = side.Put(new Toggle("Minimap turns with you") { value = _gc.Settings.MinimapRotate });
            _rotate.RegisterValueChangedCallback(e =>
            {
                _gc.Settings.MinimapRotate = e.newValue;
                _gc.Settings.Save();
            });
            _reveal = side.Put(new Toggle("Developer: show the whole map (view only)") { value = _gc.Maps.RevealAll });
            _reveal.RegisterValueChangedCallback(e => _gc.Maps.RevealAll = e.newValue && _gc.Session.Creative.Enabled);
            // What the survivor knows of the outbreak comes before what the colours of the land mean.
            _outbreak = OutbreakMapLayer.Create(gc, side);
            side.Add(Legend());
            if (_outbreak != null) _viewport.Insert(_viewport.IndexOf(_route), _outbreak);

            Vector3 p = _gc.Player.transform.position.ToWorld();
            _cx = p.x;
            _cz = p.z;
            // The basin opens wider (a city block is ~100 m, the basin 64 km).
            _mpp = _gc.Session.World.Layout.IsChunked ? 2f : 0.6f;
        }

        public VisualElement Root { get; }

        public void OnClose() { }

        /// <summary>Current view (centre and zoom) for tests and the tour.</summary>
        public MapView View => new MapView(_cx, _cz, _mpp, _viewport.resolvedStyle.width, _viewport.resolvedStyle.height);

        /// <summary>Points of the route drawn on the map (tests and the tour).</summary>
        public int RoutePoints => _route.PointCount;

        public void Refresh()
        {
            WorldState w = _gc.Session.World;
            UiKit.Show(_reveal, _gc.Session.Creative.Enabled);
            ShowCross();
            if (!_gc.Session.Creative.Enabled && _gc.Maps.RevealAll) _gc.Maps.RevealAll = false;
            MapNavigation nav = w.Navigation;
            if (nav.HasWaypoint)
            {
                Vec3 me = _gc.Session.Player.Position;
                float d = Vec3.DistanceXZ(me, nav.Waypoint);
                float b = MapGeometry.Bearing(me, nav.Waypoint);
                Afterfall.Domain.World.RoadRoute route = _gc.Session.Routes.Route;
                string way = route == null ? (_gc.Session.Routes.Planning ? "\nPlanning the way…" : "")
                    : route.Direct ? "\nNo road helps: straight across country." : "\n" + ByRoad(route);
                _waypointInfo.text = $"{nav.WaypointLabel}: {MapGeometry.Distance(d)} {MapGeometry.Cardinal(b)} ({b:0}°){way}";
            }
            else _waypointInfo.text = "None set.";
            UiKit.Show(_clearWaypoint, nav.HasWaypoint);
            int known = 0;
            foreach (PoiInfo poi in w.Layout.Pois)
                if (w.Exploration.DiscoveredPois.Contains(poi.Id)) known++;
            _exploreInfo.text = $"{w.Exploration.RevealedFraction * 100f:0}% of the land explored · {known} of {w.Layout.Pois.Count} places discovered";
            if (_markersVersion != nav.Version) RebuildMarkerList();
            _home.Refresh();
            Layout();
        }

        // ------------------------------------------------------------ layout

        private void Layout()
        {
            float vw = _viewport.resolvedStyle.width, vh = _viewport.resolvedStyle.height;
            if (float.IsNaN(vw) || vw < 10f) return;
            WorldLayout layout = _gc.Session.World.Layout;
            Clamp(vw, vh);
            var view = new MapView(_cx, _cz, _mpp, vw, vh);
            view.WorldToScreen(0f, layout.Size, out float left, out float top);
            float size = layout.Size / _mpp;
            foreach (VisualElement e in new[] { _image, _fog })
            {
                e.style.left = left;
                e.style.top = top;
                e.style.width = size;
                e.style.height = size;
            }
            if (_gc.Maps.Overview != null) _image.style.backgroundImage = new StyleBackground(_gc.Maps.Overview);
            if (_gc.Maps.Fog != null) _fog.style.backgroundImage = new StyleBackground(_gc.Maps.Fog);
            _outbreak?.Place(left, top, size);
            // Zoomed in on a chunked world, the local detail map (streets, buildings) lies over the overview.
            bool detail = _gc.Maps.Detail != null && _mpp < 6f;
            UiKit.Show(_detail, detail);
            if (detail)
            {
                view.WorldToScreen(_gc.Maps.DetailOrigin.x, _gc.Maps.DetailOrigin.y + MapTextures.DetailSize, out float dl, out float dt);
                _detail.style.left = dl;
                _detail.style.top = dt;
                _detail.style.width = MapTextures.DetailSize / _mpp;
                _detail.style.height = MapTextures.DetailSize / _mpp;
                _detail.style.backgroundImage = new StyleBackground(_gc.Maps.Detail);
            }
            // Textures have row 0 at the south edge; UI images draw row 0 at the bottom too, so no flip is needed.
            _zoomInfo.text = MapGeometry.Distance(MapGeometry.ScaleBar(_mpp, out float bar));
            _scaleBar.style.width = bar;

            // The way to the waypoint, from the survivor's place on it.
            _route.Begin();
            Afterfall.Domain.World.RoadRoute way = _gc.Session.Routes.Route;
            if (way != null)
                _route.AddRoute(way, _gc.Session.Routes.Along, view, vw, vh);
            _route.End();

            _symbols.Clear();
            MapSymbols.Collect(_gc, _gc.Maps.RevealAll, _found);
            bool labels = _mpp < 2.5f;
            _names.Clear(vw, vh);
            _named.Clear();
            // No name under the arrow of the survivor.
            Vector3 me = _gc.Player.transform.position.ToWorld();
            view.WorldToScreen(me.x, me.z, out float mx, out float my);
            _names.KeepFree(mx - 13f, my - 13f, 26f, 26f);
            foreach (MapSymbol s in _found)
            {
                view.WorldToScreen(s.X, s.Z, out float px, out float py);
                if (!view.Contains(px, py, -40f)) continue;
                float iconSize = s.Kind == MapSymbolKind.Player ? 30f : s.Kind == MapSymbolKind.Poi ? 18f : s.Kind == MapSymbolKind.Survivor ? 12f : s.Kind == MapSymbolKind.Heard ? 0f : 24f;
                // Nor over a bus: what is only known from the news has no symbol of its own, and its name begins right where it stands. A little less than the symbol, whose own name follows close below.
                if (s.Kind == MapSymbolKind.Vehicle) _names.KeepFree(px - 11f, py - 11f, 22f, 22f);
                bool showLabel = s.Kind != MapSymbolKind.Player && (labels || s.Kind == MapSymbolKind.Poi || s.Kind == MapSymbolKind.Heard || s.Kind == MapSymbolKind.Waypoint || s.Kind == MapSymbolKind.Home || s.Kind == MapSymbolKind.Belongings);
                VisualElement e = MapSymbols.Make(s, iconSize, showLabel);
                if (showLabel && e.childCount > 1) _named.Add((e, _names.Add(s.Label, px, py, iconSize, MapSymbols.IsTown(s), MapSymbols.RankOf(s.Kind))));
                e.style.left = px;
                e.style.top = py;
                if (s.Kind == MapSymbolKind.Player) e[0].style.rotate = new Rotate(new Angle(s.Heading, AngleUnit.Degree));
                _symbols.Add(e);
            }
            _names.Place();
            foreach ((VisualElement symbol, int name) in _named)
            {
                if (_names.Find(name, out float below, out float aside))
                {
                    symbol[1].style.top = below;
                    symbol[1].style.left = aside;
                }
                else symbol[1].style.display = DisplayStyle.None;
            }
        }

        private void Clamp(float vw, float vh)
        {
            float size = _gc.Session.World.Layout.Size;
            float fit = size / Mathf.Max(64f, Mathf.Min(vw, vh)) * 1.05f;
            _mpp = Mathf.Clamp(_mpp, 0.12f, Mathf.Max(0.2f, fit));
            // Nothing beyond the edge of the land, unless all of it is in sight; the ring of the gamepad stands in the middle and has to come to the edge itself.
            float halfW = _gc.Input.UsingPad ? 0f : Mathf.Min(size * 0.5f, vw * _mpp * 0.5f), halfH = _gc.Input.UsingPad ? 0f : Mathf.Min(size * 0.5f, vh * _mpp * 0.5f);
            _cx = Mathf.Clamp(_cx, halfW, size - halfW);
            _cz = Mathf.Clamp(_cz, halfH, size - halfH);
        }

        private void CenterOnPlayer()
        {
            Vector3 p = _gc.Player.transform.position.ToWorld();
            _cx = p.x;
            _cz = p.z;
            Layout();
        }

        private void FitAll()
        {
            float size = _gc.Session.World.Layout.Size;
            _cx = size * 0.5f;
            _cz = size * 0.5f;
            _mpp = 1e6f;
            Layout();
        }

        /// <summary>Zooms by <paramref name="factor"/> (below 1 zooms in) keeping the world point under <paramref name="pointer"/> fixed.</summary>
        private void ZoomAround(float factor, Vector2? pointer)
        {
            float vw = _viewport.resolvedStyle.width, vh = _viewport.resolvedStyle.height;
            Vector2 at = pointer ?? new Vector2(vw * 0.5f, vh * 0.5f);
            var before = new MapView(_cx, _cz, _mpp, vw, vh);
            before.ScreenToWorld(at.x, at.y, out float wx, out float wz);
            _mpp *= factor;
            Clamp(vw, vh);
            var after = new MapView(_cx, _cz, _mpp, vw, vh);
            after.ScreenToWorld(at.x, at.y, out float nx, out float nz);
            _cx += wx - nx;
            _cz += wz - nz;
            Layout();
        }

        /// <summary>Scripted control (the tour): centre on a world point at a zoom.</summary>
        public void Focus(float x, float z, float metersPerPixel)
        {
            _cx = x;
            _cz = z;
            _mpp = metersPerPixel;
            Layout();
        }

        // ------------------------------------------------------------ input

        private void OnDown(PointerDownEvent e)
        {
            _pressed = true;
            _dragging = false;
            _button = e.button;
            _pressAt = e.localPosition;
            _lastPointer = e.localPosition;
            _viewport.CapturePointer(e.pointerId);
        }

        private void OnMove(PointerMoveEvent e)
        {
            Vector2 local = e.localPosition;
            float vw = _viewport.resolvedStyle.width, vh = _viewport.resolvedStyle.height;
            new MapView(_cx, _cz, _mpp, vw, vh).ScreenToWorld(local.x, local.y, out float wx, out float wz);
            // With the gamepad the pointer lies still somewhere, and the ring is what points.
            if (!_gc.Input.UsingPad) SayPlace("Cursor", wx, wz);
            if (!_pressed) return;
            if (!_dragging && (local - _pressAt).magnitude > DragThreshold) _dragging = true;
            if (_dragging)
            {
                Vector2 d = local - _lastPointer;
                _cx -= d.x * _mpp;
                _cz += d.y * _mpp;
                Layout();
            }
            _lastPointer = local;
        }

        /// <summary>What the cursor or the ring of the gamepad points at, and how far it is.</summary>
        private void SayPlace(string pointer, float x, float z) =>
            _cursorInfo.text = string.Format(CultureInfo.InvariantCulture, "{0}: X {1:0}, Z {2:0} · {3} from you", pointer, x, z,
                MapGeometry.Distance(Vec3.DistanceXZ(_gc.Session.Player.Position, new Vec3(x, 0f, z))));

        /// <summary>"By road: 4.6 km to go, 300 m of it off the road." and the next turn under it.</summary>
        private string ByRoad(RoadRoute route)
        {
            RoutePlanner routes = _gc.Session.Routes;
            string off = route.OffRoad >= 10f ? $", {MapGeometry.Distance(route.OffRoad)} of it off the road" : "";
            string turn = routes.TurnAround ? $"\n{RoutePlanner.Back}." : route.NextTurn(routes.Along, out RouteTurn next) && next.Kind != TurnKind.Arrive
                ? $"\n{RouteTurn.Describe(next.Kind)} in {MapGeometry.Distance(Mathf.Max(0f, next.Along - routes.Along))}." : "";
            return $"By road: {MapGeometry.Distance(routes.Remaining)} to go{off}.{turn}";
        }

        private void OnUp(PointerUpEvent e)
        {
            if (_viewport.HasPointerCapture(e.pointerId)) _viewport.ReleasePointer(e.pointerId);
            bool click = _pressed && !_dragging;
            _pressed = false;
            _dragging = false;
            if (!click) return;
            float vw = _viewport.resolvedStyle.width, vh = _viewport.resolvedStyle.height;
            new MapView(_cx, _cz, _mpp, vw, vh).ScreenToWorld(e.localPosition.x, e.localPosition.y, out float wx, out float wz);
            if (_button == 1) PlaceMarker(wx, wz);
            else SetWaypointAt(wx, wz);
        }

        private void OnWheel(WheelEvent e)
        {
            ZoomAround(e.delta.y > 0f ? 1.25f : 0.8f, e.localMousePosition);
            e.StopPropagation();
        }

        /// <summary>Sets the waypoint at a world point, named after a known place there if any.</summary>
        public OpResult SetWaypointAt(float x, float z)
        {
            WorldState w = _gc.Session.World;
            PoiInfo poi = w.Layout.PoiAt(x, z);
            string label = poi != null && (w.Exploration.DiscoveredPois.Contains(poi.Id) || _gc.Maps.RevealAll) ? poi.Name
                : string.Format(CultureInfo.InvariantCulture, "Waypoint ({0:0}, {1:0})", x, z);
            OpResult r = _gc.Session.SetWaypoint(new Vec3(x, 0f, z), label);
            Report(r);
            return r;
        }

        public void PlaceMarker(float x, float z)
        {
            string name = string.IsNullOrWhiteSpace(_markerName.value) ? $"Marker {_gc.Session.World.Navigation.Markers.Count + 1}" : _markerName.value;
            Report(_gc.Session.AddMapMarker(name, new Vec3(x, 0f, z)));
            _markerName.value = "";
        }

        private void RebuildMarkerList()
        {
            MapNavigation nav = _gc.Session.World.Navigation;
            _markersVersion = nav.Version;
            _markerList.Clear();
            if (nav.Markers.Count == 0) _markerList.Add(UiKit.Text("None yet.", "muted"));
            foreach (MapMarker m in nav.Markers)
            {
                MapMarker marker = m;
                var row = _markerList.Put(UiKit.Div("list-item"));
                row.Add(UiKit.Text((m.Kind == MarkerKind.Bookmark ? "★ " : "● ") + m.Name, "grow"));
                row.Add(UiKit.Btn("Show", () => Focus(marker.Position.X, marker.Position.Z, Mathf.Min(_mpp, 0.8f)), "btn--small"));
                row.Add(UiKit.Btn("Go here", () => Report(_gc.Session.SetWaypoint(marker.Position, marker.Name)), "btn--small"));
                row.Add(UiKit.Btn("×", () => Report(_gc.Session.RemoveMapMarker(marker.Id)), "btn--small", "btn--danger"));
            }
        }

        private static VisualElement Legend()
        {
            var box = UiKit.Div("col", "map-legend");
            box.Add(UiKit.Text("Legend", "subtitle"));
            var keys = box.Put(UiKit.Div("map-keys"));
            // The colours of MapRasterizer.
            keys.Add(Key(new Color32(250, 238, 196, 255), "paved road", true));
            keys.Add(Key(new Color32(204, 170, 120, 255), "track", true));
            keys.Add(Key(new Color32(92, 84, 74, 255), "railroad", true));
            keys.Add(Key(new Color32(146, 120, 108, 255), "building"));
            keys.Add(Key(new Color32(126, 166, 112, 255), "woodland"));
            keys.Add(Key(new Color32(142, 186, 222, 255), "water"));
            keys.Add(Key(new Color32(150, 116, 82, 255), "contours every 5 m", true));
            // Open land under the fog of the map; so dark a patch needs a light frame to be seen on the window.
            VisualElement unexplored = keys.Put(Key(new Color32(70, 73, 62, 255), "unexplored"));
            unexplored[0].AddToClassList("map-key-patch--dark");
            return box;
        }

        /// <summary>One entry of the legend: a patch of the colour, or a stroke of it for a line, and what it stands for.</summary>
        internal static VisualElement Key(Color colour, string means, bool line = false)
        {
            var e = UiKit.Div("map-key");
            var patch = e.Put(UiKit.Div("map-key-patch"));
            if (line) patch.AddToClassList("map-key-patch--line");
            patch.style.backgroundColor = colour;
            e.Add(UiKit.Text(means, "map-key-text"));
            return e;
        }

        private void Report(OpResult r)
        {
            if (!string.IsNullOrEmpty(r.Message)) _gc.Toast(r.Message, r.Ok ? Severity.Info : Severity.Warning);
            Refresh();
        }
    }
}
