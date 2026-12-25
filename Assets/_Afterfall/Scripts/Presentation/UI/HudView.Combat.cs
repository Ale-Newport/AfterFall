using Afterfall.Domain.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>The fighting parts of the HUD: hit marks, where harm came from, red edges, and the rounds in and for the gun.</summary>
    public sealed partial class HudView
    {
        private CombatOverlay _combat;
        private AwarenessMarkers _awareness;
        private VisualElement _edges;
        private Label _ammo;
        private float _edgesShown = -1f;
        private int _ammoVersion = -1;
        private string _ammoGun;

        partial void BuildCombat()
        {
            // Behind everything else, so readouts stay legible.
            _edges = UiKit.Div("layer");
            _edges.pickingMode = PickingMode.Ignore;
            _edges.style.backgroundImage = new StyleBackground(EdgeTexture());
            _edges.style.unityBackgroundImageTintColor = new Color(0.62f, 0.03f, 0.02f);
            _edges.style.display = DisplayStyle.None;
            Root.Insert(0, _edges);
            _awareness = new AwarenessMarkers(_gc);
            Root.Insert(1, _awareness.Root);
            _combat = Root.Put(new CombatOverlay(_gc));
            _ammo = _equipped.parent.Put(UiKit.Text("", "hud-equipped"));
            _ammo.style.marginLeft = 14f;
            _ammo.style.unityFontStyleAndWeight = FontStyle.Bold;
            UiKit.Show(_ammo, false);
        }

        partial void RefreshCombat(bool visible)
        {
            _awareness.Refresh(visible);
            _combat.Refresh(visible);
            RefreshEdges(visible);
            RefreshAmmo();
        }

        private void RefreshEdges(bool visible)
        {
            CombatFeedback f = _gc.Feedback;
            float flash = Mathf.Clamp01(1f - (Time.time - f.HurtAt) / CombatFeedback.FlashSeconds) * Mathf.Lerp(0.25f, 0.8f, f.HurtStrength);
            float faint = f.Faint > 0f ? Mathf.Lerp(0.25f, 0.75f, f.Faint) * (0.65f + 0.35f * f.Pulse) : 0f;
            float show = visible && _gc.Settings.LowHealthEffects ? Mathf.Max(flash, faint) : 0f;
            if (show < 0.01f) show = 0f;
            if (Mathf.Abs(show - _edgesShown) < 0.004f) return;
            if (show > 0f != _edgesShown > 0f) UiKit.Show(_edges, show > 0f);
            _edgesShown = show;
            _edges.style.opacity = show;
        }

        private void RefreshAmmo()
        {
            ItemDefinition gun = _gc.Session.HeldFirearm;
            Inventory pack = _gc.Session.Player.Inventory;
            if (gun?.Id == _ammoGun && pack.Version == _ammoVersion) return;
            _ammoGun = gun?.Id;
            _ammoVersion = pack.Version;
            UiKit.Show(_ammo, gun != null);
            if (gun == null) return;
            ItemStack st = _gc.Session.Player.EquippedStack;
            int loaded = FirearmRules.Rounds(st);
            bool jammed = FirearmRules.IsJammed(st);
            _ammo.text = jammed ? "JAMMED" : $"{loaded} / {_gc.Session.CarriedRounds}";
            UiKit.SetTone(_ammo, jammed ? "bad" : loaded == 0 ? "warn" : null);
        }

        private static Texture2D _edgeTexture;

        /// <summary>Clear in the middle, solid towards the edges: one small picture for the whole screen, tinted by the style.</summary>
        private static Texture2D EdgeTexture()
        {
            if (_edgeTexture != null) return _edgeTexture;
            const int n = 96;
            _edgeTexture = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Hud edges", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = Mathf.Abs((x + 0.5f) / n * 2f - 1f), v = Mathf.Abs((y + 0.5f) / n * 2f - 1f);
                    // Rounder than a rectangle, squarer than an ellipse.
                    float d = Mathf.Pow(Mathf.Pow(u, 3f) + Mathf.Pow(v, 3f), 1f / 3f);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 1.12f, d));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            _edgeTexture.SetPixels32(px);
            _edgeTexture.Apply(false, true);
            return _edgeTexture;
        }
    }
}
