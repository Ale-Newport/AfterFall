using Afterfall.Domain.Audio;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    // What the radio plays: the station for a few seconds after tuning, a song's title as it begins, and the words that are said.
    public sealed partial class HudView
    {
        private const float DialShown = 5f, TitleShown = 7f;

        private VisualElement _radio;
        private Label _radioFrom, _radioText;
        private string _radioDial = "", _radioSays = "";
        private float _dialUntil, _titleUntil;

        /// <summary>The words on the radio's panel now ("" = it is hidden); for the scripted tour.</summary>
        internal string RadioShown => _radio != null && _radio.resolvedStyle.display == DisplayStyle.Flex ? _radioFrom.text + " " + _radioText.text : "";

        partial void BuildSound()
        {
            _radio = Root.Put(UiKit.Div("panel"));
            _radio.pickingMode = PickingMode.Ignore;
            IStyle s = _radio.style;
            s.position = Position.Absolute;
            s.top = 52;
            s.left = Length.Percent(50);
            s.width = 560;
            s.marginLeft = -280;
            _radioFrom = _radio.Put(UiKit.Text("", "muted"));
            _radioText = _radio.Put(UiKit.Text("", "wrap"));
            UiKit.Show(_radio, false);
        }

        partial void RefreshSound(bool visible)
        {
            RadioPlayer radio = _gc.Audio != null ? _gc.Audio.Radio : null;
            // Nobody tunes a television: of that only the words are shown.
            bool screen = radio != null && radio.Playing == RadioPlayer.Set.Television;
            bool own = screen || (radio != null && (radio.Playing == RadioPlayer.Set.Car || radio.Playing == RadioPlayer.Set.Carried));
            string dial = screen ? "Television" : own ? radio.Dial : "", says = "";
            float now = Time.unscaledTime;
            if (dial != _radioDial)
            {
                _radioDial = dial;
                // Two stations may say the same: nothing.
                _radioSays = "";
                _dialUntil = screen ? 0f : now + DialShown;
            }
            if (own)
            {
                RadioItem item = radio.Item;
                if (item.Content == RadioContent.Speech && _gc.Settings.Captions && radio.Clip.Length > 0) says = item.Text;
                else if (item.Content == RadioContent.Song) says = item.Text;
                else if (item.Content == RadioContent.Static && !screen) says = "Nothing but noise.";
                bool title = item.Content != RadioContent.Speech;
                if (says != _radioSays)
                {
                    _radioSays = says;
                    _titleUntil = now + (title ? TitleShown : 1000f);
                    _radioFrom.text = string.IsNullOrEmpty(item.Who) || says.Length == 0 || dial.EndsWith(item.Who, System.StringComparison.Ordinal) ? dial : dial + " · " + item.Who;
                    _radioText.text = says;
                }
                if (says.Length == 0 && _radioFrom.text != dial) _radioFrom.text = dial;
            }
            else _radioSays = "";
            // News have their own panel in the same place (HudView.Outbreak.cs).
            bool show = visible && own && _bulletinShown == null && (now < _dialUntil || (says.Length > 0 && now < _titleUntil));
            UiKit.Show(_radio, show);
            if (show) UiKit.Show(_radioText, says.Length > 0);
        }
    }
}
