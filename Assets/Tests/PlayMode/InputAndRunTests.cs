using System.Collections;
using System.IO;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.World;
using Afterfall.Presentation;
using Afterfall.Presentation.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Afterfall.Tests.PlayMode
{
    /// <summary>The frame around the game in the running scene: both input devices, typing, the pause, saves that fail and waking up far away.</summary>
    public class InputAndRunTests : SimulatedInput
    {
        private const string MainScene = "Assets/_Afterfall/Scenes/Main.unity";
        private const string ChosenKeys = "afterfall.keys";
        private Keyboard _keyboard;
        private Gamepad _pad;
        private string _keys;

        public override void Setup()
        {
            base.Setup();
#if UNITY_EDITOR
            GameBootstrap.PlayModeSaveRoot = Path.Combine(Application.temporaryCachePath, "AfterfallRuns", System.Guid.NewGuid().ToString("N"));
#endif
            // The keys chosen by whoever runs the tests are put back afterwards.
            _keys = PlayerPrefs.GetString(ChosenKeys, "");
            PlayerPrefs.DeleteKey(ChosenKeys);
            _keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.AddDevice<Mouse>();
            _pad = InputSystem.AddDevice<Gamepad>();
        }

        public override void TearDown()
        {
#if UNITY_EDITOR
            GameBootstrap.PlayModeSaveRoot = null;
#endif
            Time.timeScale = 1f;
            if (_keys.Length > 0) PlayerPrefs.SetString(ChosenKeys, _keys);
            else PlayerPrefs.DeleteKey(ChosenKeys);
            base.TearDown();
        }

        private static GameController Game => Object.FindAnyObjectByType<GameBootstrap>().Game;

        private static IEnumerator StartGame(int seed, bool coast = false)
        {
            SceneManager.LoadScene(MainScene);
            yield return null;
            GameBootstrap boot = Object.FindAnyObjectByType<GameBootstrap>();
            boot.StartNewGame(DifficultyPreset.Exploration, seed, worldVersion: coast ? 3 : 1, coast: coast);
            float timeout = Time.realtimeSinceStartup + 90f;
            while ((boot.Game == null || !boot.Game.Running) && Time.realtimeSinceStartup < timeout) yield return null;
            Assert.IsTrue(boot.Game != null && boot.Game.Running, "world finished building");
            boot.Game.Session.Threats.SpawningEnabled = false;
            yield return null;
        }

        // ------------------------------------------------------------------ the actions themselves

        [Test]
        public void NoTwoActions_ShareAKeyByDefault()
        {
            using (var input = new GameInput())
                Assert.IsEmpty(input.Clashes().Select(c => $"{c.Item1.Map}/{c.Item1.Action} and {c.Item2.Map}/{c.Item2.Action}: {c.Item1.Path}").ToList());
        }

        [Test]
        public void AChord_IsNotAlsoThePlainButton()
        {
            using (var input = new GameInput())
            {
                input.SetMode(true, false);
                Press(_pad.buttonSouth);
                Assert.IsTrue(input.Jump.WasPressedThisFrame());
                Assert.IsFalse(input.Build.WasPressedThisFrame());
                Release(_pad.buttonSouth);
                Press(_pad.leftShoulder);
                Press(_pad.buttonSouth);
                Assert.IsTrue(input.Build.WasPressedThisFrame(), "LB + A opens the construction menu");
                Assert.IsFalse(input.Jump.WasPressedThisFrame(), "and does not jump");
                Release(_pad.buttonSouth);
                Release(_pad.leftShoulder);
                Press(_pad.buttonSouth);
                Assert.IsTrue(input.Jump.WasPressedThisFrame());
            }
        }

        [Test]
        public void AChord_ActsWhenBothButtonsArriveInOneReport()
        {
            using (var input = new GameInput())
            {
                input.SetMode(true, false);
                for (int time = 0; time < 3; time++)
                {
                    InputSystem.QueueStateEvent(_pad, new GamepadState().WithButton(GamepadButton.LeftShoulder).WithButton(GamepadButton.South));
                    InputSystem.Update();
                    Assert.IsTrue(input.Build.WasPressedThisFrame(), $"LB and A together open the construction menu (time {time + 1})");
                    Assert.IsFalse(input.Jump.WasPressedThisFrame(), "and do not jump");
                    InputSystem.QueueStateEvent(_pad, new GamepadState());
                    InputSystem.Update();
                }
                // When both are let go in one report, the engine keeps the time at which the shoulder went down until it goes up alone.
                Press(_pad.leftShoulder);
                Release(_pad.leftShoulder);
                // A first: that is a jump, and the shoulder after it changes nothing. The clock stands still in these tests by itself.
                currentTime += 0.1;
                Press(_pad.buttonSouth);
                Assert.IsTrue(input.Jump.WasPressedThisFrame());
                currentTime += 0.1;
                Press(_pad.leftShoulder);
                Assert.IsFalse(input.Build.WasPressedThisFrame());
            }
        }

        [Test]
        public void Hints_FollowTheDeviceInUse()
        {
            using (var input = new GameInput())
            {
                Press(_keyboard.spaceKey);
                Release(_keyboard.spaceKey);
                Assert.IsFalse(input.UsingPad);
                Assert.AreEqual("[E] Open the door", input.Hint("[E] Open the door"));
                Press(_pad.buttonWest);
                Assert.IsTrue(input.UsingPad);
                Assert.AreEqual($"[{GameInput.PadName(input.Interact)}] Open the door", input.Hint("[E] Open the door"));
                Assert.AreNotEqual("[E] Open the door", input.Hint("[E] Open the door"));
                StringAssert.Contains(" + ", input.Name(input.Deconstruct));
            }
        }

        [Test]
        public void AChosenKey_ComesBackInTheNextSession_AndItsOldOwnerGetsTheOther()
        {
            using (var input = new GameInput())
            {
                GameInput.Binding interact = input.Bindings.First(b => b.Action == input.Interact && !b.Pad);
                GameInput.Binding engine = input.TakenBy(interact, "<Keyboard>/f");
                Assert.AreSame(input.Engine, engine.Action);
                input.Bind(interact, "<Keyboard>/f", engine);
                Assert.IsEmpty(input.Clashes());
            }
            using (var later = new GameInput())
            {
                later.SetMode(true, false);
                Press(_keyboard.fKey);
                Assert.IsTrue(later.Interact.WasPressedThisFrame());
                Assert.IsFalse(later.Engine.WasPressedThisFrame());
                Release(_keyboard.fKey);
                Press(_keyboard.eKey);
                Assert.IsTrue(later.Engine.WasPressedThisFrame());
                Release(_keyboard.eKey);
                later.ResetBindings();
            }
            using (var again = new GameInput()) Assert.AreEqual("<Keyboard>/e", again.Interact.bindings[0].effectivePath);
        }

        // ------------------------------------------------------------------ in the game

        [UnityTest]
        public IEnumerator TypingInTheRecipeSearch_KeepsTheWindowOpen()
        {
            yield return StartGame(4340);
            GameController gc = Game;
            gc.Ui.OpenInventory();
            yield return null;
            gc.Ui.CurrentWindow.Root.Q<TextField>().Focus();
            yield return null;
            Assert.IsTrue(gc.Ui.Typing);
            foreach (var key in new[] { _keyboard.iKey, _keyboard.bKey, _keyboard.mKey, _keyboard.tabKey })
            {
                Press(key);
                yield return null;
                Release(key);
                yield return null;
                Assert.IsInstanceOf<InventoryWindow>(gc.Ui.CurrentWindow, key.name);
                gc.Ui.CurrentWindow.Root.Q<TextField>().Focus();
                yield return null;
            }
            Press(_keyboard.escapeKey);
            yield return null;
            Release(_keyboard.escapeKey);
            Assert.IsTrue(gc.Ui.WindowOpen, "The first Esc leaves the field");
            yield return null;
            yield return null;
            Press(_keyboard.escapeKey);
            yield return null;
            Release(_keyboard.escapeKey);
            yield return null;
            Assert.IsFalse(gc.Ui.WindowOpen, "The second closes the window");
        }

        [UnityTest]
        public IEnumerator PausingStopsPhysics_AndRestoresTheSpeedThatWasRunning()
        {
            yield return StartGame(4341);
            GameController gc = Game;
            Time.timeScale = 2f;
            var ball = new GameObject("Falling ball").AddComponent<Rigidbody>();
            ball.transform.position = gc.Player.transform.position + Vector3.up * 200f;
            yield return new WaitForSecondsRealtime(0.3f);
            gc.Ui.OpenPause();
            yield return null;
            yield return null;
            Assert.AreEqual(0f, Time.timeScale);
            float y = ball.position.y;
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.AreEqual(y, ball.position.y, 0.0001f, "Nothing falls behind the pause menu");
            gc.Ui.CloseWindow();
            yield return null;
            yield return null;
            Assert.AreEqual(2f, Time.timeScale);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.Less(ball.position.y, y);
            Object.Destroy(ball.gameObject);
        }

        [UnityTest]
        public IEnumerator ThePad_OpensMovesThroughAndClosesTheBackpack()
        {
            yield return StartGame(4342);
            GameController gc = Game;
            Press(_pad.buttonNorth);
            yield return null;
            Release(_pad.buttonNorth);
            Assert.IsInstanceOf<InventoryWindow>(gc.Ui.CurrentWindow);
            yield return null;
            yield return null;
            VisualElement root = gc.Ui.CurrentWindow.Root;
            var first = root.panel.focusController.focusedElement as VisualElement;
            Assert.IsNotNull(first, "A control has the focus from the start");
            Assert.IsTrue(root.Contains(first));
            // The interface sends these events for the D-pad.
            Press(_pad.dpad.down);
            using (NavigationMoveEvent e = NavigationMoveEvent.GetPooled(NavigationMoveEvent.Direction.Down)) first.SendEvent(e);
            yield return null;
            Release(_pad.dpad.down);
            Assert.AreNotSame(first, root.panel.focusController.focusedElement);
            yield return null;
            bool crouched = gc.Player.IsCrouching;
            Press(_pad.buttonEast);
            yield return null;
            yield return null;
            Release(_pad.buttonEast);
            yield return null;
            Assert.IsFalse(gc.Ui.WindowOpen, "B goes back");
            Assert.AreEqual(crouched, gc.Player.IsCrouching, "and does not crouch as well");
        }

        [UnityTest]
        public IEnumerator ThePad_ScrollsWhatIsOnlyToBeRead()
        {
            yield return StartGame(4344);
            GameController gc = Game;
            for (int i = 0; i < 100; i++) gc.Session.Events.Publish(new Notification($"Message number {i}.", Severity.Info));
            // The game follows the device used last.
            Press(_pad.buttonNorth);
            yield return null;
            Release(_pad.buttonNorth);
            gc.Ui.ToggleJournal();
            yield return null;
            yield return null;
            VisualElement journal = gc.Ui.CurrentWindow.Root;
            var log = journal.Q(className: "journal-messages").Q<ScrollView>();
            Assert.IsInstanceOf<Toggle>(journal.panel.focusController.focusedElement, "The journal opens on its switch");
            yield return MoveFocus(journal, NavigationMoveEvent.Direction.Down);
            if (journal.panel.focusController.focusedElement != log) yield return MoveFocus(journal, NavigationMoveEvent.Direction.Right);
            Assert.AreSame(log, journal.panel.focusController.focusedElement, "The messages can be stood on");
            yield return PushRightStickDown();
            Assert.Greater(log.scrollOffset.y, 0f, "and scrolled");

            gc.Ui.ToggleWorldMap();
            yield return null;
            var side = gc.Ui.CurrentWindow.Root.Q<ScrollView>(className: "map-rest");
            side.style.flexGrow = 0f;
            side.style.height = 80f;
            yield return null;
            yield return null;
            yield return PushRightStickDown();
            Assert.Greater(side.scrollOffset.y, 0f, "The side of the map scrolls although the left stick moves the map");
        }

        private IEnumerator MoveFocus(VisualElement window, NavigationMoveEvent.Direction way)
        {
            var button = way == NavigationMoveEvent.Direction.Down ? _pad.dpad.down : _pad.dpad.right;
            Press(button);
            // The interface sends these events for the D-pad.
            using (NavigationMoveEvent e = NavigationMoveEvent.GetPooled(way)) ((VisualElement)window.panel.focusController.focusedElement).SendEvent(e);
            yield return null;
            Release(button);
            yield return null;
        }

        private IEnumerator PushRightStickDown()
        {
            Set(_pad.rightStick, Vector2.down);
            for (int i = 0; i < 10; i++) yield return null;
            Set(_pad.rightStick, Vector2.zero);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ThePad_WalksAndTurnsTheView()
        {
            yield return StartGame(4343);
            GameController gc = Game;
            Vector3 start = gc.Player.transform.position;
            Set(_pad.leftStick, Vector2.up);
            yield return new WaitForSeconds(1.5f);
            Set(_pad.leftStick, Vector2.zero);
            Assert.Greater(Vector3.Distance(start, gc.Player.transform.position), 2f);
            float yaw = gc.CameraRig.ViewTransform.eulerAngles.y;
            Set(_pad.rightStick, Vector2.right);
            yield return new WaitForSeconds(0.5f);
            Set(_pad.rightStick, Vector2.zero);
            yield return null;
            Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(yaw, gc.CameraRig.ViewTransform.eulerAngles.y)), 20f);
        }

        [UnityTest]
        public IEnumerator DyingWithTheBackpackOpen_ShowsTheDeathPageAlone()
        {
            yield return StartGame(4345);
            GameController gc = Game;
            gc.Ui.OpenInventory();
            yield return null;
            Assert.IsTrue(gc.Ui.WindowOpen);
            gc.Session.DamagePlayer(1000f, "a test");
            yield return null;
            Assert.IsTrue(gc.IsDead);
            Assert.IsFalse(gc.Ui.WindowOpen, "nothing lies over the page");
            Assert.AreNotEqual(DisplayStyle.None, gc.Ui.DeathPage.style.display.value);
        }

        [UnityTest]
        public IEnumerator DyingFarFromTheBed_WakesUpBesideItOnTheGround()
        {
            yield return StartGame(20261107, coast: true);
            GameController gc = Game;
            Structure bed = BedBeside(gc);
            gc.Session.Creative.EnableDeveloperTools();
            Vec3 far = bed.Position + new Vec3(2000f, 0f, 0f);
            yield return gc.TeleportTo(far.ToUnity(), "Far away", true, 90f);
            Assert.Greater(Vec3.DistanceXZ(gc.Session.Player.Position, bed.Position), 1500f);
            Assert.IsTrue(gc.Woods.StandAround(gc.Player.transform.position, GameController.WoodsSight), "The trees stand in the first moment somewhere else");
            yield return TheViewStaysBehind(gc, "after a journey");
            // Whoever goes on for two kilometres is moved back to the middle together with the world.
            int shifts = gc.OriginShifts;
            gc.ShiftOrigin(new Vector3(1536f, 0f, -1536f));
            Assert.Greater(gc.OriginShifts, shifts);
            yield return TheViewStaysBehind(gc, "after the world has moved");
            gc.Session.DamagePlayer(1000f, "a test");
            yield return null;
            Assert.IsTrue(gc.IsDead);
            Assert.IsTrue(gc.Session.Respawn().Ok);
            gc.OnRespawned();
            float timeout = Time.realtimeSinceStartup + 120f;
            while (gc.Respawning && Time.realtimeSinceStartup < timeout) yield return null;
            Assert.IsFalse(gc.Respawning);
            Assert.IsTrue(gc.Woods.StandAround(gc.Player.transform.position, GameController.WoodsSight), "The trees stand when the page goes");
            yield return new WaitForSeconds(2f);
            Assert.Less(Vec3.Distance(gc.Session.Player.Position, bed.Position), 5f);
            Assert.IsTrue(Physics.Raycast(gc.Player.transform.position + Vector3.up, Vector3.down, 2.5f, ~0, QueryTriggerInteraction.Ignore), "Something solid is underfoot");
        }

        private static IEnumerator TheViewStaysBehind(GameController gc, string when)
        {
            for (int frame = 0; frame < 5; frame++)
            {
                yield return null;
                Assert.Less(Vector3.Distance(gc.CameraRig.Camera.transform.position, gc.Player.transform.position), 12f, $"The camera is with the survivor {when} (frame {frame})");
            }
        }

        private static Structure BedBeside(GameController gc)
        {
            WorldState w = gc.Session.World;
            Vec3 at = gc.Session.Player.Position + new Vec3(2f, 0f, 0f);
            BuildingDefinition def = gc.Session.Content.Buildings.Values.First(b => b.IsBed && b.Buildable);
            Structure bed = StructureFactory.Create(w, def, new Vec3(at.X, w.Layout.HeightAt(at.X, at.Z), at.Z), 0f, StructureState.Complete);
            StructureFactory.InitializeComponents(w, gc.Session.Content, bed);
            w.AddStructure(bed);
            gc.Session.Player.SpawnStructureId = bed.Id;
            return bed;
        }
    }
}
