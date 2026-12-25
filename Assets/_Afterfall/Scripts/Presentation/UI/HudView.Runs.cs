using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>The small sign in the corner while an autosave is written.</summary>
    public sealed partial class HudView
    {
        private Label _saving;

        partial void BuildRuns()
        {
            _saving = Root.Put(UiKit.Text("Saving…", "hud-saving"));
            UiKit.Show(_saving, false);
        }

        partial void RefreshRuns(bool visible) => UiKit.Show(_saving, _gc.ShowSaving);
    }
}
