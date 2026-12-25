using System;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>Typing into fields, and the questions that must be answered before going on.</summary>
    public sealed partial class UiManager
    {
        // ------------------------------------------------------------------ typing

        private const string TextFieldClass = "unity-base-text-field";
        private bool _typedLastFrame;

        /// <summary>
        /// True while the keyboard writes into a text or number field, and in the frame the field is left
        /// (the same Esc must not also close the window).
        /// </summary>
        public bool Typing => _typedLastFrame || (!UsingPad && FocusedField() != null);

        public void StopTyping() => FocusedField()?.Blur();

        private VisualElement FocusedField()
        {
            var e = _root?.panel?.focusController?.focusedElement as VisualElement;
            while (e != null && !e.ClassListContains(TextFieldClass)) e = e.parent;
            return e;
        }

        private void LateUpdate()
        {
            FollowFocus();
            // The pad only stands on a field; its buttons keep working there.
            _typedLastFrame = !UsingPad && FocusedField() != null;
        }

        // ------------------------------------------------------------------ questions

        private VisualElement _question;
        private Action _onNo;

        /// <summary>A question is on screen: the game waits for the answer.</summary>
        public bool Asking => _question != null;

        /// <summary>Asks before something that cannot be undone. Esc answers <paramref name="no"/>.</summary>
        public void Ask(string title, string text, string yes, Action onYes, string no = "Cancel", Action onNo = null)
        {
            DropQuestion();
            _onNo = onNo;
            _question = UiKit.Div("layer", "question");
            var box = _question.Put(UiKit.Div("panel", "question-box"));
            box.Add(UiKit.Text(title, "title"));
            box.Add(UiKit.Text(text, "wrap"));
            var row = box.Put(UiKit.Div("row", "question-row"));
            Button stay = row.Put(UiKit.Btn(no, CancelQuestion));
            row.Add(UiKit.Btn(yes, () =>
            {
                DropQuestion();
                onYes?.Invoke();
            }, "btn--danger"));
            _root.Insert(_root.IndexOf(_toastLayer), _question);
            // Enter on a hurried keyboard must not be the answer that destroys something.
            stay.schedule.Execute(() => stay.Focus());
        }

        public void CancelQuestion()
        {
            Action no = _onNo;
            DropQuestion();
            no?.Invoke();
        }

        private void DropQuestion()
        {
            _question?.RemoveFromHierarchy();
            _question = null;
            _onNo = null;
        }
    }
}
