using System.Collections;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;
using Vec3 = Afterfall.Core.Vec3;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The world behind the main menu. It is built by the same code as a game, but only to be looked at: no controls, no
    /// interface, no sounds, no navigation, no saves, and of the simulation only the clock and the street traffic run.
    /// </summary>
    public sealed partial class GameController
    {
        /// <summary>Where the menu's camera and the survivor stand, in metres from the middle of Northbridge's central junction.</summary>
        internal struct MenuView
        {
            public Vector3 From, To, LookAt;
            public Vector2 Survivor;
            public float Yaw, FieldOfView, Hour, Rain;

            /// <summary>Dusk after rain: the survivor on a corner, looking up the avenue at the lit windows.</summary>
            public static MenuView Dusk => new MenuView
            {
                From = new Vector3(10.1f, 1.72f, -10.4f), To = new Vector3(8.7f, 1.98f, -9.3f), LookAt = new Vector3(-10f, 7.2f, 44f),
                Survivor = new Vector2(9.1f, -5.4f), Yaw = -28f, FieldOfView = 50f, Hour = 19.35f, Rain = 0.4f
            };
        }

        /// <summary>Seconds the menu's camera takes from one end of its path to the other.</summary>
        private const float MenuDrift = 48f;

        /// <summary>How long the view may stay hidden waiting for its last buildings.</summary>
        private const float MenuPatience = 25f;

        /// <summary>True for the world behind the main menu, which nobody plays.</summary>
        public bool Backdrop { get; private set; }

        /// <summary>The menu's view is complete and can be shown.</summary>
        public bool BackdropReady { get; private set; }

        private MenuView _menuView;
        private float _drift;

        internal static GameController CreateBackdrop(GameBootstrap app, GameSession session, MenuView view)
        {
            var gc = new GameObject("Menu view").AddComponent<GameController>();
            gc.App = app;
            gc.Session = session;
            gc.Backdrop = true;
            gc._menuView = view;
            gc.StartCoroutine(gc.BuildWorld());
            return gc;
        }

        /// <summary>A world for the menu to look at: Northbridge on the first evening, with nobody dangerous in it. Safe on a worker thread.</summary>
        internal static GameSession MenuWorld(Afterfall.Domain.Content.ContentDatabase content, MenuView view)
        {
            GameSettings settings = GameSettings.FromPreset(DifficultyPreset.Survival);
            settings.WorldVersion = 3;
            settings.BasinContent = GameSettings.HillsideContent;
            settings.EnemyDensity = 0f;
            // A menu can stay open for long, so its evening passes no faster than a real one.
            settings.DayLengthMinutes = 24f * 60f;
            GameSession session = NewGameFactory.Create(content, 20261107, settings);
            WorldState world = session.World;
            world.Clock.Advance((view.Hour / 24.0 - world.Clock.TimeOfDay01 + 1.0) % 1.0 * world.Clock.DayLengthSeconds);
            Vec3 centre = NorthbridgeJunction.Centre;
            world.Player.Position = world.Layout.Ground(centre.X + view.Survivor.x, centre.Z + view.Survivor.y);
            world.Player.Yaw = view.Yaw;
            if (world.Player.Inventory.AddUpTo("bag_field_pack", 1) > 0)
                for (int i = 0; i < world.Player.Inventory.SlotCount; i++)
                    if (world.Player.Inventory.GetSlot(i).ItemId == "bag_field_pack") session.Wear(i);
            return session;
        }

        private void ShowProgress(string text)
        {
            if (!Backdrop) Ui.ShowLoading(text);
        }

        private IEnumerator OpenBackdrop()
        {
            // Nothing here answers to anybody: the body only breathes and the camera follows its own path.
            Player.enabled = false;
            CameraRig.enabled = false;
            CameraRig.Tactical.enabled = false;
            CameraRig.Camera.GetComponent<Unity.Cinemachine.CinemachineBrain>().enabled = false;
            CameraRig.Camera.GetComponent<AudioListener>().enabled = false;
            Vector3 feet = Player.transform.position;
            feet.y = GroundHeight(feet);
            Player.transform.position = feet;
            InitializeCityLights();
            InitializeWetStreets();
            Wet.Hold(_menuView.Rain);
            MoveMenuCamera(0f);
            Running = true;

            // Shown once the streets are painted and no building has been added for a while.
            float started = Time.realtimeSinceStartup, quiet = 0f;
            int stood = -1;
            while (quiet < 0.8f && Time.realtimeSinceStartup - started < MenuPatience)
            {
                yield return null;
                int standing = Chunks.DetailedChunks + Chunks.SkylineChunks + Chunks.PropChunks + CityBuildings.BuiltFloors + TerrainTiles.AppliedTiles;
                bool still = standing == stood && Streets.Settled && TerrainTiles.PaintingTiles == 0;
                quiet = still ? quiet + Mathf.Min(Time.unscaledDeltaTime, 0.1f) : 0f;
                stood = standing;
            }
            _drift = 0f;
            BackdropReady = true;
        }

        private void UpdateBackdrop()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            Session.World.Clock.Advance(dt);
            Session.Traffic.Step(dt);
            Player.Rig.Animate(0f, false, true, dt);
            MoveMenuCamera(dt);
            UpdateCityLights();
        }

        // There and back again along a short line, slowest at its ends, so the picture never cuts.
        private void MoveMenuCamera(float dt)
        {
            _drift += dt / MenuDrift;
            float t = 0.5f - 0.5f * Mathf.Cos(_drift * Mathf.PI);
            Camera cam = CameraRig.Camera;
            Vector3 from = MenuPoint(Vector3.Lerp(_menuView.From, _menuView.To, t));
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(MenuPoint(_menuView.LookAt) - from));
            cam.fieldOfView = _menuView.FieldOfView;
        }

        private Vector3 MenuPoint(Vector3 p)
        {
            Vec3 centre = NorthbridgeJunction.Centre;
            return new Vec3(centre.X + p.x, Session.World.Layout.HeightAt(centre.X, centre.Z) + p.y, centre.Z + p.z).ToUnity();
        }
    }
}
