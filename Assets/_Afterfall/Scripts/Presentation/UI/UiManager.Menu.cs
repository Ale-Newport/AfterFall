using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>What lies between the menu and the world: the soft dark side under the buttons, and the fades in and out.</summary>
    public sealed partial class UiManager
    {
        private const float CoverSeconds = 0.35f, CurtainSeconds = 0.8f;

        private VisualElement _curtain;
        private Texture2D _shade;
        private float _curtainLeft;

        /// <summary>The main menu, or one of its pages, has the screen.</summary>
        internal bool OnMainMenu => _mainMenu != null && Game == null;

        /// <summary>The menu's column of buttons, or the page that took its place.</summary>
        internal VisualElement MenuPage => _mainMenu != null && _mainMenu.childCount > 0 ? _mainMenu[_mainMenu.childCount - 1] : null;

        /// <summary>A shade that is nearly black at the left edge and gone past the middle, with a touch of it along the top and bottom.</summary>
        internal VisualElement MenuShade()
        {
            if (_shade == null) _shade = DrawShade();
            VisualElement e = UiKit.Div("layer", "menu-shade");
            e.pickingMode = PickingMode.Ignore;
            e.style.backgroundImage = new StyleBackground(_shade);
            e.style.backgroundSize = new BackgroundSize(new Length(100f, LengthUnit.Percent), new Length(100f, LengthUnit.Percent));
            return e;
        }

        private static Texture2D DrawShade()
        {
            const int w = 256, h = 64;
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w, v = Mathf.Abs((y + 0.5f) / h * 2f - 1f);
                    float side = 0.9f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.62f, u)));
                    float edge = 0.42f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, v));
                    float clear = (1f - side) * (1f - edge);
                    pixels[y * w + x] = new Color32(8, 9, 10, (byte)Mathf.RoundToInt(255f * (1f - clear)));
                }
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "Menu shade", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels32(pixels);
            t.Apply(false, true);
            return t;
        }

        /// <summary>Keeps the menu in step with the view behind it, and lets the curtain of a finished loading page go.</summary>
        private void UpdateMenu()
        {
            if (_mainMenu != null)
            {
                Toggle(_mainMenu, "menu-bg--side", App.LivingMenu);
                Toggle(_mainMenu, "menu-bg--alive", App.BackdropReady);
                // An open window has the screen to itself.
                Toggle(_mainMenu, "menu-bg--behind", _window != null);
            }
            if (_curtainLeft <= 0f) return;
            // A long first frame of the world must not swallow the fade.
            _curtainLeft -= Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _curtain.style.opacity = Mathf.SmoothStep(0f, 1f, _curtainLeft / CurtainSeconds);
            if (_curtainLeft <= 0f) UiKit.Show(_curtain, false);
        }

        private static void Toggle(VisualElement e, string cls, bool on)
        {
            if (e.ClassListContains(cls) != on) UiKit.SetClass(e, cls, on);
        }

        private void BuildCurtain()
        {
            _curtain = UiKit.Div("layer", "curtain");
            _curtain.pickingMode = PickingMode.Ignore;
            UiKit.Show(_curtain, false);
            _menuLayer.Add(_curtain);
        }

        private void DropCurtain()
        {
            _curtainLeft = CurtainSeconds;
            _curtain.style.opacity = 1f;
            UiKit.Show(_curtain, true);
        }

        /// <summary>Fades the loading page in over whatever is on the screen.</summary>
        internal IEnumerator CoverWithLoading()
        {
            for (float t = 0f; t < CoverSeconds; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f))
            {
                _loading.style.opacity = t / CoverSeconds;
                yield return null;
            }
            _loading.style.opacity = StyleKeyword.Null;
        }
    }
}
