using Afterfall.Domain.Survival;
using Afterfall.Domain.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    // The survivor's condition as a column of small icons beside the vitals: the plate's colour says how bad it is, it pulses
    // when that changes and shows its name for a moment, and the pointer over it tells what helps. And the edges of the
    // screen that close in with panic.
    public sealed partial class HudView
    {
        /// <summary>One icon: built once, shown while its level is above 0.</summary>
        private sealed class ConditionPlate
        {
            public VisualElement Row, Plate;
            public Label Name;
            public ConditionIcon Icon;
            public int Level;
            public float ChangedAt = -100f;
            public bool Pulsing, Named;
        }

        private const float PulseSeconds = 1.1f, NameSeconds = 5f;

        /// <summary>The plate colour of a level, 1 mild to 4 grave.</summary>
        internal static Color SeverityColor(int level) => Severity[Mathf.Clamp(level, 0, 4)];

        private static readonly Color[] Severity =
        {
            Color.clear, new Color(0.34f, 0.36f, 0.3f, 0.92f), new Color(0.62f, 0.45f, 0.12f, 0.94f), new Color(0.74f, 0.29f, 0.09f, 0.95f), new Color(0.7f, 0.07f, 0.07f, 0.97f)
        };

        private readonly ConditionPlate[] _plates = new ConditionPlate[ConditionIcons.Count];
        private VisualElement _conditions, _panicEdge;
        private float _panicShown;
        private bool _conditionRead;

        /// <summary>The level shown for an icon now (0: not shown), for the scripted tour.</summary>
        public int ShownLevel(ConditionIcon icon) => _plates[(int)icon]?.Level ?? 0;

        partial void BuildCondition()
        {
            _panicEdge = UiKit.Div("layer");
            _panicEdge.pickingMode = PickingMode.Ignore;
            _panicEdge.style.backgroundImage = new StyleBackground(EdgeTexture());
            _panicEdge.style.backgroundSize = new StyleBackgroundSize(new BackgroundSize(Length.Percent(100), Length.Percent(100)));
            UiKit.Show(_panicEdge, false);
            Root.Insert(0, _panicEdge);

            _conditions = Root.Put(UiKit.Div("hud-conditions"));
            _conditions.pickingMode = PickingMode.Ignore;
            for (int i = 0; i < _plates.Length; i++)
            {
                var icon = (ConditionIcon)i;
                var plate = new ConditionPlate { Icon = icon, Row = _conditions.Put(UiKit.Div("row", "hud-condition-row")) };
                plate.Row.pickingMode = PickingMode.Ignore;
                plate.Plate = plate.Row.Put(UiKit.Div("hud-condition"));
                plate.Plate.Add(UiKit.GlyphIcon(ConditionIcons.Glyph(icon), "icon-32"));
                plate.Plate.RegisterCallback<PointerEnterEvent>(e => _ui.ShowTooltip($"{ConditionIcons.Name(plate.Icon, plate.Level)}\n{ConditionIcons.Hint(plate.Icon, plate.Level)}", e.position));
                plate.Plate.RegisterCallback<PointerLeaveEvent>(_ => _ui.HideTooltip());
                plate.Name = plate.Row.Put(UiKit.Text("", "hud-condition-name"));
                plate.Name.pickingMode = PickingMode.Ignore;
                UiKit.Show(plate.Row, false);
                UiKit.Show(plate.Name, false);
                _plates[i] = plate;
            }
        }

        partial void ReadoutCondition()
        {
            PlayerState p = _gc.Session.Player;
            GameSettings settings = _gc.Session.World.Settings;
            float carried = _gc.Session.CarriedWeight, now = Time.unscaledTime;
            foreach (ConditionPlate plate in _plates)
            {
                int level = ConditionIcons.Level(plate.Icon, p, settings, carried);
                if (level == plate.Level) continue;
                if (level > 0)
                {
                    plate.Plate.style.backgroundColor = Severity[level];
                    plate.Name.text = ConditionIcons.Name(plate.Icon, level);
                    // Getting better is quiet, and so is what a loaded game begins with; getting worse asks to be seen.
                    if (level > plate.Level && _conditionRead) plate.ChangedAt = now;
                }
                UiKit.Show(plate.Row, level > 0);
                plate.Level = level;
            }
            _conditionRead = true;
        }

        partial void RefreshCondition(bool visible)
        {
            float now = Time.unscaledTime;
            foreach (ConditionPlate plate in _plates)
            {
                if (plate.Level == 0) continue;
                float age = now - plate.ChangedAt;
                bool named = age < NameSeconds;
                if (named != plate.Named)
                {
                    plate.Named = named;
                    UiKit.Show(plate.Name, named);
                }
                bool pulse = age < PulseSeconds || plate.Level >= 4;
                if (!pulse && !plate.Pulsing) continue;
                plate.Pulsing = pulse;
                float k = age < PulseSeconds ? Mathf.Abs(Mathf.Sin(age / PulseSeconds * Mathf.PI * 2f)) * 0.35f * (1f - age / PulseSeconds)
                    : pulse ? (0.5f + 0.5f * Mathf.Sin(now * 4f)) * 0.09f : 0f;
                plate.Plate.style.scale = new Scale(new Vector2(1f + k, 1f + k));
            }

            float panic = _gc.Session.Player.Condition?.Panic ?? 0f;
            float want = visible ? Mathf.InverseLerp(ConditionRules.PanicSteps[1] - 5f, 100f, panic) * _ui.App.Settings.PanicEffects : 0f;
            _panicShown = Mathf.MoveTowards(_panicShown, want, Time.unscaledDeltaTime * 1.5f);
            bool edge = _panicShown > 0.01f;
            UiKit.Show(_panicEdge, edge);
            if (!edge) return;
            float beat = Mathf.Exp(-(Time.time - _gc.HeartbeatTime) * 5f);
            _panicEdge.style.opacity = _panicShown * (0.6f + 0.3f * beat);
        }

        private static Texture2D _edge;

        /// <summary>Clear in the middle and dark towards the edges.</summary>
        private static Texture2D EdgeTexture()
        {
            if (_edge != null) return _edge;
            const int size = 96;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(u * u * 0.85f + v * v * 0.85f);
                    px[y * size + x] = new Color32(12, 4, 6, (byte)(255f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.2f, d))));
                }
            _edge = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "panic edge", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            _edge.SetPixels32(px);
            _edge.Apply(false, true);
            return _edge;
        }
    }
}
