using System.Collections.Generic;
using System.Text;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>
    /// Shades the districts on the world map by what the survivor last saw there or heard on the radio, never by what
    /// is happening behind their back. A place they know nothing about keeps the plain map.
    /// </summary>
    internal sealed class OutbreakMapLayer : VisualElement
    {
        private const int Cells = 160;

        /// <summary>Shades reach this far from the middle of a district, and fade over the last part.</summary>
        private const float Reach = 620f, Fade = 180f;

        private readonly WorldState _world;
        private readonly OutbreakTimeline _timeline;
        private readonly Label _news, _radio;
        private double _heard = double.NaN;
        private Texture2D _shade;
        private int _drawn = -1;

        private OutbreakMapLayer(GameController gc, VisualElement side)
        {
            _world = gc.Session.World;
            _timeline = gc.Session.Outbreak;
            AddToClassList("map-layer");
            pickingMode = PickingMode.Ignore;
            side.Add(UiKit.Text("The outbreak", "subtitle"));
            _news = side.Put(UiKit.Text("", "wrap"));
            side.Add(UiKit.Text("The map is shaded by what you last saw or heard:", "muted"));
            var keys = side.Put(UiKit.Div("map-keys"));
            keys.Add(WorldMapWindow.Key(Color.clear, OutbreakWords.Label(DistrictStage.Calm) + ": no shade"));
            for (DistrictStage s = DistrictStage.Uneasy; s <= DistrictStage.Fallen; s++)
            {
                Color32 c = Shade(s);
                c.a = 255;
                keys.Add(WorldMapWindow.Key(c, OutbreakWords.Label(s)));
            }
            side.Add(UiKit.Text("Heard on the radio", "subtitle"));
            _radio = side.Put(UiKit.Text("", "wrap"));
            RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                if (_shade != null) Object.Destroy(_shade);
                _shade = null;
                _drawn = -1;
            });
        }

        /// <summary>The layer for this game, or null when it has no outbreak.</summary>
        public static OutbreakMapLayer Create(GameController gc, VisualElement side) =>
            gc.Session.Outbreak == null ? null : new OutbreakMapLayer(gc, side);

        /// <summary>Lays the shades over the map image.</summary>
        public void Place(float left, float top, float size)
        {
            style.left = left;
            style.top = top;
            style.width = size;
            style.height = size;
            Log();
            int version = 17;
            foreach (KeyValuePair<string, DistrictStage> kv in _world.Outbreak.Known) version = version * 31 + kv.Key.Length * 7 + (int)kv.Value;
            version = version * 31 + _world.Outbreak.Known.Count;
            if (version == _drawn) return;
            _drawn = version;
            Draw();
            _news.text = News();
        }

        /// <summary>The last bulletins, the newest first.</summary>
        private void Log()
        {
            List<HeardBulletin> heard = _world.Outbreak.Radio;
            double last = heard.Count == 0 ? -1 : heard[heard.Count - 1].At;
            if (last == _heard) return;
            _heard = last;
            var text = new StringBuilder();
            for (int i = heard.Count - 1; i >= 0; i--)
            {
                if (text.Length > 0) text.Append('\n');
                string when = _timeline.When(heard[i].At);
                text.Append(char.ToUpperInvariant(when[0])).Append(when, 1, when.Length - 1).Append(": ").Append(heard[i].Text);
            }
            _radio.text = text.Length == 0 ? "Nothing yet. A radio that is on, or a television with power near you, picks up the news." : text.ToString();
        }

        private static Color32 Shade(DistrictStage stage)
        {
            switch (stage)
            {
                case DistrictStage.Uneasy: return new Color32(224, 190, 60, 80);
                case DistrictStage.Evacuation: return new Color32(230, 126, 34, 105);
                case DistrictStage.Falling: return new Color32(214, 48, 36, 125);
                case DistrictStage.Fallen: return new Color32(92, 16, 18, 150);
                default: return new Color32(0, 0, 0, 0);
            }
        }

        private void Draw()
        {
            if (_shade == null)
            {
                _shade = new Texture2D(Cells, Cells, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Outbreak shades" };
                style.backgroundImage = new StyleBackground(_shade);
            }
            var pixels = new Color32[Cells * Cells];
            float step = _world.Layout.Size / Cells;
            foreach (OutbreakTimeline.Place place in _timeline.Places)
            {
                if (!_world.Outbreak.Known.TryGetValue(place.Id, out DistrictStage stage) || stage == DistrictStage.Calm) continue;
                Color32 shade = Shade(stage);
                int x0 = Mathf.Max(0, (int)((place.Center.X - Reach) / step)), x1 = Mathf.Min(Cells - 1, (int)((place.Center.X + Reach) / step));
                int z0 = Mathf.Max(0, (int)((place.Center.Z - Reach) / step)), z1 = Mathf.Min(Cells - 1, (int)((place.Center.Z + Reach) / step));
                for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float wx = (x + .5f) * step, wz = (z + .5f) * step;
                        float d = Mathf.Sqrt((wx - place.Center.X) * (wx - place.Center.X) + (wz - place.Center.Z) * (wz - place.Center.Z));
                        // Each spot belongs to its nearest district, so wards meet along a line instead of overlapping.
                        if (d > Reach || _timeline.PlaceAt(wx, wz) != place) continue;
                        Color32 c = shade;
                        c.a = (byte)(shade.a * Mathf.Clamp01((Reach - d) / Fade));
                        pixels[z * Cells + x] = c;
                    }
            }
            _shade.SetPixels32(pixels);
            _shade.Apply(false);
        }

        private string News()
        {
            var text = new StringBuilder();
            foreach (OutbreakTimeline.Place place in _timeline.Places)
            {
                if (!_world.Outbreak.Known.TryGetValue(place.Id, out DistrictStage stage)) continue;
                if (text.Length > 0) text.Append(" · ");
                text.Append(place.Name).Append(": ").Append(OutbreakWords.Label(stage));
            }
            return text.Length == 0 ? "You have heard nothing yet." : text.ToString();
        }
    }
}
