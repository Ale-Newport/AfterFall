using System.Collections.Generic;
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
            List<string> names = scales.Select(f => f >= 1f ? "Full" : $"{Mathf.RoundToInt(f * 100f)} %, scaled up and sharpened").ToList();
            int now = 0;
            for (int i = 1; i < scales.Length; i++)
                if (Mathf.Abs(scales[i] - s.SceneScale) < Mathf.Abs(scales[now] - s.SceneScale)) now = i;
            var scale = _body.Put(new DropdownField("3D resolution", names, now));
            scale.RegisterValueChangedCallback(e => { s.SceneScale = scales[Mathf.Max(0, names.IndexOf(e.newValue))]; Apply(); });

            var brightness = _body.Put(new Slider("Brightness", AppSettings.Darkest, AppSettings.Brightest) { fill = true, value = s.Brightness });
            brightness.RegisterValueChangedCallback(e => { s.Brightness = e.newValue; Apply(); });
        }
    }
}
