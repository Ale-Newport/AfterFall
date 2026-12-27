using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>
    /// The waypoint on screen: a marker with its name and distance over the waypoint when it is
    /// in view, or an arrow pinned to the screen edge pointing toward it when it is not.
    /// </summary>
    public sealed class WaypointIndicator
    {
        /// <summary>While one of the infected is after the survivor this near, the name gives way to what matters.</summary>
        private const float FightRange = 12f, LookEvery = 0.25f;

        private readonly GameController _gc;
        private readonly VisualElement _icon, _arrow;
        private readonly Label _label;
        private float _lookAt, _nameWidth = 200f;
        private bool _fight;
        private int _shownVersion = -1, _shownMetres = -1, _shownRoad = -1;

        public VisualElement Root { get; }

        public WaypointIndicator(GameController gc)
        {
            _gc = gc;
            Root = UiKit.Div("waypoint");
            Root.pickingMode = PickingMode.Ignore;
            _icon = Root.Put(UiKit.Div("waypoint-icon"));
            _icon.style.backgroundImage = new StyleBackground(ItemIcons.Glyph("map_waypoint"));
            _arrow = Root.Put(UiKit.Div("waypoint-arrow"));
            _arrow.style.backgroundImage = new StyleBackground(ItemIcons.Glyph("map_player"));
            _label = Root.Put(UiKit.Text("", "waypoint-label"));
            foreach (VisualElement e in new[] { _icon, _arrow, _label }) e.pickingMode = PickingMode.Ignore;
        }

        /// <summary>True when the marker sits over the waypoint itself (it is on screen).</summary>
        public bool OnScreen { get; private set; }

        /// <param name="left">How high the readouts in the lower left corner reach now, from the foot of the panel; <paramref name="right"/> those at the right.</param>
        /// <param name="warnings">How far down those in the upper left corner reach; <paramref name="messages"/> those at the right.</param>
        public void Refresh(bool visible, float left, float right, float warnings, float messages)
        {
            MapNavigation nav = _gc.Session.World.Navigation;
            IPanel panel = Root.panel;
            if (!visible || !nav.HasWaypoint || panel == null)
            {
                UiKit.Show(Root, false);
                return;
            }
            UiKit.Show(Root, true);
            if (Time.unscaledTime >= _lookAt)
            {
                _lookAt = Time.unscaledTime + LookEvery;
                _fight = StealthRules.Pressed(_gc.Session.World, _gc.Session.Player.Position, FightRange);
            }
            Name(nav);
            float width = _label.layout.width;
            if (width > 1f) _nameWidth = width;

            Vector3 sp = _gc.CameraRig.Camera.WorldToScreenPoint(nav.Waypoint.ToUnity() + Vector3.up * 2f);
            // A point behind the camera comes out mirrored: turned back, it is on the side it lies on.
            bool behind = sp.z < 0f;
            Vector2 size = panel.visualTree.layout.size;
            Vector2 p = RuntimePanelUtils.ScreenToPanel(panel, behind ? new Vector2(Screen.width - sp.x, sp.y) : new Vector2(sp.x, Screen.height - sp.y));
            var place = new WaypointPlace(size.x, size.y, p.x, p.y, behind, _nameWidth, left, right, warnings, messages);
            OnScreen = place.OnScreen;
            UiKit.Show(_arrow, !OnScreen);
            UiKit.Show(_icon, OnScreen);
            UiKit.Show(_label, !_fight);
            Root.style.opacity = _fight ? 0.5f : 1f;
            Root.style.left = place.X;
            Root.style.top = place.Y;
            if (!OnScreen) _arrow.style.rotate = new Rotate(new Angle(place.Angle, AngleUnit.Degree));
            _label.style.left = place.Name - place.X;
        }

        /// <summary>Its name and distance, written again only when a number changes.</summary>
        private void Name(MapNavigation nav)
        {
            float metres = Vec3.DistanceXZ(_gc.Session.Player.Position, nav.Waypoint), byRoad = _gc.Session.Routes.Remaining;
            RoadRoute route = _gc.Session.Routes.Route;
            bool road = route != null && !route.Direct && byRoad > metres + 50f;
            int far = Mathf.RoundToInt(metres), along = road ? Mathf.RoundToInt(byRoad) : -1;
            if (nav.Version == _shownVersion && far == _shownMetres && along == _shownRoad) return;
            _shownVersion = nav.Version;
            _shownMetres = far;
            _shownRoad = along;
            _label.text = road ? $"{nav.WaypointLabel} · {MapGeometry.Distance(metres)} ({MapGeometry.Distance(byRoad)} by road)" : $"{nav.WaypointLabel} · {MapGeometry.Distance(metres)}";
        }
    }
}
