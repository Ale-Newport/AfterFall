using System.Collections.Generic;
using Afterfall.Domain.Events;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>Choosing keys and buttons. A key that already does something else is only taken after asking.</summary>
    public sealed partial class SettingsWindow
    {
        partial void RunsSettings(AppSettings s)
        {
            var pad = _body.Put(new Slider("Controller sensitivity", 0.2f, 3f) { fill = true, value = s.PadSensitivity });
            pad.RegisterValueChangedCallback(e => { s.PadSensitivity = e.newValue; Apply(); });
            var menu = _body.Put(new Toggle("Living main menu (a street of the game's world behind it)") { value = s.LivingMenu });
            menu.RegisterValueChangedCallback(e => { s.LivingMenu = e.newValue; Apply(); });
        }

        private void BuildBindings()
        {
            _bindings.Clear();
            GameInput input = _ui.App.Input;
            _bindings.Add(UiKit.Text("Choose a key or a button to change it. Esc gives up.", "muted"));
            string map = null;
            var rows = new Dictionary<string, (VisualElement Keys, VisualElement Pad)>();
            foreach (GameInput.Binding b in input.Bindings)
            {
                if (b.Fixed) continue;
                if (b.Slot.Map != map)
                {
                    map = b.Slot.Map;
                    rows.Clear();
                    _bindings.Add(UiKit.Text(Heading(map), "subtitle"));
                }
                if (!rows.TryGetValue(b.Label, out (VisualElement Keys, VisualElement Pad) row))
                {
                    var line = _bindings.Put(UiKit.Div("list-item"));
                    line.Add(UiKit.Text(b.Label, "grow"));
                    row = (line.Put(UiKit.Div("row", "binding-cell")), line.Put(UiKit.Div("row", "binding-cell", "binding-cell--pad")));
                    rows[b.Label] = row;
                }
                GameInput.Binding binding = b;
                Button key = null;
                key = UiKit.Btn(b.Name, () => Choose(binding, key), "btn--small", "binding-key");
                GameInput.Binding other = input.ClashOf(b);
                if (other != null)
                {
                    key.AddToClassList("binding-key--clash");
                    key.text = $"{b.Name} (also {other.Label.ToLowerInvariant()})";
                }
                (b.Pad ? row.Pad : row.Keys).Add(key);
            }
        }

        private static string Heading(string map)
        {
            switch (map)
            {
                case "Global": return "Anywhere";
                case "Player": return "On foot and at the wheel";
                case "Tactical": return "Strategic view";
                default: return "Windows";
            }
        }

        private void Choose(GameInput.Binding b, Button key)
        {
            GameInput input = _ui.App.Input;
            string old = b.Name;
            key.text = b.Pad ? "press a button…" : "press a key…";
            input.Listen(b, path =>
            {
                key.text = old;
                if (path == null) return;
                GameInput.Binding had = input.TakenBy(b, path);
                if (had == null)
                {
                    input.Bind(b, path);
                    BuildBindings();
                    return;
                }
                if (had.Fixed)
                {
                    _ui.Toast("The arrow keys always move the survivor. Choose another key.", Severity.Warning);
                    return;
                }
                _ui.Ask($"{had.Name} is taken", $"{had.Name} is for “{had.Label}”. Exchange them? Then “{b.Label}” is {had.Name} and “{had.Label}” is {old}.",
                    "Exchange", () =>
                    {
                        input.Bind(b, path, had);
                        BuildBindings();
                    }, "Leave it");
            });
        }
    }
}
