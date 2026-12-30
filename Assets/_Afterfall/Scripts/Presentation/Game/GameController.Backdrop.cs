using System.Collections;
using System.Collections.Generic;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;
using Vec3 = Afterfall.Core.Vec3;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The world behind the main menu. It is built by the same code as a game, but only to be looked at: no controls, no
    /// interface, no sounds, no navigation, no saves, and of the simulation only the clock, the streaming and the street traffic run.
    /// </summary>
    public sealed partial class GameController
    {
        /// <summary>Seconds the menu's camera takes from one end of its path to the other.</summary>
        private const float MenuDrift = 48f;

        /// <summary>How long the view may stay hidden waiting for its last buildings.</summary>
        private const float MenuPatience = 25f;

        /// <summary>How far around the camera everything has to stand before the view is shown (m).</summary>
        private const float MenuSight = 420f;

        /// <summary>Nobody else stands this close to the survivor or the camera (m).</summary>
        private const float MenuRoom = 7f;

        /// <summary>True for the world behind the main menu, which nobody plays.</summary>
        public bool Backdrop { get; private set; }

        /// <summary>The menu's view is complete and can be shown.</summary>
        public bool BackdropReady { get; private set; }

        /// <summary>
        /// Nothing the wet street shows is still on its way: the roofs are known as they stand, and the lamps' light lies in the streets. What
        /// came later would change the picture under the eyes of whoever looks at the menu.
        /// </summary>
        internal bool StreetsSettled => Wet.RoofsKnown && CityNight.Streets.LiesAround(CameraRig.Camera.transform.position.ToWorld(), MenuSight);

        /// <summary>What the view waited for, and when (the tour).</summary>
        internal string BackdropStages { get; private set; } = "";

        private MenuView _menuView;
        private float _drift, _begun;

        internal static GameController CreateBackdrop(GameBootstrap app, GameSession session, MenuView view)
        {
            var gc = new GameObject("Menu view").AddComponent<GameController>();
            gc.App = app;
            gc.Session = session;
            gc.Backdrop = true;
            gc._menuView = view;
            gc._begun = Time.realtimeSinceStartup;
            gc.StartCoroutine(gc.BuildWorld());
            return gc;
        }

        /// <summary>A world for the menu to look at: Northbridge on the first evening, with nobody dangerous in it. Safe on a worker thread.</summary>
        internal static GameSession MenuWorld(Afterfall.Domain.Content.ContentDatabase content, MenuView view)
        {
            GameSettings settings = GameSettings.FromPreset(DifficultyPreset.Survival);
            settings.WorldVersion = 3;
            settings.BasinContent = GameSettings.FurnishedCoastContent;
            settings.EnemyDensity = 0f;
            // A menu can stay open for long, so its evening passes no faster than a real one.
            settings.DayLengthMinutes = 24f * 60f;
            GameSession session = NewGameFactory.Create(content, 20261107, settings);
            WorldState world = session.World;
            world.Clock.Advance((view.Hour / 24.0 - world.Clock.TimeOfDay01 + 1.0) % 1.0 * world.Clock.DayLengthSeconds);
            Vec3 centre = NorthbridgeJunction.Centre;
            world.Player.Position = world.Layout.Ground(centre.X + view.Survivor.x, centre.Z + view.Survivor.y);
            world.Player.Yaw = view.Yaw;
            // The parked cars, the stalls and the street furniture of the city, which a new game first has around its own start.
            session.Streaming.Warm(world.Player.Position);
            // The survivor has this corner to himself: whoever waits here would stand in the picture or in front of the lens.
            // The streaming makes the people of a street again unless they are known to have gone.
            var near = new List<Afterfall.Domain.Colony.ColonistState>();
            Vec3 lens = new Vec3(centre.X + view.From.x, 0f, centre.Z + view.From.z);
            foreach (Afterfall.Domain.Colony.ColonistState c in world.Colonists.Values)
                if (Vec3.DistanceXZ(c.Position, world.Player.Position) < MenuRoom || Vec3.DistanceXZ(c.Position, lens) < MenuRoom) near.Add(c);
            foreach (Afterfall.Domain.Colony.ColonistState c in near)
            {
                world.Colonists.Remove(c.Id);
                if (c.SeedKey.Length > 0) world.Outbreak.Gone.Add(c.SeedKey);
            }
            if (world.Player.Inventory.AddUpTo("bag_field_pack_army", 1) > 0)
                for (int i = 0; i < world.Player.Inventory.SlotCount; i++)
                    if (world.Player.Inventory.GetSlot(i).ItemId == "bag_field_pack_army") session.Wear(i);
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

            // Shown once the city stands as far as the avenue can be followed. What is still missing beyond it is lost in the haze.
            float started = Time.realtimeSinceStartup, quiet = 0f, waited = 0f;
            BackdropStages = $"playing field after {started - _begun:0.0} s";
            int stood = -1;
            string last = null;
            bool cast = false;
            while (quiet < 0.5f && waited < MenuPatience)
            {
                yield return null;
                waited = Time.realtimeSinceStartup - started;
                Vector3 eye = CameraRig.Camera.transform.position.ToWorld();
                bool wooded = Woods.StandAround(CameraRig.Camera.transform.position, MenuSight);
                string missing = !Chunks.CompleteAround(eye, MenuSight) ? "buildings" : !Streets.LaidAround(eye, MenuSight) ? "streets" :
                    !wooded ? "woods" : TerrainTiles.PaintingTiles > 0 ? "ground" : CityBuildings.BuiltFloors != stood ? "rooms" : null;
                stood = CityBuildings.BuiltFloors;
                // Where the walls are that puddles mirror is looked up once all of them stand.
                if (missing != null) cast = false;
                else if (!cast)
                {
                    cast = true;
                    Wet.Recast();
                }
                missing ??= !Wet.RoofsKnown ? "roofs" : !CityNight.Streets.LiesAround(eye, MenuSight) ? "lamps" : null;
                quiet = missing == null ? quiet + Mathf.Min(Time.unscaledDeltaTime, 0.1f) : 0f;
                if (missing != null && missing != last) BackdropStages += $", {missing} from {waited:0.0} s";
                last = missing ?? last;
            }
            BackdropStages += $", shown at {waited:0.0} s";
            _drift = 0f;
            CityNight.Settle(CameraRig.Camera.transform.position);
            BackdropReady = true;
        }

        private void UpdateBackdrop()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            Session.World.Clock.Advance(dt);
            Session.Traffic.Step(dt);
            Session.Streaming.Update(dt);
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
            Vector3 from = MenuPoint(_menuView.Eye(t));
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
