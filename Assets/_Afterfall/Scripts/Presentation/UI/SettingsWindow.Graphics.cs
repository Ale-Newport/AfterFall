using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    public sealed partial class SettingsWindow
    {
        partial void GraphicsSettings(AppSettings s)
        {
            float[] scales = AppSettings.SceneScales;
            List<string> names = scales.Select(f => f >= 1f ? "Full" : $"{Mathf.RoundToInt(f * 100f)}%, scaled up and sharpened").ToList();
            int now = 0;
            for (int i = 1; i < scales.Length; i++)
                if (Mathf.Abs(scales[i] - s.SceneScale) < Mathf.Abs(scales[now] - s.SceneScale)) now = i;
            var scale = _body.Put(new DropdownField("3D resolution", names, now));
            scale.RegisterValueChangedCallback(e => { s.SceneScale = scales[Mathf.Max(0, names.IndexOf(e.newValue))]; Apply(); });

            Slide("Brightness", AppSettings.Darkest, AppSettings.Brightest, s.Brightness, Percent, v => s.Brightness = v);
        }

        /// <summary>A row with a slider, and at its right what it is set to.</summary>
        private void Slide(string label, float least, float most, float value, Func<float, string> shown, Action<float> set)
        {
            var slider = _body.Put(new Slider(label, least, most) { fill = true, value = value });
            var now = new Label(shown(value)) { pickingMode = PickingMode.Ignore };
            now.AddToClassList("slider-value");
            slider.Add(now);
            slider.RegisterValueChangedCallback(e =>
            {
                now.text = shown(e.newValue);
                set(e.newValue);
                Apply();
            });
        }

        private static string Percent(float v) => $"{Mathf.RoundToInt(v * 100f)}%";

        private static string Times(float v) => "×" + v.ToString("0.0", CultureInfo.InvariantCulture);
    }
}
