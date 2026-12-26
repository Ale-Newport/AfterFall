using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>The small sign beside the clock while an autosave is written, and the lines of keys at the top of the screen.</summary>
    public sealed partial class HudView
    {
        // Written with the default keys; the device in use changes them.
        private const string KeyFlight = "WASD · [Space] / [C] up, down · [Shift] boost · wheel speed · F7 land";
        private const string PadFlight = "WASD fly · [Space] up · [C] down · [Shift] boost · hold [LB], right stick speed · F7 land";
        private const string KeyStrategic = "STRATEGIC VIEW — Tab to return · LMB select · WASD pan · Q/E rotate · wheel zoom";
        private const string PadStrategic = "STRATEGIC VIEW — [Esc] return · LMB select · WASD pan · right stick turn · triggers zoom · D-pad panel";

        private Label _saving, _placeKeys;

        partial void BuildRuns()
        {
            _saving = UiKit.Text("Saving…", "hud-saving");
            _clock.parent.Insert(0, _saving);
            UiKit.Show(_saving, false);
        }

        partial void RefreshRuns(bool visible) => UiKit.Show(_saving, _gc.ShowSaving);
    }
}
