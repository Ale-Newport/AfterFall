using System.Collections.Generic;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>A window whose view moves with the stick (the map): its controls are reached with the D-pad.</summary>
    public interface IPadWindow
    {
        void PadUpdate(GameInput input, float dt, bool onControl);

        /// <summary>What the buttons do here, written with <see cref="GameInput.Name"/>, without the way out.</summary>
        string PadHelp(GameInput input);
    }

    /// <summary>
    /// Windows without a mouse. The stick, the D-pad and the arrow keys move the focus to the nearest control that way;
    /// a frame shows where it is. Lists that are rebuilt while they are open keep their place.
    /// </summary>
    public sealed partial class UiManager
    {
        private const string FieldClass = "unity-base-field";
        private const string SliderClass = "unity-base-slider";
        private const string OpenListClass = "unity-base-dropdown";
        private const float ScrollSpeed = 1100f;

        private VisualElement _ring, _resting;
        private Label _padHelp;
        private readonly List<VisualElement> _stops = new List<VisualElement>();
        private readonly List<ScrollView> _stopLists = new List<ScrollView>();
        private readonly List<FocusBox> _boxes = new List<FocusBox>();
        private VisualElement _scope;
        private Rect _stoodAt;
        private bool _stood, _steering, _tipShown;
        private bool _listWasOpen, _menuPage;
        private int _chosenAt = -1;
        private Rect _ringAt;

        /// <summary>An open drop-down list has the focus; it takes the keys, also the one that closes it.</summary>
        public bool ListOpen => _listWasOpen || FindOpenList() != null;

        private bool UsingPad => App != null && App.Input != null && App.Input.UsingPad;

        /// <summary>The left stick moves the view here, so only the D-pad moves the focus.</summary>
        private bool StickMovesView => !Asking && (WindowOpen ? _window is IPadWindow : Game != null && Game.CameraRig.TacticalActive);

        private void BuildNavigation()
        {
            // With the pad in use the hidden pointer rests wherever it was left. Over the whole screen this takes it: nothing under it lights up beside the frame.
            _resting = Layer("resting pointer", PickingMode.Position);
            UiKit.Show(_resting, false);
            _ring = UiKit.Div("focus-ring");
            _ring.pickingMode = PickingMode.Ignore;
            UiKit.Show(_ring, false);
            _root.Add(_ring);
            var foot = _root.Put(UiKit.Div("pad-foot"));
            foot.pickingMode = PickingMode.Ignore;
            _padHelp = foot.Put(UiKit.Text("", "pad-help"));
            _padHelp.pickingMode = PickingMode.Ignore;
            UiKit.Show(_padHelp, false);
            // Without a focused control these events go to the top of the panel, above the document's root.
            VisualElement top = _root.panel?.visualTree ?? _root;
            top.RegisterCallback<NavigationMoveEvent>(OnNavigate, TrickleDown.TrickleDown);
            top.RegisterCallback<NavigationSubmitEvent>(OnChoose, TrickleDown.TrickleDown);
            top.RegisterCallback<PointerDownEvent>(e => _steering = false, TrickleDown.TrickleDown);
        }

        // ------------------------------------------------------------------ what can be reached

        /// <summary>The part of the interface that has the controls now; null while the survivor has them.</summary>
        private VisualElement Scope()
        {
            if (_question != null) return _question;
            if (_loading != null && _loading.style.display != DisplayStyle.None) return null;
            if (_window != null) return _window.Root;
            if (_death != null && _death.style.display != DisplayStyle.None) return _death;
            if (_mainMenu != null && _mainMenu.style.display != DisplayStyle.None) return _mainMenu;
            // The strategic view belongs to the mouse and the keys that move it; the pad reaches its panel with the D-pad.
            return UsingPad && Game != null && Game.CameraRig.TacticalActive ? _tactical?.Root : null;
        }

        private static bool IsStop(VisualElement e) =>
            e is Button || e is ItemSlot || e is BaseVerticalCollectionView || e.ClassListContains(UiKit.ReadingClass) || (e.ClassListContains(FieldClass) && e.focusable);

        /// <summary>The control that contains the focused element, seen from the whole window.</summary>
        private static VisualElement StopOf(VisualElement e, VisualElement scope)
        {
            VisualElement found = null;
            for (; e != null && e != scope; e = e.hierarchy.parent)
                if (IsStop(e)) found = e;
            return found;
        }

        private VisualElement Focused(VisualElement scope)
        {
            var e = _root.panel?.focusController?.focusedElement as VisualElement;
            return e != null && scope != null && scope.Contains(e) ? StopOf(e, scope) : null;
        }

        /// <summary>
        /// Whether the player is going through the rows of a list, which then must not change places: with the pointer over it, or with
        /// the pad or the arrow keys on it.
        /// </summary>
        internal bool Browses(BaseVerticalCollectionView list, bool pointerOver)
        {
            // A pointer that was left lying there while the pad is used means nothing.
            if (!UsingPad && pointerOver) return true;
            return (UsingPad || _steering) && _root.panel?.focusController?.focusedElement is VisualElement e && (e == list || list.Contains(e));
        }

        private void Collect(VisualElement scope)
        {
            _stops.Clear();
            _stopLists.Clear();
            _boxes.Clear();
            Rect all = _root.worldBound;
            Collect(scope, null, 0, all);
        }

        private void Collect(VisualElement e, ScrollView inside, int list, Rect seen)
        {
            if (e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.visibility == Visibility.Hidden) return;
            if (IsStop(e))
            {
                Rect r = e.worldBound;
                if (!e.enabledInHierarchy || !(r.width > 1f) || !(r.height > 1f)) return;
                _stops.Add(e);
                _stopLists.Add(inside);
                var box = new FocusBox(r.x, r.y, r.width, r.height, list, !seen.Overlaps(r));
                _boxes.Add(inside != null ? box.In(seen.xMin, seen.yMin, seen.xMax, seen.yMax) : box);
                return;
            }
            if (e is ScrollView scroll)
            {
                Rect port = scroll.contentViewport.worldBound;
                Rect shown = Rect.MinMaxRect(Mathf.Max(port.xMin, seen.xMin), Mathf.Max(port.yMin, seen.yMin), Mathf.Min(port.xMax, seen.xMax), Mathf.Min(port.yMax, seen.yMax));
                int id = _stops.Count + 1;
                VisualElement content = scroll.contentContainer;
                for (int i = 0; i < content.childCount; i++) Collect(content[i], scroll, id, shown);
                return;
            }
            for (int i = 0; i < e.hierarchy.childCount; i++) Collect(e.hierarchy[i], inside, list, seen);
        }

        // ------------------------------------------------------------------ moving

        private void OnNavigate(NavigationMoveEvent e)
        {
            if (FindOpenList() != null) return;
            VisualElement scope = Scope();
            bool typing = FocusedField() != null;
            if (scope == null)
            {
                // Walking must not wander through the HUD's controls; a field being typed in keeps its own keys.
                if (!typing) Swallow(e);
                return;
            }
            FocusFinder.Way way;
            switch (e.direction)
            {
                case NavigationMoveEvent.Direction.Up: way = FocusFinder.Way.Up; break;
                case NavigationMoveEvent.Direction.Down: way = FocusFinder.Way.Down; break;
                case NavigationMoveEvent.Direction.Left: way = FocusFinder.Way.Left; break;
                case NavigationMoveEvent.Direction.Right: way = FocusFinder.Way.Right; break;
                default: return;
            }
            if (typing && !UsingPad) return;
            Swallow(e);
            if (App.Input.Listening || (UsingPad && !SteersFocus())) return;
            _steering = true;
            VisualElement now = Focused(scope);
            if (now != null && Adjust(now, way)) return;
            Step(scope, now, way);
        }

        /// <summary>Whether this push of the pad is meant for the focus: not the right stick (it scrolls), nor a stick that moves the view.</summary>
        private bool SteersFocus()
        {
            Gamepad pad = Gamepad.current;
            if (pad == null) return true;
            if (App.Input.PadShifted) return false;
            if (pad.dpad.ReadValue().sqrMagnitude > 0.1f) return true;
            return !StickMovesView && pad.leftStick.ReadValue().sqrMagnitude >= pad.rightStick.ReadValue().sqrMagnitude;
        }

        /// <summary>Sliders are set sideways, and rows of a long list are chosen up and down, before the focus moves on.</summary>
        private static bool Adjust(VisualElement stop, FocusFinder.Way way)
        {
            bool sideways = way == FocusFinder.Way.Left || way == FocusFinder.Way.Right;
            int step = way == FocusFinder.Way.Right || way == FocusFinder.Way.Down ? 1 : -1;
            if (sideways && stop is Slider slider)
            {
                slider.value = Mathf.Clamp(slider.value + step * (slider.highValue - slider.lowValue) / 20f, slider.lowValue, slider.highValue);
                return true;
            }
            if (sideways && stop is SliderInt whole)
            {
                whole.value = Mathf.Clamp(whole.value + step, whole.lowValue, whole.highValue);
                return true;
            }
            if (!sideways && stop is BaseVerticalCollectionView list && list.itemsSource != null)
            {
                int row = list.selectedIndex + step;
                if (row < 0 || row >= list.itemsSource.Count) return false;
                list.SetSelection(row);
                // Choosing may have put the list in another order.
                if (list.selectedIndex >= 0) list.ScrollToItem(list.selectedIndex);
                return true;
            }
            return false;
        }

        private void Step(VisualElement scope, VisualElement now, FocusFinder.Way way)
        {
            Collect(scope);
            int from = now != null ? _stops.IndexOf(now) : -1;
            // Scrolled away with the right stick: go on from what can be seen.
            int to = from < 0 || _boxes[from].Hidden ? Closest() : FocusFinder.Next(_boxes, from, way);
            if (to >= 0) Stand(to);
        }

        /// <summary>The control nearest to the last place; in a window just opened, its first one.</summary>
        private int Closest()
        {
            if (_stood)
            {
                int near = FocusFinder.Nearest(_boxes, _stoodAt.center.x, _stoodAt.center.y);
                if (near >= 0) return near;
            }
            for (int i = 0; i < _stops.Count; i++)
                if (!_boxes[i].Hidden && !_stops[i].ClassListContains("window-close") && !_stops[i].ClassListContains("window-tool") && !_stops[i].ClassListContains(TextFieldClass) && !_stops[i].ClassListContains(UiKit.ReadingClass)) return i;
            return _stops.Count > 0 ? 0 : -1;
        }

        private void Stand(int stop)
        {
            VisualElement e = _stops[stop];
            _stopLists[stop]?.ScrollTo(e);
            e.Focus();
            if (e is BaseVerticalCollectionView list && list.selectedIndex >= 0) list.ScrollToItem(list.selectedIndex);
            _stood = true;
            _stoodAt = e.worldBound;
        }

        private void Swallow(EventBase e)
        {
            e.StopPropagation();
            _root.panel?.focusController?.IgnoreEvent(e);
        }

        // ------------------------------------------------------------------ choosing

        private void OnChoose(NavigationSubmitEvent e)
        {
            if (FindOpenList() != null) return;
            VisualElement scope = Scope();
            bool pad = UsingPad;
            // A jumps and LB + A opens the construction menu: neither presses the control that happens to have the focus.
            if (scope == null ? FocusedField() == null : pad && App.Input.PadShifted)
            {
                Swallow(e);
                return;
            }
            VisualElement now = Focused(scope);
            if (now == null) return;
            _chosenAt = Time.frameCount;
            _steering = true;
            if (!(now is ItemSlot slot)) return;
            slot.Press(0, false);
            Swallow(e);
        }

        // ------------------------------------------------------------------ every frame

        /// <summary>The buttons a window has besides the ones the interface knows, and the way back in the main menu.</summary>
        private void UpdateNavigation()
        {
            GameInput input = App.Input;
            if (input == null) return;
            VisualElement scope = Scope();
            if (scope == null) input.Window.Disable();
            else if (!input.Listening) input.Window.Enable();
            if (Game == null) MenuKeys(input);
            if (scope == null || !input.UsingPad || input.Listening) return;
            VisualElement now = Focused(scope);
            // LB + X closes a window of its own; the plain button does not act then.
            if (now is ItemSlot slot && !input.PadShifted)
            {
                if (input.WindowUse.WasPressedThisFrame())
                {
                    if (PadWords.Uses(SlotDoes(slot))) slot.Press(1, false);
                }
                else if (input.WindowSplit.WasPressedThisFrame()) slot.Press(0, true);
            }
            if (scope == _window?.Root && _window is IPadWindow view)
            {
                if (now != null && input.WindowMove.ReadValue<Vector2>().sqrMagnitude > 0.1f)
                {
                    now.Blur();
                    now = null;
                }
                view.PadUpdate(input, Time.unscaledDeltaTime, now != null || _chosenAt == Time.frameCount);
                // Only the left stick moves the view: the right one scrolls, as in every window.
                Scroll(scope, now, input.WindowScroll.ReadValue<float>());
            }
            else if (!StickMovesView) Scroll(scope, now, input.WindowScroll.ReadValue<float>());
        }

        private void MenuKeys(GameInput input)
        {
            if (input.Listening || ListOpen || _mainMenu == null || (_loading != null && _loading.style.display != DisplayStyle.None)) return;
            bool esc = !input.UsingPad && input.Pause.WasPressedThisFrame();
            if (esc && Typing) StopTyping();
            else if (!esc && !input.Back.WasPressedThisFrame()) return;
            else if (Asking) CancelQuestion();
            else if (WindowOpen) CloseWindow();
            else if (_menuPage)
            {
                // New Game goes back a page at a time and keeps what was chosen.
                NewGameScreen setup = _mainMenu.Q<NewGameScreen>();
                if (setup != null) setup.Back();
                else ShowMainMenu();
            }
        }

        private void Scroll(VisualElement scope, VisualElement now, float push)
        {
            if (Mathf.Abs(push) < 0.2f) return;
            ScrollView list = now is BaseVerticalCollectionView ? now.Q<ScrollView>() : now as ScrollView ?? now?.GetFirstAncestorOfType<ScrollView>();
            if (list == null || !scope.Contains(list)) list = scope.Q<ScrollView>();
            if (list == null) return;
            list.scrollOffset -= new Vector2(0f, push * Mathf.Abs(push) * ScrollSpeed * Time.unscaledDeltaTime);
        }

        /// <summary>After the frame's work: keeps a control in focus, draws the frame around it, and says what the buttons do.</summary>
        private void FollowFocus()
        {
            _listWasOpen = FindOpenList() != null;
            VisualElement scope = Scope();
            bool pad = UsingPad;
            if (pad != _padBefore)
            {
                _padBefore = pad;
                if (pad) HideTooltip();
                UiKit.WriteKeys(_root);
            }
            if (scope != _scope)
            {
                _scope = scope;
                _stood = false;
                if (!pad) _steering = false;
            }
            VisualElement now = Focused(scope);
            if (scope == null && Game != null && !Game.CameraRig.TacticalActive)
            {
                // A button that went away with its panel must not be pressed by the next jump.
                var left = _root.panel?.focusController?.focusedElement as VisualElement;
                if (left is Button || left is ItemSlot) left.Blur();
            }
            bool show = scope != null && (pad || _steering) && !_listWasOpen;
            if (show && now == null && !StickMovesView)
            {
                Collect(scope);
                int to = Closest();
                if (to >= 0)
                {
                    Stand(to);
                    now = Focused(scope);
                }
            }
            UiKit.Show(_resting, pad && scope != null);
            ShowRing(show ? now : null);
            ShowHelp(pad && scope != null && !_listWasOpen, now);
        }

        private VisualElement _ringOn;
        private Vector2 _ringPort;

        private void ShowRing(VisualElement stop)
        {
            var list = stop?.GetFirstAncestorOfType<ScrollView>();
            Rect r = default;
            if (stop != null)
            {
                r = RowOr(stop);
                var box = new FocusBox(r.x, r.y, r.width, r.height);
                Rect port = list != null ? list.contentViewport.worldBound : default;
                if (list != null)
                {
                    if (port.width > 1f && port.height > 1f) box = FocusFinder.InPort(box.In(port.xMin, port.yMin, port.xMax, port.yMax));
                    else box.Width = 0f;
                    // A window gives up room to the line of the gamepad, and to a larger scale: what the player stands on stays in view.
                    if ((stop != _ringOn || port.size != _ringPort) && (box.Height < r.height - 1f || box.Width < r.width - 1f)) list.ScrollTo(stop);
                }
                _ringPort = port.size;
                r = new Rect(box.X, box.Y, box.Width, box.Height);
            }
            _ringOn = stop;
            bool seen = r.width > 0f && r.height > 0f;
            UiKit.Show(_ring, seen);
            if (seen)
            {
                _stood = true;
                _stoodAt = stop.worldBound;
                if (_ringAt != r)
                {
                    _ringAt = r;
                    Rect at = _root.WorldToLocal(r);
                    _ring.style.left = at.x - 3f;
                    _ring.style.top = at.y - 3f;
                    _ring.style.width = at.width + 6f;
                    _ring.style.height = at.height + 6f;
                }
            }
            if (seen && stop is ItemSlot slot && slot.HoverText.Length > 0)
            {
                ShowItem(slot, new Vector2(r.xMax - 12f, r.yMax - 12f));
                _tipShown = true;
            }
            else if (_tipShown)
            {
                HideItem();
                _tipShown = false;
            }
        }

        /// <summary>The place a control is framed at: in a list, the row that is chosen in it.</summary>
        private static Rect RowOr(VisualElement stop)
        {
            Rect all = stop.worldBound;
            if (!(stop is BaseVerticalCollectionView list) || list.selectedIndex < 0) return all;
            Rect row = list.GetRootElementForIndex(list.selectedIndex)?.worldBound ?? default;
            if (!(row.height > 1f) || !row.Overlaps(all)) return all;
            return Rect.MinMaxRect(Mathf.Max(row.xMin, all.xMin), Mathf.Max(row.yMin, all.yMin), Mathf.Min(row.xMax, all.xMax), Mathf.Min(row.yMax, all.yMax));
        }

        private int _helpFor = -1;
        private SlotAction _helpDoes;
        private IWindow _helpIn;
        private string _helpWay;
        private bool _padBefore;

        /// <summary>What the pad does to a slot of the window that is open.</summary>
        private SlotAction SlotDoes(ItemSlot slot) => _window is WindowBase w ? w.SlotDoes(slot) : SlotAction.Choose;

        /// <summary>Where the pad's way back leads from here: "" for nowhere (the first page of the main menu, the death screen).</summary>
        private string WayOut()
        {
            if (Asking) return "back";
            // These were opened from the pause menu and lead there again (GameController.StepBack).
            if (WindowOpen) return Game != null && (_window is SettingsWindow || _window is LoadWindow || _window is WorldRulesWindow) ? "back" : "close";
            if (MenuOpen) return _menuPage ? "back" : "";
            return Game != null && Game.CameraRig.TacticalActive ? "back" : "";
        }

        private void ShowHelp(bool show, VisualElement now)
        {
            if (!show)
            {
                UiKit.Show(_padHelp, false);
                _helpFor = -1;
                _helpIn = null;
                return;
            }
            // The strategic view has its line at the top of the screen.
            bool view = StickMovesView;
            int kind = view ? (WindowOpen ? 1 : 2) : now is ItemSlot ? 3 : now != null && now.ClassListContains(SliderClass) ? 4 : now is BaseVerticalCollectionView ? 5 : now != null && now.ClassListContains(TextFieldClass) ? 6 : now is ScrollView ? 7 : 8;
            string way = WayOut();
            // What a slot does can change under the frame: the place that was picked has gone out of reach.
            SlotAction does = kind == 3 ? SlotDoes((ItemSlot)now) : SlotAction.None;
            if (kind == _helpFor && does == _helpDoes && _window == _helpIn && way == _helpWay) return;
            _helpFor = kind;
            _helpDoes = does;
            _helpIn = _window;
            _helpWay = way;
            GameInput i = App.Input;
            string pick = i.Name(i.WindowPick), line;
            switch (kind)
            {
                case 1: line = ((IPadWindow)_window).PadHelp(i); break;
                case 2: line = ""; break;
                case 3: line = PadWords.Slot(does, pick, i.Name(i.WindowUse), i.Name(i.WindowSplit)); break;
                case 4: line = "left / right change"; break;
                case 5: line = now.userData is string verb ? $"up / down choose · {pick} {verb}" : "up / down choose"; break;
                case 6: line = "type with a keyboard"; break;
                case 7: line = "right stick scrolls"; break;
                default: line = $"{pick} choose"; break;
            }
            _padHelp.text = kind == 2 ? "" : PadWords.With(line, i.Name(i.Back), way);
            UiKit.Show(_padHelp, _padHelp.text.Length > 0);
        }

        private VisualElement FindOpenList()
        {
            VisualElement top = _root?.panel?.visualTree;
            if (top == null) return null;
            // Drop-down lists are added to the top of the panel while they are open.
            for (int i = 0; i < top.hierarchy.childCount; i++)
                if (top.hierarchy[i].ClassListContains(OpenListClass)) return top.hierarchy[i];
            for (int i = 0; i < _root.hierarchy.childCount; i++)
                if (_root.hierarchy[i].ClassListContains(OpenListClass)) return _root.hierarchy[i];
            return null;
        }
    }
}
