using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    public sealed partial class SettingsWindow
    {
        partial void CombatSettings(AppSettings s)
        {
            var gore = _body.Put(new DropdownField("Blood in fights", new List<string> { "Full", "Reduced", "Off" }, (int)s.Gore));
            gore.RegisterValueChangedCallback(e => { s.Gore = (Gore)gore.index; Apply(); });
            var marks = _body.Put(new Toggle("Hit markers on the crosshair") { value = s.HitMarkers });
            marks.RegisterValueChangedCallback(e => { s.HitMarkers = e.newValue; Apply(); });
            var faint = _body.Put(new Toggle("Red edges and heartbeat when badly hurt") { value = s.LowHealthEffects });
            faint.RegisterValueChangedCallback(e => { s.LowHealthEffects = e.newValue; Apply(); });
            var aware = _body.Put(new Toggle("Signs over infected that notice something") { value = s.AwarenessMarkers });
            aware.RegisterValueChangedCallback(e => { s.AwarenessMarkers = e.newValue; Apply(); });
        }
    }
}
