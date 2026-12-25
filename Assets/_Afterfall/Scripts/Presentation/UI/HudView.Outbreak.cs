using Afterfall.Domain.Outbreak;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    // The news on the radio: a couple of lines at the top of the screen while somebody reads them.
    public sealed partial class HudView
    {
        private VisualElement _bulletin;
        private Label _bulletinFrom, _bulletinText;
        private Bulletin _bulletinShown;

        partial void BuildOutbreak()
        {
            if (_gc.Session.Outbreak == null && !OutbreakTimeline.Supports(_gc.Session.World)) return;
            _bulletin = Root.Put(UiKit.Div("panel"));
            _bulletin.pickingMode = PickingMode.Ignore;
            IStyle s = _bulletin.style;
            s.position = Position.Absolute;
            s.top = 52;
            s.left = Length.Percent(50);
            s.width = 560;
            s.marginLeft = -280;
            _bulletinFrom = _bulletin.Put(UiKit.Text("", "muted"));
            _bulletinText = _bulletin.Put(UiKit.Text("", "wrap"));
            UiKit.Show(_bulletin, false);
        }

        partial void RefreshOutbreak(bool visible)
        {
            if (_bulletin == null) return;
            // Read on even with a window open; only the strategic view and death switch it off.
            bool show = _gc.OnAir != null && Time.unscaledTime < _gc.OnAirUntil && !_gc.CameraRig.TacticalActive && !_gc.Session.Player.Vitals.IsDead;
            Bulletin on = show ? _gc.OnAir : null;
            if (on == _bulletinShown) return;
            _bulletinShown = on;
            UiKit.Show(_bulletin, on != null);
            if (on == null) return;
            _bulletinFrom.text = on.Survivor ? "Radio · another survivor" : on.Silence ? "Radio" : "Radio · emergency broadcast";
            _bulletinText.text = on.Text;
        }
    }
}
