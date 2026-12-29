using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>What can be done here: a short line for each key, right of the crosshair and clear of the survivor.</summary>
    public sealed partial class HudView
    {
        /// <summary>With this many keys (at the wheel) they stand in a row above the quick slots.</summary>
        private const int RowOfKeys = 5;

        private sealed class PromptRow
        {
            public VisualElement Root, Track, Fill;
            public Label Key, Text;
        }

        private VisualElement _prompt;
        private readonly List<PromptRow> _promptRows = new List<PromptRow>();
        private readonly List<PromptLine> _promptLines = new List<PromptLine>();
        private string _promptShown = "";
        private float _promptLeft = PromptPlace.Usual;

        private void BuildPrompt()
        {
            _prompt = Root.Put(UiKit.Div("hud-prompt"));
            _prompt.pickingMode = PickingMode.Ignore;
            UiKit.Show(_prompt, false);
        }

        private void RefreshPrompt(string prompt)
        {
            prompt = _gc.Input.Hint(prompt) ?? "";
            if (prompt.Length > 0) BesideThePerson();
            if (prompt == _promptShown) return;
            _promptShown = prompt;
            PromptText.Split(prompt, _promptLines);
            int keys = 0;
            for (int i = 0; i < _promptLines.Count; i++)
            {
                if (i == _promptRows.Count) _promptRows.Add(NewRow());
                PromptRow row = _promptRows[i];
                PromptLine line = _promptLines[i];
                bool action = line.Kind == PromptKind.Action;
                if (action) keys++;
                row.Key.text = line.Key;
                UiKit.Show(row.Key, action);
                row.Text.text = line.Text;
                UiKit.SetClass(row.Root, "prompt-line--whole", action && line.Progress < 0f);
                UiKit.SetClass(row.Text, "prompt-title", line.Kind == PromptKind.Title);
                UiKit.SetClass(row.Text, "prompt-note", line.Kind == PromptKind.Note);
                UiKit.Show(row.Track, line.Progress >= 0f);
                if (line.Progress >= 0f) row.Fill.style.width = Length.Percent(line.Progress * 100f);
                UiKit.Show(row.Root, true);
            }
            for (int i = _promptLines.Count; i < _promptRows.Count; i++) UiKit.Show(_promptRows[i].Root, false);
            UiKit.SetClass(_prompt, "hud-prompt--row", keys >= RowOfKeys);
            UiKit.SetClass(_caption, "hud-caption--up", keys >= RowOfKeys);
            UiKit.Show(_prompt, _promptLines.Count > 0);
        }

        /// <summary>Who is spoken to stays in sight: the box moves to the right of them.</summary>
        private void BesideThePerson()
        {
            float edge = 0f, wide = Root.worldBound.width;
            if (_gc.PersonAhead is Vector3 chest)
            {
                Camera cam = _gc.CameraRig.Camera;
                Vector3 shoulder = cam.WorldToViewportPoint(chest + cam.transform.right * 0.45f);
                if (shoulder.z > 0f) edge = shoulder.x;
            }
            float left = PromptPlace.Left(edge, _promptLeft, wide > 1f ? PromptPlace.Widest / wide : 0f);
            if (left == _promptLeft) return;
            _promptLeft = left;
            // The row of keys at the wheel has a place of its own, and nobody is spoken to from there.
            _prompt.style.left = left > PromptPlace.Usual ? new StyleLength(Length.Percent(left * 100f)) : new StyleLength(StyleKeyword.Null);
        }

        private PromptRow NewRow()
        {
            var row = new PromptRow { Root = _prompt.Put(UiKit.Div("prompt-line")) };
            VisualElement words = row.Root.Put(UiKit.Div("prompt-words"));
            row.Key = words.Put(UiKit.Text("", "prompt-key"));
            row.Text = words.Put(UiKit.Text("", "prompt-text"));
            row.Track = row.Root.Put(UiKit.Div("prompt-track"));
            row.Fill = row.Track.Put(UiKit.Div("prompt-fill"));
            return row;
        }
    }
}
