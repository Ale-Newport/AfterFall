using Afterfall.Domain.Survival;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    // What the readouts do while a window is open: whatever it would cut is hidden, and the vitals, which matter most while
    // eating, dressing a wound or sorting a pack, stand in one row under it.
    public sealed partial class HudView
    {
        private bool _row, _behind, _mapGoes;
        private float _fullHeight = 230f;

        /// <summary>True while the vitals stand in one row under a window (the scripted tour).</summary>
        public bool VitalsInRow => _row;

        /// <summary>
        /// Where the row of slots ends, for the messages beside it; 0 while there is none or <paramref name="window"/> lies over it.
        /// Not whether it is hidden now: that is still so from before the window changed its size.
        /// </summary>
        internal float HotbarEnd(Rect window) =>
            _hotbarRow.resolvedStyle.display == DisplayStyle.None || _hotbarRow.worldBound.Overlaps(window) ? 0f : _hotbar[_hotbar.Length - 1].worldBound.xMax;

        /// <summary>The panel of the vitals in the corner; what stands above it ends there.</summary>
        internal Rect Vitals => _vitals.worldBound;

        /// <summary>Keeps the names of the strategic view off the readouts that are shown over it.</summary>
        internal void KeepClear(SceneLabels names)
        {
            Keep(_vitals);
            Keep(_clock);
            Keep(_mode);
            Keep(_warnings);
            Keep(_caption);
            Keep(_conditions);

            void Keep(VisualElement e)
            {
                if (e.resolvedStyle.display == DisplayStyle.None) return;
                Rect r = e.worldBound;
                names.KeepFree(new PanelRect(r.x, r.y, r.width, r.height));
            }
        }

        /// <summary>How high the readouts of a corner that are shown now reach, from the foot of the screen.</summary>
        private float Reaches(VisualElement a, VisualElement b, VisualElement c)
        {
            float foot = Root.worldBound.yMax, top = foot;
            Look(a);
            Look(b);
            Look(c);
            return foot - top;

            void Look(VisualElement e)
            {
                if (e == null || e.resolvedStyle.display == DisplayStyle.None || !(e.worldBound.height > 1f)) return;
                // The lamps stand above the box of the instruments.
                top = Mathf.Min(top, e.worldBound.yMin - (e == _dial ? 14f : 0f));
            }
        }

        /// <summary>How far down a readout in an upper corner reaches now, from the top of the screen; 0 when it is not shown.</summary>
        private float Hangs(VisualElement e)
        {
            Rect r = e.worldBound;
            return e.resolvedStyle.display == DisplayStyle.None || !(r.width > 1f && r.height > 1f) ? 0f : r.yMax - Root.worldBound.yMin;
        }

        /// <summary>Whether a window lies over the corner the vitals stand in.</summary>
        internal bool InCorner(Rect window, Rect screen)
        {
            if (!_row && _vitals.worldBound.height > 1f) _fullHeight = _vitals.worldBound.height;
            return window.width > 0f && window.Overlaps(new Rect(screen.xMin, screen.yMax - 18f - _fullHeight, 330f, _fullHeight));
        }

        /// <summary>How far in from the right the minimap reaches, or 0 where a window lies over it.</summary>
        internal float MapStands(Rect window, Rect screen)
        {
            Rect map = Minimap.Root.worldBound;
            if (!(map.width > 1f) || Minimap.Root.resolvedStyle.display == DisplayStyle.None || map.Overlaps(window)) return 0f;
            return screen.xMax - map.xMin;
        }

        /// <summary>Lays the readouts out for a window over <paramref name="window"/> (empty: none).</summary>
        internal void SetWindow(Rect window, Rect screen, in WindowFoot foot, bool messagesBelow)
        {
            _behind = InCorner(window, screen) && !foot.Vitals;
            _mapGoes = window.width > 0f && messagesBelow && !foot.Map;
            if (_row != foot.Vitals)
            {
                _row = !_row;
                UiKit.SetClass(_vitals, "hud-vitals--row", _row);
                // Only the bars: the rest is in the window, and takes no room here.
                foreach (VisualElement e in _vitals.Children())
                {
                    if (e is Bar) continue;
                    e.style.position = _row ? Position.Absolute : new StyleEnum<Position>(StyleKeyword.Null);
                    e.style.visibility = _row ? Visibility.Hidden : new StyleEnum<Visibility>(StyleKeyword.Null);
                }
                _readoutAt = 0f;
            }
            IStyle s = _vitals.style;
            if (_row)
            {
                s.left = window.xMin - screen.xMin;
                s.width = foot.VitalsWidth;
                s.bottom = foot.VitalsBottom;
            }
            else s.left = s.width = s.bottom = StyleKeyword.Null;
            if (window.width > 0f) return;
            foreach (VisualElement e in Root.Children()) e.style.visibility = StyleKeyword.Null;
        }

        /// <summary>
        /// Hides every readout the open window lies over, whole; also those that come up while it is open. The line of the gamepad
        /// (<paramref name="pad"/>) stands where the row of slots does.
        /// </summary>
        internal void Clear(Rect window, bool pad)
        {
            Rect all = Root.worldBound;
            for (int i = 0; i < Root.childCount; i++)
            {
                VisualElement e = Root[i];
                Rect r = e.worldBound;
                // The edges of the screen that redden or darken are no readouts.
                if (r.width >= all.width - 1f && r.height >= all.height - 1f) continue;
                bool hide = e == _vitals ? _behind
                    : e == _hotbarRow ? pad || _row || r.Overlaps(window)
                    : e == Minimap.Root ? _row || _mapGoes || r.Overlaps(window)
                    : r.width > 0f && r.Overlaps(window);
                Visibility want = hide ? Visibility.Hidden : Visibility.Visible;
                if (e.style.visibility != want) e.style.visibility = want;
            }
        }

        // Five bars side by side have room for a word and a number each.
        private void RowReadouts(SurvivalState v)
        {
            _health.Set(v.Health / v.MaxHealth, $"Health {v.Health:0}");
            _stamina.Set(v.Stamina / v.MaxStamina, $"Stamina {v.Stamina:0}");
            _hunger.Set(v.Hunger / 100f, $"Food {v.Hunger:0}%");
            _thirst.Set(v.Thirst / 100f, $"Water {v.Thirst:0}%");
            _warmth.Set(v.Warmth / 100f, $"Warmth {v.Warmth:0}%");
        }
    }
}
