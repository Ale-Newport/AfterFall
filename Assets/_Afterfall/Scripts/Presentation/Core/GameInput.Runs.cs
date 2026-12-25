using System;
using System.Collections.Generic;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The gamepad, which of the two devices the player is using, what a key is called on it, and rebinding. Buttons
    /// that need the left shoulder held (LB + A) are chords: the plain button does not also act.
    /// </summary>
    public sealed partial class GameInput
    {
        private const string PadShift = "<Gamepad>/leftShoulder";
        private const string PadPrefix = "<Gamepad>/";
        private const string ChosenKeys = "afterfall.keys";

        // Degrees per second with the stick pushed all the way, at sensitivity 1.
        private const float LookSpeed = 210f;
        private const float LookSpeedUp = 130f;
        private const float DeviceSwitchPause = 0.25f;

        /// <summary>Listens while a window, menu or question is open.</summary>
        public InputActionMap Window { get; private set; }

        public InputAction Back { get; private set; }
        public InputAction PadLook { get; private set; }
        public InputAction Throttle { get; private set; }
        public InputAction Brake { get; private set; }
        public InputAction HotbarNext { get; private set; }
        public InputAction HotbarPrevious { get; private set; }
        public InputAction TacTurn { get; private set; }
        public InputAction TacPadZoom { get; private set; }
        public InputAction WindowPick { get; private set; }
        public InputAction WindowUse { get; private set; }
        public InputAction WindowSplit { get; private set; }
        public InputAction WindowScroll { get; private set; }
        public InputAction WindowMove { get; private set; }
        public InputAction WindowZoom { get; private set; }

        /// <summary>The gamepad was used last: hints name its buttons, and windows are steered with it.</summary>
        public bool UsingPad { get; private set; }

        private void AddPad()
        {
            // With this the chord takes the press, and the button on its own does not act as well.
            if (!InputSystem.settings.shortcutKeysConsumeInput) InputSystem.settings.shortcutKeysConsumeInput = true;

            Window = Asset.AddActionMap("Window");
            Back = Button(Global, "Back", PadPrefix + "buttonEast");
            Pad(Pause, "start");
            Pad(Inventory, "buttonNorth");
            Pad(WorldMap, "select");
            Chord(Build, "buttonSouth");
            Chord(ToggleTactical, "rightShoulder");
            Chord(Character, "buttonNorth");
            Chord(Journal, "select");
            Chord(Help, "start");
            Chord(QuickSave, "dpad/up");
            Chord(MinimapZoomOut, "dpad/left");
            Chord(MinimapZoomIn, "dpad/right");
            Chord(CreativePanel, "leftStickPress");
            Chord(FreeFlight, "rightStickPress");

            PadLook = Player.AddAction("Look (stick)", InputActionType.Value, PadPrefix + "rightStick");
            Pad(Sprint, "leftStickPress");
            Pad(Shove, "rightStickPress");
            Pad(Jump, "buttonSouth");
            Pad(Crouch, "buttonEast");
            Pad(Interact, "buttonWest");
            Pad(Rotate, "rightShoulder");
            Pad(Primary, "rightTrigger");
            Pad(Secondary, "leftTrigger");
            Pad(Lights, "dpad/up");
            Pad(Engine, "dpad/down");
            HotbarPrevious = Button(Player, "Previous Item", PadPrefix + "dpad/left");
            HotbarNext = Button(Player, "Next Item", PadPrefix + "dpad/right");
            Chord(Deconstruct, "buttonEast");
            Chord(Search, "buttonWest");
            Chord(Drop, "dpad/down");
            // At the wheel the triggers are the pedals, and what is only for walking gives its button away.
            Throttle = Player.AddAction("Throttle", InputActionType.Value, PadPrefix + "rightTrigger", expectedControlLayout: "Axis");
            Brake = Player.AddAction("Brake", InputActionType.Value, PadPrefix + "leftTrigger", expectedControlLayout: "Axis");
            Pad(Horn, "leftStickPress");
            Pad(Radio, "dpad/right");

            Pad(TacPan, "leftStick");
            TacTurn = Tactical.AddAction("Turn (stick)", InputActionType.Value, PadPrefix + "rightStick/x", expectedControlLayout: "Axis");
            TacPadZoom = Tactical.AddAction("Zoom (triggers)", InputActionType.Value, expectedControlLayout: "Axis");
            TacPadZoom.AddCompositeBinding("1DAxis").With("Negative", PadPrefix + "leftTrigger").With("Positive", PadPrefix + "rightTrigger");
            Pad(TacSelect, "buttonSouth");
            Pad(TacFast, "leftStickPress");
            Pad(TacRotateBuild, "rightShoulder");

            // Choosing (A) and moving between controls belong to the interface itself; these are what it does not know.
            WindowPick = Button(Window, "Choose", PadPrefix + "buttonSouth");
            WindowUse = Button(Window, "Use / Equip", PadPrefix + "buttonWest");
            WindowSplit = Button(Window, "Split Stack", PadPrefix + "rightShoulder");
            WindowScroll = Window.AddAction("Scroll (stick)", InputActionType.Value, PadPrefix + "rightStick/y", expectedControlLayout: "Axis");
            WindowMove = Window.AddAction("Move Map (stick)", InputActionType.Value, PadPrefix + "leftStick");
            WindowZoom = Window.AddAction("Zoom Map (triggers)", InputActionType.Value, expectedControlLayout: "Axis");
            WindowZoom.AddCompositeBinding("1DAxis").With("Negative", PadPrefix + "leftTrigger").With("Positive", PadPrefix + "rightTrigger");

            CollectSlots();
            InputSystem.onAfterUpdate += AfterUpdate;
            InputSystem.onDeviceChange += OnDeviceChange;
        }

        private void ReleasePad()
        {
            StopListening();
            InputSystem.onAfterUpdate -= AfterUpdate;
            InputSystem.onDeviceChange -= OnDeviceChange;
        }

        private static void Pad(InputAction action, string control) => action.AddBinding(PadPrefix + control);

        // The button comes before the shoulder. Both can go down in the same report of the pad, and the composite then only looks
        // once, when its first part changes: at the shoulder it would find the button's press not yet noted, and do nothing.
        private static void Chord(InputAction action, string control) =>
            action.AddCompositeBinding("ButtonWithOneModifier").With("Button", PadPrefix + control).With("Modifier", PadShift);

        private static bool IsShoulder(InputBinding b) => b.isPartOfComposite && string.Equals(b.name, "Modifier", StringComparison.OrdinalIgnoreCase);

        /// <summary>The shoulder that goes with the button at <paramref name="index"/> of a chord, or -1.</summary>
        private static int ShoulderOf(InputAction action, int index)
        {
            if (!action.bindings[index].isPartOfComposite) return -1;
            int next = index + 1;
            return next < action.bindings.Count && IsShoulder(action.bindings[next]) ? next : -1;
        }

        // ------------------------------------------------------------------ the device in use

        private static readonly GamepadButton[] PadButtons =
        {
            GamepadButton.South, GamepadButton.East, GamepadButton.West, GamepadButton.North, GamepadButton.LeftShoulder, GamepadButton.RightShoulder,
            GamepadButton.LeftTrigger, GamepadButton.RightTrigger, GamepadButton.LeftStick, GamepadButton.RightStick, GamepadButton.Start, GamepadButton.Select,
            GamepadButton.DpadUp, GamepadButton.DpadDown, GamepadButton.DpadLeft, GamepadButton.DpadRight
        };

        private float _switchedAt = float.NegativeInfinity;
        private int _mouseFrames;
        private bool _sprintKept;

        private void AfterUpdate()
        {
            if (InputState.currentUpdateType == InputUpdateType.Editor) return;
            Gamepad pad = Gamepad.current;
            if (pad == null) SetUsingPad(false);
            else if (Time.unscaledTime - _switchedAt > DeviceSwitchPause && (UsingPad ? KeysUsed() : PadUsed(pad))) SetUsingPad(!UsingPad);

            // A stick that is pressed cannot be held comfortably while it steers: one press sprints until it is let go.
            if (UsingPad && Sprint.WasPressedThisFrame()) _sprintKept = !_sprintKept;
            if (_sprintKept && (!UsingPad || !Player.enabled || Move.ReadValue<Vector2>().sqrMagnitude < 0.15f)) _sprintKept = false;
        }

        private static bool PadUsed(Gamepad pad)
        {
            if (pad.leftStick.ReadValue().sqrMagnitude > 0.15f || pad.rightStick.ReadValue().sqrMagnitude > 0.15f) return true;
            foreach (GamepadButton b in PadButtons)
                if (pad[b].isPressed) return true;
            return false;
        }

        private bool KeysUsed()
        {
            if (Keyboard.current != null && Keyboard.current.anyKey.isPressed) return true;
            Mouse mouse = Mouse.current;
            if (mouse == null) return false;
            if (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed) return true;
            // A nudge of the desk, or the cursor put back in the middle, is not the player taking the mouse.
            _mouseFrames = mouse.delta.ReadValue().sqrMagnitude > 1f ? _mouseFrames + 1 : 0;
            return _mouseFrames >= 4;
        }

        private void SetUsingPad(bool pad)
        {
            if (pad == UsingPad) return;
            UsingPad = pad;
            _switchedAt = Time.unscaledTime;
            _mouseFrames = 0;
            _hints.Clear();
        }

        private void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (!(device is Gamepad)) return;
            // Another pad may call its buttons something else.
            _hints.Clear();
            if (UsingPad && (change == InputDeviceChange.Disconnected || change == InputDeviceChange.Removed)) PadLost = true;
        }

        /// <summary>The pad in use was unplugged or ran out of battery; whoever pauses the game for it clears this.</summary>
        public bool PadLost { get; set; }

        // ------------------------------------------------------------------ reading both devices as one

        /// <summary>The shoulder that turns a button into a chord is down.</summary>
        public bool PadShifted => UsingPad && Gamepad.current != null && Gamepad.current.leftShoulder.isPressed;

        /// <summary>Held on the keyboard; on the pad one press lasts until the stick is let go.</summary>
        public bool Sprinting => _sprintKept || (!UsingPad && Sprint.IsPressed());

        /// <summary>How far the view turns this frame, in degrees (x to the right, y up).</summary>
        public Vector2 LookStep(AppSettings settings, float dt, bool aiming)
        {
            Vector2 look = Mouse.current != null ? Look.ReadValue<Vector2>() * (0.09f * settings.MouseSensitivity) : Vector2.zero;
            if (PadShifted) return look;
            Vector2 stick = PadLook.ReadValue<Vector2>();
            if (stick.sqrMagnitude < 0.0001f) return look;
            // Squared: small corrections near the middle, fast turns at the edge.
            stick *= stick.magnitude * settings.PadSensitivity * dt * (aiming ? 0.5f : 1f);
            return look + new Vector2(stick.x * LookSpeed, stick.y * LookSpeedUp);
        }

        /// <summary>Camera distance (or flying speed) from the pad: the right stick up and down with the shoulder held, −1 to 1.</summary>
        public float PadZoom => PadShifted ? PadLook.ReadValue<Vector2>().y : 0f;

        /// <summary>
        /// The stick a little way out walks, further out runs; a keyboard has a key for it. Gives whether it walks and
        /// stretches the short way to the full walking pace.
        /// </summary>
        public bool StrollsWith(ref Vector2 move)
        {
            const float runs = 0.62f;
            float m = move.magnitude;
            if (m < 0.01f || m >= runs) return false;
            move /= runs;
            return true;
        }

        /// <summary>Steering (x) and the pedals (y).</summary>
        public Vector2 Drive()
        {
            Vector2 move = Move.ReadValue<Vector2>();
            if (!UsingPad) return move;
            // Pushing the stick forward in a bend must not press the throttle.
            return new Vector2(move.x * Mathf.Abs(move.x), Mathf.Clamp(Throttle.ReadValue<float>() - Brake.ReadValue<float>(), -1f, 1f));
        }

        /// <summary>One slot along the hotbar this frame: −1, 0 or 1.</summary>
        public int HotbarStep => HotbarNext.WasPressedThisFrame() ? 1 : HotbarPrevious.WasPressedThisFrame() ? -1 : 0;

        // ------------------------------------------------------------------ names

        private readonly Dictionary<string, string> _hints = new Dictionary<string, string>(StringComparer.Ordinal);
        private Func<string, string> _nameOf;

        /// <summary>
        /// A hint written with the default keys ("[E] Open") as it is on the device in use. Hints are kept, so
        /// showing the same one every frame costs nothing.
        /// </summary>
        public string Hint(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            if (_hints.TryGetValue(text, out string shown)) return shown;
            // Prompts with numbers in them are new all the time.
            if (_hints.Count > 200) _hints.Clear();
            shown = ControlHints.Translate(text, _nameOf ??= NameOf);
            _hints[text] = shown;
            return shown;
        }

        /// <summary>What the player presses for the action on the device in use.</summary>
        public string Name(InputAction action) => (UsingPad ? PadName(action) : null) ?? KeyName(action);

        /// <summary>The default key of an action, as hints write it, to what it is now; null when it stays as written.</summary>
        private string NameOf(string key)
        {
            if (Tactical.enabled)
            {
                switch (key)
                {
                    case "LMB": return UsingPad ? PadName(TacSelect) : Changed(TacSelect) ? KeyName(TacSelect) : null;
                    case "RMB": return UsingPad ? PadName(Back) : Changed(TacCommand) ? KeyName(TacCommand) : null;
                    case "R": return UsingPad ? PadName(TacRotateBuild) : KeyName(TacRotateBuild);
                }
            }
            switch (key)
            {
                case "W/S": return UsingPad ? $"{PadName(Throttle)}/{PadName(Brake)}" : $"{PartName(Move, "up")}/{PartName(Move, "down")}";
                case "A/D": return UsingPad ? PadName(Move) : $"{PartName(Move, "left")}/{PartName(Move, "right")}";
                case "WASD": return UsingPad ? PadName(Move) : null;
                case "LB": return UsingPad ? PadShiftName(Build) : null;
                case "1 to 8": return UsingPad ? $"{PadName(HotbarPrevious)} / {PadName(HotbarNext)}" : null;
                case "W": return UsingPad ? PadName(Move) + " up" : PartName(Move, "up");
                case "S": return UsingPad ? PadName(Move) + " down" : PartName(Move, "down");
                case "Esc": return UsingPad ? PadName(Back) : Changed(Pause) ? KeyName(Pause) : null;
            }
            InputAction action = ActionOf(key);
            if (action == null) return null;
            if (UsingPad) return PadName(action);
            // Letters depend on the layout of the keyboard; the names of other keys are kept as they are written.
            return key.Length == 1 || Changed(action) ? KeyName(action) : null;
        }

        private InputAction ActionOf(string key)
        {
            switch (key)
            {
                case "E": return Interact;
                case "F": return Engine;
                case "R": return Rotate;
                case "X": return Deconstruct;
                case "L": return Lights;
                case "Q": return Drop;
                case "C": return Crouch;
                case "V": return Shove;
                case "H": return Horn;
                case "G": return Search;
                case "T": return Radio;
                case "K": return Character;
                case "J": return Journal;
                case "I": return Inventory;
                case "B": return Build;
                case "M": return WorldMap;
                case "Space": return Jump;
                case "Shift": return Sprint;
                case "LMB": return Primary;
                case "RMB": return Secondary;
                case "Tab": return ToggleTactical;
                case "F1": return Help;
                case "F3": return DebugOverlay;
                case "F5": return QuickSave;
                case "F6": return CreativePanel;
                case "F7": return FreeFlight;
                case "F9": return QuickLoad;
                default: return null;
            }
        }

        private static bool Changed(InputAction action) => !string.IsNullOrEmpty(action.bindings[0].overridePath);

        /// <summary>The first key or mouse button of an action.</summary>
        public static string KeyName(InputAction action)
        {
            for (int i = 0; i < action.bindings.Count; i++)
            {
                InputBinding b = action.bindings[i];
                if (!b.isComposite && !OnPad(b)) return Display(action, i);
            }
            return null;
        }

        private static string PartName(InputAction action, string part)
        {
            for (int i = 0; i < action.bindings.Count; i++)
                if (action.bindings[i].isPartOfComposite && string.Equals(action.bindings[i].name, part, StringComparison.OrdinalIgnoreCase)) return Display(action, i);
            return null;
        }

        /// <summary>The button of an action on the pad ("A", "LB + A"); null when it has none.</summary>
        public static string PadName(InputAction action)
        {
            for (int i = 0; i < action.bindings.Count; i++)
            {
                InputBinding b = action.bindings[i];
                if (b.isComposite || !OnPad(b) || IsShoulder(b)) continue;
                int with = ShoulderOf(action, i);
                return (with >= 0 ? PadButton(action, with) + " + " : "") + PadButton(action, i);
            }
            return null;
        }

        /// <summary>What this pad calls the shoulder that is held for a chord ("LB", "L1").</summary>
        public static string PadShiftName(InputAction chord) => PartName(chord, "Modifier") ?? "LB";

        private static string PadButton(InputAction action, int index)
        {
            switch (action.bindings[index].effectivePath)
            {
                case PadPrefix + "leftStickPress": return "L3";
                case PadPrefix + "rightStickPress": return "R3";
                case PadPrefix + "leftStick": return "left stick";
                case PadPrefix + "rightStick": return "right stick";
                case PadPrefix + "dpad/up": return "D-pad up";
                case PadPrefix + "dpad/down": return "D-pad down";
                case PadPrefix + "dpad/left": return "D-pad left";
                case PadPrefix + "dpad/right": return "D-pad right";
                default: return Display(action, index);
            }
        }

        private static bool OnPad(InputBinding b) => b.path != null && b.path.StartsWith(PadPrefix, StringComparison.Ordinal);

        // ------------------------------------------------------------------ rebinding

        /// <summary>A key or button that can be chosen in the settings.</summary>
        public sealed class Binding
        {
            public ControlSlot Slot;
            public InputAction Action;
            public int Index;

            /// <summary>What it does ("Move forward"), the same for its key and its button.</summary>
            public string Label;
            public bool Pad;

            /// <summary>The arrow keys always move as well; they only take part in finding keys used twice.</summary>
            public bool Fixed;

            public string Name => Pad ? (Slot.With.Length > 0 ? PadShiftName(Action) + " + " : "") + PadButton(Action, Index) : Display(Action, Index);
        }

        private readonly List<Binding> _bindings = new List<Binding>();
        private readonly List<ControlSlot> _slots = new List<ControlSlot>();
        private InputActionRebindingExtensions.RebindingOperation _listening;
        private int _heardAt = -1;

        public IReadOnlyList<Binding> Bindings => _bindings;

        /// <summary>A key is being chosen, or was in this frame: it must not do anything else.</summary>
        public bool Listening => _listening != null || _heardAt == Time.frameCount;

        /// <summary>
        /// Whether the horn and the car radio do something. Until then neither the key settings nor the lists of controls
        /// (<see cref="UI.ControlsReference"/>) name them; true shows both everywhere.
        /// </summary>
        public static readonly bool CarExtras = false;

        private void CollectSlots()
        {
            foreach (InputActionMap map in Asset.actionMaps)
            {
                foreach (InputAction a in map.actions)
                {
                    if (!CarExtras && (a == Horn || a == Radio)) continue;
                    // Sticks, wheels and pointers are what they are.
                    if (a.type != InputActionType.Button && a != Move && a != TacPan && a != TacRotate && a != Throttle && a != Brake) continue;
                    for (int i = 0; i < a.bindings.Count; i++)
                    {
                        InputBinding b = a.bindings[i];
                        if (b.isComposite || IsShoulder(b) || b.path.EndsWith("Stick", StringComparison.Ordinal)) continue;
                        int shoulder = ShoulderOf(a, i);
                        string with = shoulder >= 0 ? a.bindings[shoulder].path : "";
                        bool direction = b.isPartOfComposite && with.Length == 0;
                        var slot = new ControlSlot
                        {
                            Map = map.name, Action = a.name, Part = direction ? b.name.ToLowerInvariant() : "", With = b.isPartOfComposite ? with : "",
                            Default = b.path, Path = b.path, Use = UseOf(map, a)
                        };
                        _slots.Add(slot);
                        _bindings.Add(new Binding
                        {
                            Slot = slot, Action = a, Index = i, Pad = OnPad(b), Fixed = b.path.EndsWith("Arrow", StringComparison.Ordinal),
                            Label = direction ? a.name + " " + PartLabel(a.name, b.name) : a.name
                        });
                    }
                }
            }
        }

        private ControlUse UseOf(InputActionMap map, InputAction a)
        {
            if (map == Tactical) return ControlUse.Strategic;
            if (map == Window) return ControlUse.InWindows;
            if (a == Back) return ControlUse.InWindows | ControlUse.Strategic;
            if (map == Global) return ControlUse.Always;
            if (a == Horn || a == Radio || a == Throttle || a == Brake) return ControlUse.Driving;
            if (a == Sprint || a == Crouch || a == Walk || a == Shove || a == Search || a == Drop || a == Primary || a == Secondary || a == Deconstruct ||
                a == HotbarNext || a == HotbarPrevious || Array.IndexOf(Hotbar, a) >= 0) return ControlUse.OnFoot;
            return ControlUse.Playing;
        }

        /// <summary>The action that has the key now while <paramref name="wants"/> also listens; null when it is free.</summary>
        public Binding TakenBy(Binding wants, string path) => Find(ControlBindings.TakenBy(_slots, wants.Slot, path));

        /// <summary>The action another one shares its key with (after an exchange, or in choices kept from before).</summary>
        public Binding ClashOf(Binding b) => TakenBy(b, b.Slot.Path);

        public List<(ControlSlot, ControlSlot)> Clashes() => ControlBindings.Clashes(_slots);

        private Binding Find(ControlSlot slot)
        {
            foreach (Binding b in _bindings)
                if (b.Slot == slot) return b;
            return null;
        }

        /// <summary>
        /// Waits for a key (or, for the pad, a button) and gives its path to <paramref name="chosen"/>, or null when the
        /// player pressed Esc or nothing. Nothing is bound yet: the key may belong to another action.
        /// </summary>
        public void Listen(Binding b, Action<string> chosen)
        {
            StopListening();
            string path = null;
            bool wasEnabled = b.Action.enabled;
            b.Action.Disable();
            void End(InputActionRebindingExtensions.RebindingOperation op)
            {
                _heardAt = Time.frameCount;
                _listening = null;
                op.Dispose();
                if (wasEnabled) b.Action.Enable();
                chosen?.Invoke(path);
            }
            InputActionRebindingExtensions.RebindingOperation listening = b.Action.PerformInteractiveRebinding(b.Index)
                .WithExpectedControlType("Button")
                .WithCancelingThrough("<Keyboard>/escape")
                .WithTimeout(8f)
                .OnApplyBinding((op, heard) => path = heard)
                .OnComplete(End)
                .OnCancel(End);
            if (b.Pad)
                listening.WithControlsHavingToMatchPath("<Gamepad>").WithControlsExcluding(PadShift).WithControlsExcluding(PadPrefix + "leftStick/*").WithControlsExcluding(PadPrefix + "rightStick/*");
            else
                listening.WithControlsHavingToMatchPath("<Keyboard>").WithControlsHavingToMatchPath("<Mouse>").WithControlsExcluding("<Keyboard>/anyKey");
            _listening = listening;
            listening.Start();
        }

        public void StopListening() => _listening?.Cancel();

        /// <summary>Gives the key to <paramref name="b"/>; the action that had it (if any) gets the old one in exchange. Kept for the next session.</summary>
        public void Bind(Binding b, string path, Binding had = null)
        {
            // The pad's own layout may have been heard ("<DualShockGamepad>/…"); every pad should have the button.
            int close = path.IndexOf('>');
            if (b.Pad && close > 0) path = PadPrefix + path.Substring(close + 2);
            ControlBindings.Give(b.Slot, path, had?.Slot);
            Apply(b);
            if (had != null) Apply(had);
            _hints.Clear();
            PlayerPrefs.SetString(ChosenKeys, ControlBindings.Write(_slots));
            PlayerPrefs.Save();
        }

        private static void Apply(Binding b)
        {
            if (b.Slot.Path == b.Slot.Default) b.Action.RemoveBindingOverride(b.Index);
            else b.Action.ApplyBindingOverride(b.Index, b.Slot.Path);
        }

        public void ResetBindings()
        {
            StopListening();
            foreach (InputActionMap map in Asset.actionMaps) map.RemoveAllBindingOverrides();
            foreach (ControlSlot s in _slots) s.Path = s.Default;
            _hints.Clear();
            PlayerPrefs.DeleteKey(ChosenKeys);
            PlayerPrefs.Save();
        }

        private void LoadBindings()
        {
            if (ControlBindings.Read(PlayerPrefs.GetString(ChosenKeys, ""), _slots) == 0) return;
            foreach (Binding b in _bindings)
                if (b.Slot.Path != b.Slot.Default) Apply(b);
        }
    }
}
