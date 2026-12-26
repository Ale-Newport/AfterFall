using System.Collections.Generic;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>Reads how a window was really laid out, for <see cref="PanelCheck"/>.</summary>
    public static class PanelProbe
    {
        /// <summary>Everything wrong with the layout of what <paramref name="root"/> shows now.</summary>
        public static List<string> Check(VisualElement root) => PanelCheck.Find(Read(root), Of(root.panel.visualTree.worldBound));

        /// <summary>The share of the height of <paramref name="root"/> that its largest empty band takes.</summary>
        public static float Bare(VisualElement root) => PanelCheck.Bare(Read(root));

        /// <summary>The texts under <paramref name="root"/> that ask for a click or name the Esc key, which the gamepad has not. Tables of keys may.</summary>
        public static List<string> ForTheMouse(VisualElement root)
        {
            var wrong = new List<string>();
            void Look(VisualElement e)
            {
                if (e.resolvedStyle.display == DisplayStyle.None || e.ClassListContains("keys-row") || e.ClassListContains("binding-cell")) return;
                if (e is TextElement t && PanelCheck.ForTheMouse(t.text)) wrong.Add($"with the gamepad it still says {Quoted(t.text)}");
                foreach (VisualElement child in e.hierarchy.Children()) Look(child);
            }
            Look(root);
            return wrong;
        }

        /// <summary>Which readouts under <paramref name="layer"/> a window covers in part.</summary>
        public static List<string> Beside(VisualElement layer, VisualElement window) => PanelCheck.Beside(Read(layer, window), Of(window.worldBound));

        /// <summary>Which texts and controls of a window the messages of <paramref name="layer"/> lie over.</summary>
        public static List<string> Under(VisualElement window, VisualElement layer) => PanelCheck.Under(Read(window), Read(layer));

        /// <summary>Which readouts and messages of these layers lie over each other.</summary>
        public static List<string> Apart(params VisualElement[] layers)
        {
            var boxes = new List<PanelBox> { new PanelBox { Kind = PanelKind.Frame, Name = "the screen", Parent = -1, Place = Of(layers[0].panel.visualTree.worldBound) } };
            foreach (VisualElement layer in layers) Read(layer, 0, boxes, null);
            return PanelCheck.Overlaps(boxes);
        }

        /// <param name="without">A part to leave out: a panel is not one of the readouts beside it.</param>
        public static List<PanelBox> Read(VisualElement root, VisualElement without = null)
        {
            var boxes = new List<PanelBox>();
            Read(root, -1, boxes, without);
            return boxes;
        }

        private static PanelRect Of(Rect r) => new PanelRect(r.x, r.y, r.width, r.height);

        private static void Read(VisualElement e, int parent, List<PanelBox> into, VisualElement without)
        {
            IResolvedStyle s = e.resolvedStyle;
            // The grips of the lists come and go with them; pictures are drawn to their own rules.
            if (s.display == DisplayStyle.None || s.visibility == Visibility.Hidden || s.opacity <= 0.01f || e is Scroller || e == without) return;
            var b = new PanelBox { Parent = parent, Place = Of(e.worldBound), Ink = Of(e.worldBound) };
            bool leaf = false, take = true;
            if (e is ItemSlot slot)
            {
                b.Kind = PanelKind.Slot;
                b.Name = $"slot {slot.Index + 1}";
                b.NeedsWidth = b.NeedsHeight = 44f;
                leaf = true;
            }
            else if (e is ScrollView list)
            {
                b.Kind = PanelKind.List;
                b.Name = "the list" + Known(e);
                b.Place = Of(list.contentViewport.worldBound);
                b.Content = Of(list.contentContainer.worldBound);
                b.ScrollsAcross = list.mode != ScrollViewMode.Vertical;
                b.ScrollsDown = list.mode != ScrollViewMode.Horizontal;
                into.Add(b);
                int at = into.Count - 1;
                foreach (VisualElement child in list.contentContainer.hierarchy.Children()) Read(child, at, into, without);
                return;
            }
            else if (e.ClassListContains("map-viewport") || e.ClassListContains("minimap-disc") || e is Image)
            {
                b.Kind = PanelKind.Control;
                b.Name = "the picture" + Known(e);
                b.Picture = true;
                leaf = true;
            }
            else if (e.ClassListContains("unity-toggle__input"))
            {
                // Beside a long text the box can lose all of its width, and with it what there is to click.
                b.Kind = PanelKind.Control;
                b.Name = "the tick box";
                b.NeedsWidth = b.NeedsHeight = 20f;
                leaf = true;
            }
            else if (e is TextElement text)
            {
                bool button = e is Button;
                b.Kind = button ? PanelKind.Control : PanelKind.Text;
                if (string.IsNullOrEmpty(text.text))
                {
                    if (!button) return;
                    b.Name = "a button" + Known(e);
                }
                else
                {
                    b.Name = Quoted(text.text);
                    Measure(text, ref b);
                }
                b.Floats = !button && s.position == Position.Absolute;
            }
            else if (e is Bar || e.ClassListContains("unity-base-field") || e is BaseVerticalCollectionView)
            {
                b.Kind = PanelKind.Control;
                b.Name = (e is Bar ? "a bar" : e is BaseVerticalCollectionView ? "a list" : "a field") + Known(e);
                b.NeedsHeight = e is Bar ? 12f : 20f;
                // What is typed scrolls inside its field.
                leaf = e is TextField;
            }
            else
            {
                b.Kind = PanelKind.Frame;
                b.Name = parent < 0 ? "the window" : "the panel" + Known(e);
                take = parent < 0 || s.backgroundColor.a > 0.02f && e.childCount > 0 || s.borderLeftWidth > 0f && s.borderRightWidth > 0f && s.borderLeftColor.a > 0.02f;
            }
            int here = parent;
            if (take)
            {
                into.Add(b);
                here = into.Count - 1;
            }
            if (leaf) return;
            foreach (VisualElement child in e.hierarchy.Children()) Read(child, here, into, without);
        }

        /// <summary>How much room the letters need, and where in their box they are.</summary>
        private static void Measure(TextElement t, ref PanelBox b)
        {
            IResolvedStyle s = t.resolvedStyle;
            Rect inside = t.contentRect;
            bool wraps = s.whiteSpace == WhiteSpace.Normal || s.whiteSpace == WhiteSpace.PreWrap;
            // The layout rounds to whole pixels, the text does not: a line may be up to a pixel wider than its box and still be one line.
            float pixel = 1f / Mathf.Max(0.1f, t.scaledPixelsPerPoint);
            Vector2 size = t.MeasureTextSize(t.text, inside.width + pixel, wraps ? VisualElement.MeasureMode.AtMost : VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined);
            // The empty edge above and below the letters may go; the letters may not. A button keeps a little of it.
            b.NeedsHeight = size.y - pixel + (t is Button ? 3f : 0f);
            // Three dots say that there is more; the row says the rest elsewhere.
            if (s.textOverflow != TextOverflow.Ellipsis) b.NeedsWidth = size.x - pixel;
            string anchor = s.unityTextAlign.ToString();
            float free = inside.width - size.x, room = inside.height - size.y;
            float x = anchor.EndsWith("Left", System.StringComparison.Ordinal) ? 0f : anchor.EndsWith("Right", System.StringComparison.Ordinal) ? free : free * 0.5f;
            float y = anchor.StartsWith("Upper", System.StringComparison.Ordinal) ? 0f : anchor.StartsWith("Lower", System.StringComparison.Ordinal) ? room : room * 0.5f;
            if (s.textOverflow == TextOverflow.Ellipsis && free < 0f)
            {
                x = 0f;
                size.x = inside.width;
            }
            b.Ink = Of(t.LocalToWorld(new Rect(inside.x + x, inside.y + y, size.x, size.y)));
            // A text on a plate of its own covers as much as the plate does.
            if (s.backgroundColor.a > 0.3f && size.y <= t.layout.height + pixel) b.Ink = b.Place;
        }

        private static string Quoted(string text)
        {
            string one = text.Replace('\n', ' ');
            return "'" + (one.Length > 40 ? one.Substring(0, 38) + "…" : one) + "'";
        }

        /// <summary>The class that says what an element is, to find it again.</summary>
        private static string Known(VisualElement e)
        {
            foreach (string c in e.GetClasses())
                if (!c.StartsWith("unity-", System.StringComparison.Ordinal) && c != "row" && c != "col" && c != "grow" && c != "layer") return " ." + c;
            return e.name.Length > 0 && !e.name.StartsWith("unity-", System.StringComparison.Ordinal) ? " #" + e.name : "";
        }
    }
}
