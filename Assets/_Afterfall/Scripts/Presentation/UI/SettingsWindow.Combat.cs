using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    public sealed partial class SettingsWindow
    {
        partial void CombatSettings(AppSettings s)
        {
            var marks = Root.Put(new Toggle("Hit markers on the crosshair") { value = s.HitMarkers });
            marks.RegisterValueChangedCallback(e => { s.HitMarkers = e.newValue; Apply(); });
            var faint = Root.Put(new Toggle("Red edges and heartbeat when badly hurt") { value = s.LowHealthEffects });
            faint.RegisterValueChangedCallback(e => { s.LowHealthEffects = e.newValue; Apply(); });
        }
    }
}
