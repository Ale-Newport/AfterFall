using System;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    public sealed partial class SettingsWindow
    {
        partial void SoundSettings(AppSettings s)
        {
            Volume("Effects volume (blows, shots, doors, steps)", s.EffectsVolume, v => s.EffectsVolume = v);
            Volume("Voices volume (infected and people)", s.VoicesVolume, v => s.VoicesVolume = v);
            Volume("Vehicles volume", s.VehiclesVolume, v => s.VehiclesVolume = v);
            Volume("Ambience volume (wind, rain, birds, city)", s.AmbienceVolume, v => s.AmbienceVolume = v);
            Volume("Tension music volume (0 = off)", s.MusicVolume, v => s.MusicVolume = v);
            Volume("Radio volume", s.RadioVolume, v => s.RadioVolume = v);
            Volume("Interface volume", s.InterfaceVolume, v => s.InterfaceVolume = v);
        }

        private void Volume(string label, float value, Action<float> set)
        {
            var slider = _body.Put(new Slider(label, 0f, 1f) { fill = true, value = value });
            slider.RegisterValueChangedCallback(e => { set(e.newValue); Apply(); });
        }
    }
}
