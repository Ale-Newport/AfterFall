using Afterfall.Domain.Outbreak;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Afterfall.Presentation
{
    // Between the table of an evacuation post and the page that ends the run: the bus drives off. The run is over and written down
    // before it begins, and whatever goes wrong in it, the page follows.
    public sealed partial class GameController
    {
        /// <summary>The page comes after so many seconds even if the picture were stuck.</summary>
        private const float DepartureLimit = 25f;

        private float _departureBegan;

        /// <summary>The last picture of a run that ended well, while it lasts; then null.</summary>
        internal DepartureScene Departure { get; private set; }

        internal bool Departing => Departure != null;

        /// <summary>Whether everything the player sees and hears stands still. The simulation of a finished run does, but the street goes on around the bus.</summary>
        internal bool StandsStill => Session.Paused && !Departing;

        /// <summary>How loud the world is while the last picture fades, 0 to 1. It stays silent under the page that follows.</summary>
        internal float WorldSound { get; private set; } = 1f;

        /// <summary>Darkens the screen and shows the bus leave a post. What ends the run has happened already.</summary>
        internal void BeginDeparture(EvacuationPost post)
        {
            // Nobody watches the bus of a world behind the menu, nor from a view without a post.
            if (Departing || Backdrop || Evacuation == null || CameraRig == null || CameraRig.TacticalActive) return;
            WorldSound = 1f;
            _departureBegan = Time.realtimeSinceStartup;
            Departure = new DepartureScene(this, post);
        }

        private void UpdateDeparture()
        {
            if (Departure == null)
            {
                if (WorldSound < 1f && Session.LeftFrom == null) WorldSound = 1f;
                return;
            }
            bool goes;
            try
            {
                if (AnythingPressed()) Departure.Run.Skip();
                // Only what is seen in the street goes on: the clock its lights and cars keep, and the traffic.
                float dt = Mathf.Min(Time.deltaTime, 0.1f);
                if (dt > 0f)
                {
                    Session.World.Clock.Advance(dt);
                    Session.Traffic.Step(dt);
                }
                goes = Departure.Step(Mathf.Min(Time.unscaledDeltaTime, 0.12f)) && Time.realtimeSinceStartup - _departureBegan < DepartureLimit;
                Departure.Sound();
                WorldSound = Departure.Run.Sound;
                Ui.Darken(Departure.Run.Black);
            }
            catch (System.Exception ex)
            {
                Debug.LogException(ex);
                goes = false;
            }
            if (!goes) EndDeparture();
        }

        /// <summary>Over to the page of the run, out of the dark.</summary>
        internal void EndDeparture()
        {
            DepartureScene done = Departure;
            if (done == null) return;
            Departure = null;
            WorldSound = 0f;
            try
            {
                done.Restore();
            }
            finally
            {
                Ui.LiftCurtain();
            }
        }

        private static readonly GamepadButton[] PadButtons =
        {
            GamepadButton.South, GamepadButton.East, GamepadButton.West, GamepadButton.North, GamepadButton.LeftShoulder, GamepadButton.RightShoulder,
            GamepadButton.LeftTrigger, GamepadButton.RightTrigger, GamepadButton.Start, GamepadButton.Select, GamepadButton.DpadUp, GamepadButton.DpadDown,
            GamepadButton.DpadLeft, GamepadButton.DpadRight, GamepadButton.LeftStick, GamepadButton.RightStick
        };

        /// <summary>Any key or button at all, also while another is held down.</summary>
        private static bool AnythingPressed()
        {
            Keyboard keys = Keyboard.current;
            // The key that stands for all of them goes down only once, with the first.
            if (keys != null && keys.anyKey.isPressed)
                for (int i = 0; i < keys.allKeys.Count; i++)
                    if (keys.allKeys[i] != null && keys.allKeys[i].wasPressedThisFrame) return true;
            Mouse mouse = Mouse.current;
            if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame ||
                mouse.forwardButton.wasPressedThisFrame || mouse.backButton.wasPressedThisFrame)) return true;
            Gamepad pad = Gamepad.current;
            if (pad == null) return false;
            foreach (GamepadButton button in PadButtons)
                if (pad[button].wasPressedThisFrame) return true;
            return false;
        }
    }
}
