using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>
    /// The HUD minimap (bottom right): the same cartographic map and fog as the world map,
    /// centred on the survivor, north up or turning with them, with nearby known places, markers,
    /// settlement and survivors, and the waypoint and lost belongings (pinned to the rim when they are out of range).
    /// Zoom with = and -. Drawn from the shared textures; nothing renders the world for it.
    /// </summary>
    public sealed class Minimap
    {
        public const float Size = 220f;
        private static readonly float[] Zooms = { 0.35f, 0.6f, 1f, 1.8f, 3f };

        private readonly GameController _gc;
        private readonly VisualElement _face, _disc, _image, _detail, _fog, _symbols, _north, _info, _goal;
        private readonly MapLine _route;
        private readonly Label _turn, _goalName, _goalLeft, _place, _bearing;
        private PlanRoom _room;
        private string _roomName = "";
        private readonly List<MapSymbol> _found = new List<MapSymbol>();
        private int _zoom = 2;
        private float _nextRefresh, _lastHeading, _lastScale;
        private Vector3 _lastPosition;
        private bool _lastRotation;

        public VisualElement Root { get; }

        public Minimap(GameController gc)
        {
            _gc = gc;
            Root = UiKit.Div("minimap");
            Root.pickingMode = PickingMode.Ignore;
            _face = Root.Put(UiKit.Div("minimap-face"));
            _disc = _face.Put(UiKit.Div("minimap-disc"));
            _image = _disc.Put(UiKit.Div("map-layer"));
            _detail = _disc.Put(UiKit.Div("map-layer"));
            _fog = _disc.Put(UiKit.Div("map-layer"));
            _route = _disc.Put(new MapLine());
            _symbols = _disc.Put(UiKit.Div("map-layer"));
            _north = _face.Put(UiKit.Text("N", "minimap-north"));
            // The next turn, the waypoint with the way left, the place, and the heading: a line each, and the map stands on them.
            _info = Root.Put(UiKit.Div("minimap-info"));
            _turn = _info.Put(UiKit.Text("", "minimap-line", "minimap-turn"));
            _goal = _info.Put(UiKit.Div("row", "minimap-goal"));
            _goalName = _goal.Put(UiKit.Text("", "minimap-line", "minimap-name"));
            _goalLeft = _goal.Put(UiKit.Text("", "minimap-line", "minimap-left"));
            _place = _info.Put(UiKit.Text("", "minimap-line"));
            _bearing = _info.Put(UiKit.Text("", "minimap-line"));
            foreach (VisualElement e in new[] { _face, _disc, _image, _detail, _fog, _symbols, _north, _info, _turn, _goal, _goalName, _goalLeft, _place, _bearing }) e.pickingMode = PickingMode.Ignore;
        }

        private readonly List<VisualElement> _pool = new List<VisualElement>();
        private readonly List<MapSymbolKind> _poolKinds = new List<MapSymbolKind>();
        private readonly List<Color> _poolTints = new List<Color>();

        public float MetersPerPixel => Zooms[_zoom];

        /// <summary>The pooled symbol element at <paramref name="index"/>, restyled for <paramref name="s"/> only when it changes.</summary>
        private VisualElement Slot(int index, MapSymbol s)
        {
            Color tint = MapSymbols.Tint(s);
            float size = s.Kind == MapSymbolKind.Player ? 22f : s.Kind == MapSymbolKind.Survivor ? 9f : s.Kind == MapSymbolKind.Poi ? 13f : 17f;
            if (index >= _pool.Count)
            {
                VisualElement fresh = MapSymbols.Make(s, size, false);
                _symbols.Add(fresh);
                _pool.Add(fresh);
                _poolKinds.Add(s.Kind);
                _poolTints.Add(tint);
                return fresh;
            }
            VisualElement e = _pool[index];
            UiKit.Show(e, true);
            if (_poolKinds[index] != s.Kind || _poolTints[index] != tint)
            {
                VisualElement icon = e[0];
                icon.style.backgroundImage = new StyleBackground(ItemIcons.Glyph(MapSymbols.Glyph(s.Kind)));
                icon.style.unityBackgroundImageTintColor = tint;
                icon.style.width = size;
                icon.style.height = size;
                icon.style.left = -size * 0.5f;
                icon.style.top = -size * 0.5f;
                _poolKinds[index] = s.Kind;
                _poolTints[index] = tint;
            }
            return e;
        }

        public void Zoom(int steps) => _zoom = Mathf.Clamp(_zoom + steps, 0, Zooms.Length - 1);

        /// <summary>Stops updating and hides the minimap (performance measurements).</summary>
        public bool Suspended { get; set; }

        public void Refresh(bool visible)
        {
            if (Suspended) visible = false;
            UiKit.Show(Root, visible);
            if (!visible)
            {
                _nextRefresh = 0;
                return;
            }
            MapTextures maps = _gc.Maps;
            WorldState w = _gc.Session.World;
            float mpp = Zooms[_zoom];
            Vector3 me = _gc.Player.transform.position.ToWorld();
            float heading = _gc.CameraRig.ViewTransform.eulerAngles.y;
            bool rotate = _gc.Settings.MinimapRotate;
            // Avoid rebuilding routes, place labels and all symbols at display frequency
            // when the camera is steady. A moving or turning player still gets a live map.
            if (Time.unscaledTime < _nextRefresh && (me - _lastPosition).sqrMagnitude < .0001f &&
                Mathf.Abs(Mathf.DeltaAngle(_lastHeading, heading)) < .1f && rotate == _lastRotation && mpp == _lastScale) return;
            _lastPosition = me;
            _lastHeading = heading;
            _lastScale = mpp;
            _lastRotation = rotate;
            _nextRefresh = Time.unscaledTime + .08f;
            float rot = rotate ? heading : 0f;
            var view = new MapView(me.x, me.z, mpp, Size, Size, rot);

            // The map image is placed so the survivor's point is at the disc centre, then turned about that point.
            float mapPx = w.Layout.Size / mpp;
            float left = Size * 0.5f - me.x / mpp;
            float top = Size * 0.5f - (w.Layout.Size - me.z) / mpp;
            for (int i = 0; i < 2; i++)
            {
                VisualElement e = i == 0 ? _image : _fog;
                e.style.left = left;
                e.style.top = top;
                e.style.width = mapPx;
                e.style.height = mapPx;
                e.style.transformOrigin = new TransformOrigin(Length.Pixels(me.x / mpp), Length.Pixels((w.Layout.Size - me.z) / mpp));
                e.style.rotate = new Rotate(new Angle(-rot, AngleUnit.Degree));
            }
            if (maps.Overview != null) _image.style.backgroundImage = new StyleBackground(maps.Overview);
            // In a chunked world a detailed local map (streets, buildings) lies over the overview near the survivor.
            UiKit.Show(_detail, maps.Detail != null);
            if (maps.Detail != null)
            {
                float dx0 = maps.DetailOrigin.x, dz1 = maps.DetailOrigin.y + MapTextures.DetailSize;
                _detail.style.left = Size * 0.5f - (me.x - dx0) / mpp;
                _detail.style.top = Size * 0.5f - (dz1 - me.z) / mpp;
                _detail.style.width = MapTextures.DetailSize / mpp;
                _detail.style.height = MapTextures.DetailSize / mpp;
                _detail.style.transformOrigin = new TransformOrigin(Length.Pixels((me.x - dx0) / mpp), Length.Pixels((dz1 - me.z) / mpp));
                _detail.style.rotate = new Rotate(new Angle(-rot, AngleUnit.Degree));
                _detail.style.backgroundImage = new StyleBackground(maps.Detail);
            }
            if (maps.Fog != null) _fog.style.backgroundImage = new StyleBackground(maps.Fog);

            // North marker on the rim.
            view.WorldToScreen(me.x, me.z + 1000f, out float nx, out float ny);
            Vector2 dir = new Vector2(nx - Size * 0.5f, ny - Size * 0.5f).normalized;
            _north.style.left = Size * 0.5f + dir.x * (Size * 0.5f - 2f) - 8f;
            _north.style.top = Size * 0.5f + dir.y * (Size * 0.5f - 2f) - 10f;

            // The way to the waypoint, rebuilt every frame from the route near the disc.
            _route.Begin();
            Afterfall.Domain.World.RoadRoute way = _gc.Session.Routes.Route;
            if (way != null)
                _route.AddRoute(way, _gc.Session.Routes.Along, view, Size, Size, 10f);
            _route.End();

            MapSymbols.Collect(_gc, maps.RevealAll, _found);
            float radius = Size * 0.5f - 9f;
            int used = 0;
            foreach (MapSymbol s in _found)
            {
                // There is no room for names here.
                if (s.Kind == MapSymbolKind.Heard) continue;
                view.WorldToScreen(s.X, s.Z, out float px, out float py);
                var off = new Vector2(px - Size * 0.5f, py - Size * 0.5f);
                bool outside = off.magnitude > radius;
                if (outside && s.Kind != MapSymbolKind.Waypoint && s.Kind != MapSymbolKind.Belongings) continue;
                if (outside) off = off.normalized * radius;
                // Elements are pooled: the minimap updates every frame, so it must not allocate every frame.
                VisualElement e = Slot(used++, s);
                e.style.left = Size * 0.5f + off.x;
                e.style.top = Size * 0.5f + off.y;
                e[0].style.rotate = new Rotate(new Angle(s.Kind == MapSymbolKind.Player ? s.Heading - rot : 0f, AngleUnit.Degree));
            }
            for (int i = used; i < _pool.Count; i++) UiKit.Show(_pool[i], false);

            MapNavigation nav = w.Navigation;
            string place = w.Layout.PoiAt(me.x, me.z) is PoiInfo poi && w.Exploration.DiscoveredPois.Contains(poi.Id) ? poi.Name : "";
            PlanRoom room = w.Layout.RoomAt(me.ToSim(), out PlacedPlan building);
            // The room first: a line too long for the width ends in the name of the house.
            if (room != null)
            {
                if (room != _room) _roomName = $"{AddressWords.Shown(room.Name)} · {building.Plan.Name}";
                _room = room;
                place = _roomName;
            }
            _gc.Session.Routes.Guide(out string turn, out string far);
            if (nav.HasWaypoint && far.Length == 0)
                far = $"{MapGeometry.Distance(Vec3.DistanceXZ(new Vec3(me.x, 0f, me.z), nav.Waypoint))} {MapGeometry.Cardinal(MapGeometry.Bearing(new Vec3(me.x, 0f, me.z), nav.Waypoint))}";
            Say(_turn, turn);
            Say(_goalName, nav.HasWaypoint ? nav.WaypointLabel : "");
            Say(_goalLeft, nav.HasWaypoint ? far : "");
            UiKit.Show(_goal, nav.HasWaypoint);
            Say(_place, nav.HasWaypoint && place == nav.WaypointLabel ? "" : place);
            // A compass in the backpack gives the heading to the degree.
            Say(_bearing, Afterfall.Domain.Items.CompassRules.Reading(_gc.Session.Player.Inventory, _gc.Session.Content.Items, heading));
            UiKit.Show(_info, nav.HasWaypoint || place.Length > 0 || _bearing.text.Length > 0);
        }

        private static void Say(Label line, string text)
        {
            if (line.text != text) line.text = text;
            UiKit.Show(line, text.Length > 0);
        }
    }
}
