using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using Afterfall.Presentation.UI;
using Afterfall.Services;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Runs one game session in the scene: builds the world view, owns the player, cameras,
    /// controllers and UI attachment, advances the simulation, and routes input by mode
    /// (third person, strategic view, building, windows, death).
    /// </summary>
    public sealed partial class GameController : MonoBehaviour
    {
        public const float AutosaveInterval = 300f;

        private readonly List<System.IDisposable> _subscriptions = new List<System.IDisposable>();
        private readonly Dictionary<string, float> _throttle = new Dictionary<string, float>();
        private IInteractable _target;

        /// <summary>The chest of the person the survivor could speak to now; null when it is nobody.</summary>
        internal Vector3? PersonAhead => (_target is ColonistView || _target is StreetPedestrian) && (Component)_target != null ? _target.FocusPoint : (Vector3?)null;

        private float _holdTick;
        private float _demolishHold;
        private float _autosave = AutosaveInterval;
        private Transform _worldRoot;
        private NavMeshSurface _surface;
        private AsyncOperation _navOp;

        public GameBootstrap App { get; private set; }
        public GameSession Session { get; private set; }
        public GameInput Input => App.Input;
        public AppSettings Settings => App.Settings;
        public UiManager Ui => App.Ui;
        public PlayerCharacter Player { get; private set; }
        public CameraRig CameraRig { get; private set; }
        public WorldSync Sync { get; private set; }
        public BuildController Build { get; private set; }
        public TacticalController Tactical { get; private set; }
        /// <summary>Props, the city and the far terrain of a chunked world (null otherwise).</summary>
        public ChunkViews Chunks { get; private set; }

        /// <summary>Draws the trees of the countryside, near and far.</summary>
        public Woods Woods { get; private set; }

        /// <summary>The city's real buildings around the survivor, with their floors and lifts (chunked worlds only).</summary>
        public CityBuildingViews CityBuildings { get; private set; }

        /// <summary>
        /// The anchor of everything placed in world coordinates (terrain, props, the city, water,
        /// entities): it sits at minus the floating origin, so its children keep world-space local positions.
        /// </summary>
        public Transform WorldRoot => _worldRoot;

        /// <summary>Scheduled traffic on the coastal map.</summary>
        public TransitFleet Fleet { get; private set; }
        /// <summary>The terrain tiles streamed around the survivor.</summary>
        public TerrainStreamer TerrainTiles { get; private set; }
        public AudioDirector Audio { get; private set; }

        /// <summary>Doors colonists open on their way and close behind them.</summary>
        public DoorTraffic Doors { get; private set; }

        /// <summary>Map textures shared by the world map and the minimap.</summary>
        public Afterfall.Presentation.UI.MapTextures Maps { get; private set; }
        public bool Running { get; private set; }
        public bool NavReady { get; private set; }
        /// <summary>The slot "Save game" writes: the run's own.</summary>
        public string CurrentSlot { get; private set; } = "";
        public double Playtime { get; private set; }
        public string CurrentPrompt { get; private set; }

        public bool IsDead => Session.Player.Vitals.IsDead || Session.LeftFrom != null;
        public bool GameplayInputActive => LookInputActive && !Player.Abed;
        public bool LookInputActive => Running && !Backdrop && !Ui.AnyWindowOpen && !CameraRig.TacticalActive && !IsDead;
        public bool TacticalInputActive => Running && CameraRig.TacticalActive && !Ui.AnyWindowOpen && !Ui.Typing;
        public bool PlacementInputActive => Running && Build.IsPlacing && !Ui.AnyWindowOpen && !IsDead;

        public static GameController Create(GameBootstrap app, GameSession session, string slot, double playtime = 0)
        {
            var go = new GameObject("Game");
            var gc = go.AddComponent<GameController>();
            gc.App = app;
            gc.Session = session;
            gc.CurrentSlot = slot;
            gc.Playtime = playtime;
            gc.StartCoroutine(gc.BuildWorld());
            return gc;
        }

        private IEnumerator BuildWorld()
        {
            ShowProgress("Shaping the land…");
            yield return null;
            ProceduralTextures.PrewarmCatalogue();
            _worldRoot = new GameObject("World").transform;
            // The basin starts with its floating origin near the survivor (a save may be far from the corner).
            Vec3 start = Session.Player.Position;
            Conversions.Origin = Session.World.Layout.IsChunked
                ? new Vector3(Mathf.Round(start.X / OriginStep) * OriginStep, 0f, Mathf.Round(start.Z / OriginStep) * OriginStep)
                : Vector3.zero;
            _worldRoot.position = -Conversions.Origin;
            Shader.SetGlobalVector("_AfterfallOrigin", new Vector4(Conversions.Origin.x, 0f, Conversions.Origin.z, 0f));
            _worldRoot.SetParent(transform, false);
            TerrainTiles = gameObject.AddComponent<TerrainStreamer>();
            TerrainTiles.Initialize(this, Session.World.Layout, Session.World.Seed, _worldRoot);
            // The ground around the survivor is built before play begins; the rest streams in.
            yield return TerrainTiles.BuildAround(Session.Player.Position.ToUnity(), WorldBuilder.TileSize * 0.75f);
            CharacterModels.Preload();
            WorldBuilder.BuildWater(Session.World.Layout, _worldRoot);
            WorldBuilder.BuildBoundary(Session.World.Layout, _worldRoot);
            yield return null;
            ShowProgress("Raising ruins…");
            yield return null;
            if (Session.World.Layout.IsChunked)
            {
                // The basin: props, the city and the far terrain stream around the camera.
                Chunks = gameObject.AddComponent<ChunkViews>();
                Chunks.Initialize(this, Session.World.Layout, _worldRoot);
                CityBuildings = gameObject.AddComponent<CityBuildingViews>();
                CityBuildings.Initialize(this, Session.World.Layout, _worldRoot);
                LayStreets();
                DayNightCycle.FogScale = 0.33f;
            }
            else
            {
                WorldBuilder.BuildProps(Session.World.Layout, _worldRoot);
                DayNightCycle.FogScale = 1f;
            }
            yield return VehicleKit.Ready();
            ShowProgress("Growing the forest…");
            yield return null;
            Woods = gameObject.AddComponent<Woods>();
            Woods.Initialize(this, Session.World.Layout, _worldRoot);

            if (!Backdrop) Maps = new Afterfall.Presentation.UI.MapTextures(Session.World);
            Sync = new GameObject("Entities").AddComponent<WorldSync>();
            Sync.transform.SetParent(_worldRoot, false);
            Sync.Initialize(this);
            Doors = new DoorTraffic(this);
            Session.Colony.Movement = new NavColonistMovement(this);
            Session.Animals.Movement = new NavAnimalMovement(this);
            yield return null;

            Vector3 spawn = Session.Player.Position.ToUnity();
            spawn.y = Mathf.Max(spawn.y, GroundHeight(spawn)) + 0.1f;
            Player = PlayerCharacter.Create(this, spawn, Session.Player.Yaw);
            Player.transform.SetParent(transform, true);
            CameraRig = CameraRig.Create(this, Player.transform, Settings);
            CameraRig.transform.SetParent(transform, true);
            if (Session.World.Layout.IsChunked) CameraRig.SetViewDistance(3200f);
            // A game saved at the wheel continues at the wheel.
            if (Session.Player.InVehicle && Sync.VehicleViewOf(Session.Player.VehicleId) is VehicleView seat)
            {
                Player.SitIn(seat);
                CameraRig.SetVehicle(true);
                seat.SetCameraIgnored(true);
            }
            else if (Session.Player.InVehicle) Session.Vehicles.ForceExit();
            if (Session.World.Layout.Chunks is BasinWorld coast && coast.IsCoast)
            {
                Fleet = gameObject.AddComponent<TransitFleet>();
                Fleet.Initialize(this, coast);
            }
            gameObject.AddComponent<DayNightCycle>().Initialize(this);
            gameObject.AddComponent<WeatherView>().Initialize(this);
            if (Backdrop)
            {
                yield return OpenBackdrop();
                yield break;
            }
            Build = gameObject.AddComponent<BuildController>();
            Build.Initialize(this);
            Tactical = new GameObject("Tactical").AddComponent<TacticalController>();
            Tactical.transform.SetParent(transform, false);
            Tactical.Initialize(this);
            gameObject.AddComponent<DebugOverlay>().Initialize(this);
            Audio = new GameObject("Audio").AddComponent<AudioDirector>();
            Audio.transform.SetParent(transform, false);
            Audio.Initialize(this);
            InitializeGear();
            Session.Zombies.Adapter = new NavZombieAdapter(this);
            InitializeAreas();
            Subscribe();
            Ui.AttachGame(this);
            Running = true;
            StartCoroutine(BakeNavMesh());
            if (App.OpensOnStreets) yield return WaitForSurroundings();
            Ui.HideLoading();
            Ui.Toast(Session.World.Metrics.Saves == 0 && Session.Now < 5
                ? OpeningWords()
                : $"Welcome back. {Session.World.Clock.FormatTime()}.", Severity.Info);
        }

        private readonly List<NavMeshBuildMarkup> _navMarkup = new List<NavMeshBuildMarkup>();
        private readonly List<NavMeshBuildSource> _navSources = new List<NavMeshBuildSource>();

        // An unrestricted window bake can occupy every job worker while the
        // main thread waits for PhysX. Leave workers for simulation and rendering.
        // The streamed world uses a translated, axis-aligned volume. Delegate
        // other collection modes and authored modifier volumes to the package.
        private AsyncOperation UpdateNavigation()
        {
            if (NavMeshModifierVolume.activeModifiers.Count != 0)
                return _surface.UpdateNavMesh(_surface.navMeshData);

            var settings = _surface.GetBuildSettings();
            int workers = Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobWorkerCount;
            settings.maxJobWorkers = (uint)Mathf.Clamp(workers - 2, 1, 2);
            // A map no larger than the window is baked whole.
            var local = NavWindowed ? new Bounds(_surface.center, _surface.size)
                : new Bounds(NavWindowCenter(Vector3.zero), new Vector3(NavWindow, Session.World.Layout.MaxHeight + 120f, NavWindow));
            var world = new Bounds(_worldRoot.TransformPoint(local.center), local.size);
            world.Expand(new Vector3(settings.agentRadius, 0, settings.agentRadius));
            _navMarkup.Clear();
            foreach (var modifier in NavMeshModifier.activeModifiers)
            {
                if (!modifier.AffectsAgentType(settings.agentTypeID) ||
                    (_surface.layerMask & (1 << modifier.gameObject.layer)) == 0) continue;
                _navMarkup.Add(new NavMeshBuildMarkup
                {
                    root = modifier.transform, ignoreFromBuild = modifier.ignoreFromBuild,
                    overrideArea = modifier.overrideArea, area = modifier.area,
                    applyToChildren = modifier.applyToChildren,
                    overrideGenerateLinks = modifier.overrideGenerateLinks, generateLinks = modifier.generateLinks
                });
            }
            _navSources.Clear();
            if (NavWindowed) NavMeshBuilder.CollectSources(world, _surface.layerMask, _surface.useGeometry, _surface.defaultArea, _navMarkup, _navSources);
            else NavMeshBuilder.CollectSources(_worldRoot, _surface.layerMask, _surface.useGeometry, _surface.defaultArea, _navMarkup, _navSources);
            KeepOffTheRocks(_navSources);
            Woods.AddNavSources(_navSources, NavWindowed ? _navCenter : local.center, NavWindowed ? Woods.NavRadius : NavWindow);
            _navSources.RemoveAll(source => source.component != null &&
                (source.component.TryGetComponent<NavMeshAgent>(out _) || source.component.TryGetComponent<NavMeshObstacle>(out _)));
            return NavMeshBuilder.UpdateNavMeshDataAsync(_surface.navMeshData, settings, _navSources, local);
        }

        private IEnumerator BakeNavMesh()
        {
            yield return null;
            _surface = _worldRoot.gameObject.AddComponent<NavMeshSurface>();
            _surface.collectObjects = CollectObjects.Children;
            _surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            _surface.layerMask = Layers.Mask(Layers.Terrain, Layers.Prop, Layers.Resource, Layers.Structure) | 1;
            _surface.overrideVoxelSize = true;
            _surface.voxelSize = 0.22f;
            _surface.overrideTileSize = true;
            _surface.tileSize = 128;
            // A world larger than the window is baked only around the survivor, and the window
            // follows them (only the tiles that changed are rebuilt, in the background).
            if (Session.World.Layout.Size > NavWindow)
            {
                _surface.collectObjects = CollectObjects.Volume;
                _navCenter = NavWindowCenter(Player.transform.position.ToWorld());
                _surface.center = _navCenter;
                _surface.size = new Vector3(NavWindow, Session.World.Layout.MaxHeight + 120f, NavWindow);
            }
            // The data is built relative to the world anchor, so its tiles are in world coordinates
            // and stay valid when the floating origin moves the anchor.
            _surface.navMeshData = new NavMeshData(_surface.agentTypeID) { position = _worldRoot.position };
            _surface.AddData();
            // A window is baked again when more of the forest has come up; a whole map only once.
            for (float t = 0f; !NavWindowed && !Woods.Settled && t < 5f; t += Time.unscaledDeltaTime) yield return null;
            _navOp = UpdateNavigation();
            while (_navOp != null && !_navOp.isDone) yield return null;
            NavReady = true;
        }

        // ------------------------------------------------------------------ floating origin (the 64 km basin)

        private const float OriginShiftDistance = 2048f, OriginStep = 512f;

        /// <summary>How many times the floating origin has moved (diagnostics, the tour).</summary>
        public int OriginShifts { get; private set; }

        /// <summary>
        /// Keeps Unity's coordinates small in the basin: once the survivor is more than 2 km from Unity's
        /// origin, the world anchor, the survivor and the camera move back by a multiple of 512 m and the
        /// origin moves forward by as much. The NavMesh is re-registered, agents re-placed, ground cover
        /// rebuilt and the shaders' world-space offsets updated; nothing in the simulation changes.
        /// </summary>
        private void UpdateFloatingOrigin()
        {
            if (!Session.World.Layout.IsChunked || Player == null || _worldRoot == null) return;
            Vector3 p = Player.transform.position;
            float far = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z));
            if (far < OriginShiftDistance) return;
            // Where hands and feet are going is a place in Unity's coordinates: what they have begun is finished first.
            if (far < OriginShiftDistance + OriginStep && (Player.Occupied || Player.AutoStepping)) return;
            ShiftOrigin(new Vector3(Mathf.Round(p.x / OriginStep) * OriginStep, 0f, Mathf.Round(p.z / OriginStep) * OriginStep));
        }

        /// <summary>Moves the floating origin by <paramref name="delta"/> (Unity metres, x and z).</summary>
        public void ShiftOrigin(Vector3 delta)
        {
            Conversions.Origin += delta;
            _worldRoot.position = -Conversions.Origin;
            // At the wheel or on a ladder the survivor moves with the world (placed from the vehicle or the ladder).
            if (Player.Climbing) Player.transform.position -= delta;
            else if (Player.Vehicle == null) Player.Teleport(Player.transform.position - delta);
            CameraRig.OnWorldShifted(-delta);
            Shader.SetGlobalVector("_AfterfallOrigin", new Vector4(Conversions.Origin.x, 0f, Conversions.Origin.z, 0f));
            Physics.SyncTransforms();
            if (_surface != null)
            {
                _surface.RemoveData();
                _surface.AddData();
            }
            Sync.OnWorldShifted();
            OriginShifts++;
        }

        /// <summary>Side of the square NavMesh window baked around the survivor in a large world.</summary>
        public const float NavWindow = 512f;
        private const float NavRecenter = 80f;
        private Vector3 _navCenter;
        private readonly List<Rect> _navDirty = new List<Rect>();
        private float _navNextBake;

        public bool NavWindowed => _surface != null && _surface.collectObjects == CollectObjects.Volume;

        /// <summary>Centre of the NavMesh window (large worlds) and whether a (re)bake is running.</summary>
        public Vector3 NavWindowCentre => _navCenter;
        public bool NavBaking => _navOp != null && !_navOp.isDone;

        /// <summary>
        /// New walkable ground or obstacles (a terrain tile, a city chunk's buildings) arrived in a world
        /// rectangle: the NavMesh window is rebaked if it overlaps.
        /// </summary>
        public void MarkNavDirty(Rect world)
        {
            if (NavWindowed) _navDirty.Add(world);
        }

        private Vector3 NavWindowCenter(Vector3 p)
        {
            float half = NavWindow * 0.5f, size = Session.World.Layout.Size;
            return new Vector3(Mathf.Clamp(Mathf.Round(p.x / 16f) * 16f, half, size - half), (Session.World.Layout.MaxHeight + 120f) * 0.5f - 60f,
                Mathf.Clamp(Mathf.Round(p.z / 16f) * 16f, half, size - half));
        }

        /// <summary>Moves the NavMesh window when the survivor has gone far enough from its centre, or rebakes it for new ground in it (at most every 1.5 s).</summary>
        private void UpdateNavWindow()
        {
            if (!NavReady || !NavWindowed || (_navOp != null && !_navOp.isDone)) return;
            Vector3 c = NavWindowCenter(Player.transform.position.ToWorld());
            bool moved = Mathf.Abs(c.x - _navCenter.x) >= NavRecenter || Mathf.Abs(c.z - _navCenter.z) >= NavRecenter;
            var window = new Rect(_navCenter.x - NavWindow * 0.5f, _navCenter.z - NavWindow * 0.5f, NavWindow, NavWindow);
            bool newGround = false;
            foreach (Rect r in _navDirty)
                if (r.Overlaps(window)) newGround = true;
            if (!moved && !(newGround && Time.unscaledTime >= _navNextBake)) return;
            _navDirty.Clear();
            _navNextBake = Time.unscaledTime + 1.5f;
            if (moved) _navCenter = c;
            _surface.center = _navCenter;
            _surface.navMeshData.position = _worldRoot.position;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            _navOp = UpdateNavigation();
            float ms = (float)sw.Elapsed.TotalMilliseconds;
            SlowestNavStartMs = Mathf.Max(SlowestNavStartMs, ms);
            RecordStreamingTime(ms);
        }

        /// <summary>The longest the main thread spent starting a NavMesh rebake (collecting its sources), in ms (performance checks).</summary>
        public float SlowestNavStartMs { get; set; }

        // Spreading work within each streamer still allows all streamers to hit
        // their limits in the same Update. Give navigation and ground priority.
        private int _integrationFrame = -1;
        private float _integrationMs;

        internal float StreamingThisFrameMs => _integrationFrame == Time.frameCount ? _integrationMs : 0f;

        internal void RecordStreamingTime(float milliseconds)
        {
            if (_integrationFrame != Time.frameCount)
            {
                _integrationFrame = Time.frameCount;
                _integrationMs = 0;
            }
            _integrationMs += milliseconds;
        }

        // Use the previous wall frame, including OS and render waits, as a backoff
        // signal. Never slow the initial build or an awaited travel destination.
        internal bool SceneryUnderLoad => Running && !Backdrop && !Respawning && !Teleporting && !Travelling &&
            Time.unscaledDeltaTime > 1f / 60f;

        internal bool DeferScenery(ref bool deferred)
        {
            // Never defer twice in a row, even during a continuous arrival burst.
            float limit = SceneryUnderLoad ? .6f : Respawning || Backdrop && !BackdropReady ? 6f : 1.5f;
            deferred = !deferred && _integrationFrame == Time.frameCount && _integrationMs >= limit;
            return deferred;
        }

        private void Subscribe()
        {
            EventBus bus = Session.Events;
            _subscriptions.Add(bus.Subscribe<Notification>(Ui.Tell));
            _subscriptions.Add(bus.Subscribe<SaveCompleted>(OnSaved));
            bus.HandlerFailed += (e, ex) => Debug.LogException(ex);
        }

        // A teleport can discard the view owning a still-running floor, chunk or
        // tree job. Keep the task until completion even when its result is dropped.
        // Only CPU work independent of the main thread may be submitted here.
        private readonly List<Task> _scenery = new List<Task>();

        internal Task<T> PrepareScenery<T>(System.Func<T> build)
        {
            var job = Task.Run(build);
            _scenery.Add(job);
            return job;
        }

        private bool _stopping;

        internal void FinishBackgroundWork()
        {
            if (_stopping) return;
            _stopping = true;
            Running = false;
            FreezeTime(false);
            App.Saves.Finish();
            // Loading, trips and the streaming components can queue work even while Running is
            // false. Stop the producers first, including during a partial load or script reload.
            ReelIn();
            StopAllCoroutines();
            if (Chunks != null) Chunks.enabled = false;
            if (TerrainTiles != null) TerrainTiles.enabled = false;
            if (CityBuildings != null) CityBuildings.StopAllCoroutines();
            if (_surface != null && _surface.navMeshData != null && NavBaking)
                UnityEngine.AI.NavMeshBuilder.Cancel(_surface.navMeshData);
            _navOp = null;
            Maps?.FinishRendering();
            if (TerrainTiles != null) TerrainTiles.FinishPainting();
            foreach (var job in _scenery)
            {
                try { job.GetAwaiter().GetResult(); }
                catch (System.Exception ex) { Debug.LogException(ex); }
            }
            _scenery.Clear();
            try { Session?.Routes.Shutdown(); }
            catch (System.Exception ex) { Debug.LogException(ex); }
            try { Session?.World.Layout.FinishChunkRequests(); }
            catch (System.Exception ex) { Debug.LogException(ex); }
        }

        private void OnDestroy()
        {
            FinishBackgroundWork();
            foreach (System.IDisposable s in _subscriptions) s.Dispose();
            _subscriptions.Clear();
            Maps?.Dispose();
            RemoveWindowLinks();
            if (_surface != null)
            {
                NavMeshData data = _surface.navMeshData;
                _surface.RemoveData();
                if (data != null) Destroy(data);
            }
        }

        // ------------------------------------------------------------------ frame loop

        private void Update()
        {
            if (!Running) return;
            if (_scenery.Count != 0) _scenery.RemoveAll(t => t.IsCompletedSuccessfully);
            if (Backdrop)
            {
                UpdateBackdrop();
                return;
            }
            if (!Travelling && !Respawning && !Departing && !SleepKeys()) HandleGlobalInput();
            UpdateInputMaps();
            Session.Paused = IsPausingWindow(Ui.CurrentWindow) || Ui.MenuOpen || Ui.Asking || TacticalPaused || Session.LeftFrom != null;
            FreezeTime(StandsStill);
            if (!Session.Paused)
            {
                Session.Update(Time.deltaTime);
                Playtime += Time.deltaTime;
            }
            UpdateDeparture();
            UpdateCursor();
            UpdateAreas();
            if (Player.Vehicle != null && IsDead) ExitVehicle(true);
            if (Player.Vehicle != null) UpdateVehicleInput();
            else if (Player.Climbing) UpdateClimbPrompt();
            else UpdateInteraction();
            Maps?.Update();
            Vector3 nose = Player.Vehicle != null ? Player.Vehicle.transform.forward : Vector3.zero;
            Session.Routes.Update(Player.transform.position.ToSim(), Time.unscaledDeltaTime, Player.Vehicle != null ? new Vec3(nose.x, 0f, nose.z) : (Vec3?)null);
            Doors?.Update();
            UpdateFloatingOrigin();
            UpdateNavWindow();

            if (!Session.Paused && !IsDead)
            {
                _autosave -= Time.deltaTime;
                if (_autosave <= 0f)
                {
                    _autosave = AutosaveInterval;
                    SaveInBackground(SaveService.AutoSlot);
                }
            }
        }

        private void HandleGlobalInput()
        {
            GameInput i = Input;
            if (i.Listening) return;
            // Words typed into a field are not commands; Esc leaves the field first.
            if (Ui.Typing)
            {
                if (i.Pause.WasPressedThisFrame()) Ui.StopTyping();
                return;
            }
            if (i.Back.WasPressedThisFrame()) StepBack();
            if (i.Pause.WasPressedThisFrame() && !Ui.ListOpen)
            {
                if (Ui.Asking) Ui.CancelQuestion();
                else if (Build.IsPlacing) Build.Cancel();
                else if (Ui.WindowOpen) Ui.CloseWindow();
                else if (CameraRig.TacticalActive) SetTactical(false);
                else if (!IsDead) Ui.OpenPause();
            }
            if (IsDead || Ui.Asking) return;
            bool menuWindow = IsPausingWindow(Ui.CurrentWindow);
            if (i.Inventory.WasPressedThisFrame() && !menuWindow) Ui.ToggleInventory();
            if (i.Build.WasPressedThisFrame() && !menuWindow)
            {
                Build.Cancel();
                Ui.ToggleBuildMenu();
            }
            if (i.ToggleTactical.WasPressedThisFrame() && !Ui.WindowOpen)
            {
                if (Player.Flight.Active) ToastThrottled("Land first (F7) to use the strategic view.", Severity.Warning);
                else if (Player.Vehicle != null) ToastThrottled("Get out of the vehicle to use the strategic view.", Severity.Warning);
                else if (Player.Climbing) ToastThrottled(Player.InWindow ? "Not half way through a window." : "Get off the ladder to use the strategic view.", Severity.Warning);
                else SetTactical(!CameraRig.TacticalActive);
            }
            if (i.QuickSave.WasPressedThisFrame()) SaveInBackground(SaveService.QuickSlot);
            if (i.QuickLoad.WasPressedThisFrame()) QuickLoad();
            if (i.DebugOverlay.WasPressedThisFrame())
            {
                Settings.ShowFps = !Settings.ShowFps;
                Settings.Save();
            }
            if (i.Help.WasPressedThisFrame() && !menuWindow) Ui.OpenHelp();
            if (i.CreativePanel.WasPressedThisFrame() && !menuWindow) Ui.ToggleCreativePanel();
            if (i.FreeFlight.WasPressedThisFrame() && !menuWindow && !Ui.WindowOpen && !CameraRig.TacticalActive)
            {
                if (Player.Vehicle != null) ToastThrottled("Get out of the vehicle first.", Severity.Warning);
                else if (Player.Climbing) ToastThrottled(Player.InWindow ? "Not half way through a window." : "Get off the ladder first.", Severity.Warning);
                else ToggleFlight();
            }
            if (i.WorldMap.WasPressedThisFrame() && !menuWindow) Ui.ToggleWorldMap();
            if (i.MinimapZoomIn.WasPressedThisFrame()) Ui.ZoomMinimap(-1);
            if (i.MinimapZoomOut.WasPressedThisFrame()) Ui.ZoomMinimap(1);

            if (!menuWindow) HandleAreaKeys();
            // At the wheel the hands are taken, and the horn or the radio may have been given one of these keys.
            if (!GameplayInputActive || Player.Vehicle != null) return;
            for (int h = 0; h < i.Hotbar.Length; h++)
                if (i.Hotbar[h].WasPressedThisFrame()) Session.SelectHotbar(h);
            if (i.HotbarStep != 0) Session.SelectHotbar((Session.Player.SelectedHotbar + i.HotbarStep + i.Hotbar.Length) % i.Hotbar.Length);
            if (i.Drop.WasPressedThisFrame())
            {
                OpResult r = Session.DropFromSlot(Session.Player.SelectedHotbar, 1);
                if (r.Ok) Toast(r.Message);
            }
        }

        private void UpdateInputMaps()
        {
            // Never both: the same keys move the survivor and the strategic camera, and only one of them would get each press.
            Input.SetMode(LookInputActive, TacticalInputActive);
        }

        private void UpdateCursor()
        {
            bool free = Ui.AnyWindowOpen || CameraRig.TacticalActive || (IsDead && !Departing);
            CursorLockMode mode = free ? CursorLockMode.None : CursorLockMode.Locked;
            if (Cursor.lockState != mode) Cursor.lockState = mode;
            bool shown = free && !Input.UsingPad;
            if (Cursor.visible != shown) Cursor.visible = shown;
        }

        private static bool IsPausingWindow(IWindow w) => w is PauseWindow || w is SettingsWindow || w is HelpWindow || w is LoadWindow || w is WorldRulesWindow;

        public void SetTactical(bool on)
        {
            if (on == CameraRig.TacticalActive) return;
            Build.Cancel();
            CameraRig.SetTactical(on, Player.transform.position);
            Tactical.SetVisible(on);
        }

        // ------------------------------------------------------------------ interaction

        /// <summary>On a ladder nothing else is used: the prompt says how to climb.</summary>
        private void UpdateClimbPrompt()
        {
            _target = null;
            AimPoint = null;
            CurrentPrompt = Player.OnRungs ? "Climbing — step off at the top or the bottom · [W] up · [S] down" : null;
        }

        private void UpdateInteraction()
        {
            CurrentPrompt = null;
            _target = null;
            if (!GameplayInputActive || Build.IsPlacing) return;
            _target = FindTarget();
            bool here = HoldsHere();
            string prompt = _quiet ? null : _target != null ? _target.Prompt(this) : WaterPrompt();
            // What only stands beside them is used, and neither named for its end nor brought to it by a key held on.
            if (_target != null && AimPoint == null && TornDownAt(_target))
            {
                prompt = PromptText.Instead(prompt, "Hold X", null);
                here &= !Pulls;
            }

            GameInput i = Input;
            // Fuel flowing (pumping, pouring, siphoning): the survivor stays at it; E stops it, and so does a fight.
            if (Session.Fuel.Active && Fights(i)) Session.Fuel.Stop("you let go.");
            if (Session.Fuel.Active)
            {
                Session.Fuel.Level(Session.Fuel.To, out float now, out float cap);
                string from = Session.Fuel.From.Point == Afterfall.Services.FuelPoint.Pump ? "Cranking the pump" : Session.Fuel.From.Point == Afterfall.Services.FuelPoint.Vehicle ? "Siphoning" : "Pouring";
                CurrentPrompt = $"{from} into {Session.Fuel.Describe(Session.Fuel.To)}: {now:0.0} / {cap:0} L (+{Session.Fuel.Moved:0.0} L) · [E] Stop";
                if (i.Interact.WasPressedThisFrame()) Session.Fuel.Stop("you stop.");
                return;
            }
            if (HaulBody(i, prompt)) return;
            RotateUse turn = Session.RotateAt(Near());
            CurrentPrompt = Told(prompt, turn);
            if (i.Engine.WasPressedThisFrame() && _target is VehicleView parked) parked.Secondary(this);
            if (i.Interact.WasPressedThisFrame())
            {
                _holdTick = 0f;
                // Held on from something else, E opens no window.
                _easeRefused = true;
                if (_target != null) _target.Interact(this);
                else if (!_quiet && LooksAtWater(out _, out _)) Warn(DrinkAtWater());
            }
            else if (i.Interact.IsPressed() && _target != null && _target.HoldToInteract)
            {
                _holdTick += Time.deltaTime;
                if (_holdTick >= 0.25f)
                {
                    _target.InteractHeld(this, _holdTick);
                    _holdTick = 0f;
                }
            }

            if (i.Rotate.WasPressedThisFrame()) PressRotate(turn);
            if (i.Lights.WasPressedThisFrame()) ToggleCarriedLight();

            // X at an animal unties its bow tie; at a vehicle that is locked, without its key, it smashes a window.
            bool pull = here && Pulls && !_jobStopped;
            if (pull && _target is AnimalView beast && Session.World.Animals.TryGetValue(beast.Id, out Afterfall.Domain.Animals.AnimalState worn) && worn.BowTie.Length > 0)
            {
                if (HeldLongEnough("Untying the bow tie", 0.6f))
                {
                    OpResult untied = Session.UndressAnimal(beast.Id);
                    Toast(untied.Message, untied.Ok ? Severity.Info : Severity.Warning);
                }
                return;
            }
            if (pull && _target is VehicleView car && Session.World.Vehicles.TryGetValue(car.Id, out Afterfall.Domain.Vehicles.VehicleState cs) && cs.Locked &&
                !Afterfall.Domain.Vehicles.VehicleRules.HasKey(Session.Player.Inventory, cs))
            {
                if (HeldLongEnough("Smashing a window", 1f))
                {
                    OpResult smashed = Session.Vehicles.SmashWindow(car.Id);
                    Toast(smashed.Message, Severity.Warning);
                    if (smashed.Ok) Audio.PlayAt("glass_break", car.transform.position + Vector3.up, 1f);
                }
                return;
            }

            // X at furniture, a locked or boarded door: take it apart, force it, free it. F at a door: board it up.
            if (HoldJob(here))
            {
                _demolishHold = 0f;
                return;
            }

            if (_target is StructureView sv && here && Pulls)
            {
                if (HeldLongEnough("Demolishing " + sv.Def.Name, 1.2f))
                {
                    OpResult r = Session.Demolish(sv.Id);
                    Toast(r.Message, r.Ok ? Severity.Info : Severity.Warning);
                }
            }
            else _demolishHold = 0f;

            UpdateWeapons(i);
        }

        /// <summary>Where the interaction ray met the current target (null when it was found by proximity): picks a vehicle's part.</summary>
        public Vector3? AimPoint { get; private set; }

        private readonly Collider[] _nearTargets = new Collider[64];
        private readonly RaycastHit[] _sightHits = new RaycastHit[32];

        private IInteractable FindTarget()
        {
            AimPoint = null;
            _quiet = false;
            LookForFight();
            Ray ray = CameraRig.AimRay(false);
            float camToPlayer = Vector3.Distance(ray.origin, Player.transform.position + Vector3.up * 1.4f);
            if (Physics.Raycast(ray, out RaycastHit hit, camToPlayer + VehicleService.HailRange, Layers.InteractMask, QueryTriggerInteraction.Collide))
            {
                IInteractable it = hit.collider.GetComponentInParent<IInteractable>();
                if (it != null && !Spent(it) && (hit.distance <= camToPlayer + 3.5f || it is TrafficDriver) &&
                    Vector3.Distance(Player.transform.position, hit.point) <= (it is TrafficDriver ? VehicleService.HailRange : GameSession.InteractRange + 1.2f) && InSight(it, hit.point))
                {
                    // It is what is meant: while it has to wait, nothing beside it gets its keys.
                    Reached how = Taken(it);
                    _quiet = how != Reached.Offered;
                    if (how == Reached.LeftAlone) return null;
                    AimPoint = hit.point;
                    return it;
                }
            }
            // Fallback: the nearest interactable before the player and about where they look (helps at close range).
            Vector3 center = Player.transform.position + Player.transform.forward * 1.2f + Vector3.up;
            int mask = Layers.Mask(Layers.Interactable, Layers.Resource, Layers.Structure, Layers.Prop);
            int count = Physics.OverlapSphereNonAlloc(center, 1.6f, _nearTargets, mask, QueryTriggerInteraction.Collide);
            Collider[] near = count == _nearTargets.Length ? Physics.OverlapSphere(center, 1.6f, mask, QueryTriggerInteraction.Collide) : _nearTargets;
            IInteractable best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < (near == _nearTargets ? count : near.Length); i++)
            {
                Collider c = near[i];
                IInteractable it = c.GetComponentInParent<IInteractable>();
                if (it == null || Spent(it) || !Offers(it)) continue;
                float d = Vector3.Distance(Player.transform.position, it.FocusPoint);
                if (d >= bestD) continue;
                Vector3 point = c.ClosestPoint(Player.transform.position + Vector3.up * 1.2f);
                if (!Meant(it, point, c.bounds.max.y) || Taken(it) == Reached.LeftAlone || !InSight(it, point)) continue;
                bestD = d;
                best = it;
            }
            return best;
        }

        /// <summary>Interactables within 3 m of the survivor, with their distance and whether they are in sight (tour diagnostics).</summary>
        public string DescribeNearbyTargets()
        {
            var sb = new System.Text.StringBuilder();
            Vector3 eye = Player.transform.position + Vector3.up * 1.2f;
            var seen = new HashSet<IInteractable>();
            foreach (Collider c in Physics.OverlapSphere(Player.transform.position + Vector3.up, 3f, Layers.Mask(Layers.Interactable, Layers.Resource, Layers.Structure), QueryTriggerInteraction.Collide))
            {
                IInteractable it = c.GetComponentInParent<IInteractable>();
                if (it == null || !seen.Add(it)) continue;
                Vector3 p = c.ClosestPoint(eye);
                sb.Append($"{((Component)it).name} {Vector3.Distance(Player.transform.position, it.FocusPoint):0.0} m, in sight {InSight(it, p)}; ");
            }
            return sb.Length > 0 ? sb.ToString() : "nothing within 3 m";
        }

        /// <summary>
        /// True when nothing solid (a wall, a closed door, the ground) stands between the survivor's
        /// eyes and a point on the target, so nothing is searched or used through a wall.
        /// </summary>
        internal bool InSight(IInteractable target, Vector3 point)
        {
            Vector3 eye = Player.transform.position + Vector3.up * 1.5f;
            Vector3 to = point - eye;
            float dist = to.magnitude;
            if (dist < 0.05f) return true;
            int mask = Layers.SolidMask | Layers.Mask(Layers.Vehicle);
            int count = Physics.RaycastNonAlloc(eye, to / dist, _sightHits, dist, mask, QueryTriggerInteraction.Ignore);
            RaycastHit[] hits = count == _sightHits.Length ? Physics.RaycastAll(eye, to / dist, dist, mask, QueryTriggerInteraction.Ignore) : _sightHits;
            for (int i = 0; i < (hits == _sightHits ? count : hits.Length); i++)
            {
                RaycastHit h = hits[i];
                IInteractable owner = h.collider.GetComponentInParent<IInteractable>();
                if (owner == target) continue;
                if (dist - h.distance < 0.3f) continue; // the ground or a shelf right at the target
                if (h.collider.transform.IsChildOf(Player.transform)) continue;
                return false;
            }
            return true;
        }

        /// <summary>Uses a backpack item (eat, drink, apply, equip); eating and drinking are seen.</summary>
        public OpResult UseItem(int slot)
        {
            ItemStack st = Session.Player.Inventory.GetSlot(slot);
            ItemDefinition def = st.IsEmpty ? null : Session.Content.Items.Get(st.ItemId);
            // A dressing, disinfectant or splint is put on the wound that most needs it, with the hands at the wound.
            if (def != null && def.Tool == null && Afterfall.Domain.Survival.WoundRules.IsFirstAid(def) && Session.WoundFor(slot) >= 0)
                return TreatWound(Session.WoundFor(slot), slot);
            OpResult r = Session.UseItem(slot);
            if (r.Ok && def != null && Player.Vehicle == null && (def.Consumable != null || def.Food != null || def.Fluid != null))
            {
                bool drink = def.Fluid != null || (def.Consumable != null && def.Consumable.Thirst > def.Consumable.Hunger);
                Player.ActWith(def.Id, drink ? BodyAction.Drink : BodyAction.Eat, Player.transform.position + Player.transform.forward * 0.3f + Vector3.up * 1.6f);
            }
            return r;
        }

        /// <summary>The body action that goes with the held item: a punch bare-handed, a chop with an axe, and so on.</summary>
        public BodyAction StrikeFor(ItemDefinition held)
        {
            switch (held?.Tool?.Type ?? ToolType.None)
            {
                case ToolType.Axe: return BodyAction.Chop;
                case ToolType.Pickaxe: return BodyAction.Mine;
                case ToolType.Hammer: return BodyAction.Hammer;
                case ToolType.Knife: return BodyAction.Punch;
                case ToolType.Weapon: return BodyAction.Bat;
                default: return BodyAction.Punch;
            }
        }

        /// <summary>How a node is worked: with the tool it wants, else by hand (plants pulled, piles picked up, wrecks pried apart).</summary>
        private BodyAction HarvestFor(ResourceNodeView node)
        {
            ItemDefinition held = Session.EquippedItem;
            ToolType tool = held?.Tool?.Type ?? ToolType.None;
            ToolType wants = node.Def.RequiredTool != ToolType.None ? node.Def.RequiredTool : node.Def.PreferredTool;
            if (wants != ToolType.None && tool == wants) return StrikeFor(held);
            if (node.Def.HoldSeconds > 0f) return BodyAction.Saw;
            string v = node.Def.Visual ?? "";
            if (v.Contains("bush") || v.Contains("plant") || v.Contains("fiber") || v.Contains("berry") || v.Contains("grass") || v.Contains("herb")) return BodyAction.Harvest;
            return wants == ToolType.Axe || wants == ToolType.Pickaxe ? StrikeFor(held) : BodyAction.PickUp;
        }

        /// <summary>A strike or a pick is under way: the click that started it is resolved at the action's contact.</summary>
        private bool _strikePending;

        public void HarvestTarget(ResourceNodeView node)
        {
            if (Session.Now < Session.Player.NextActionTime || _strikePending) return;
            BodyAction act = HarvestFor(node);
            Player.FaceAim();
            // Picking up, the hand goes to the pile itself (stepping up to it when it is out of reach).
            Vector3 at = act == BodyAction.PickUp ? EntityView.PickPoint(node.transform, Player.transform.position) : node.FocusPoint;
            float contact = Player.Act(act, at);
            if (act != BodyAction.PickUp && act != BodyAction.Harvest) Audio.PlayAt("swing", Player.transform.position + Vector3.up, 0.4f);
            StartCoroutine(HarvestAt(node, contact));
        }

        private System.Collections.IEnumerator HarvestAt(ResourceNodeView node, float delay)
        {
            _strikePending = true;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            _strikePending = false;
            if (node == null || Session.Player.Vitals.IsDead) yield break;
            var gained = new List<ItemAmount>();
            OpResult r = Session.Harvest(node.Id, gained);
            if (r.Code == "busy") yield break;
            if (r.Ok)
            {
                CameraRig.Shake(0.15f);
                Toast(r.Message, Severity.Info);
            }
            else ToastThrottled(r.Message, Severity.Warning);
        }

        private void MeleeAttack()
        {
            if (Session.Now < Session.Player.NextActionTime || _strikePending) return;
            ItemDefinition held = Session.EquippedItem;
            if (held?.Extinguisher != null)
            {
                OpResult spray = Extinguish(Session.Player.SelectedHotbar);
                if (!spray.Ok && !string.IsNullOrEmpty(spray.Message)) ToastThrottled(spray.Message, Severity.Warning);
                return;
            }
            if (held?.Camera != null)
            {
                OpResult shot = TakePhoto(Session.Player.SelectedHotbar);
                if (!shot.Ok && !string.IsNullOrEmpty(shot.Message)) ToastThrottled(shot.Message, Severity.Warning);
                return;
            }
            if (held != null && GameSession.IsThrowable(held))
            {
                ThrowHeld();
                return;
            }
            SwingHeld(false);
        }

        /// <summary>Throws the held stone where the crosshair points (up to the throw's range): it flies, lands, and is heard there.</summary>
        private void ThrowHeld()
        {
            Ray ray = CameraRig.AimRay(false);
            Vector3 hand = Player.transform.position + Vector3.up * 1.6f;
            Vector3 landing;
            EntityId target = EntityId.None;
            if (Physics.Raycast(ray, out RaycastHit hit, 80f, Layers.SolidMask | Layers.Mask(Layers.Zombie, Layers.Vehicle), QueryTriggerInteraction.Ignore)
                && Vector3.Distance(Flat(hit.point), Flat(hand)) <= GameSession.ThrowRange)
            {
                landing = hit.point;
                ZombieView z = hit.collider.GetComponentInParent<ZombieView>();
                if (z != null)
                {
                    target = z.Id;
                    landing = z.transform.position;
                }
            }
            else
            {
                Vector3 dir = CameraForwardFlat();
                landing = Player.transform.position + dir * GameSession.ThrowRange;
                landing.y = GroundHeight(landing);
            }
            ThrowHeldAt(landing, target);
        }

        /// <summary>Throws the held stone or device at <paramref name="landing"/> (the crosshair's point, or the tour's).</summary>
        public void ThrowHeldAt(Vector3 landing, EntityId target = default)
        {
            int slot = Session.Player.SelectedHotbar;
            landing.y = Mathf.Max(landing.y, GroundHeight(landing));
            Player.FaceAim(0.9f);
            float release = Player.Act(BodyAction.Throw, landing);
            StartCoroutine(FlyStone(slot, landing, target, release));
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private System.Collections.IEnumerator FlyStone(int slot, Vector3 landing, EntityId target, float release)
        {
            _strikePending = true;
            yield return new WaitForSeconds(release);
            Audio.PlayAt("swing", Player.transform.position + Vector3.up * 1.6f, 0.5f);
            Vector3 from = Player.Rig.Hand != null ? Player.Rig.Hand.position : Player.transform.position + Vector3.up * 1.7f;
            // A device flies as its own model, turning over; a stone as a pebble.
            ItemStack inHand = Session.Player.Inventory.GetSlot(slot);
            ItemDefinition thrown = inHand.IsEmpty ? null : Session.Content.Items.Get(inHand.ItemId);
            ItemModelMeshes.Built built = thrown?.Device != null ? ItemModelMeshes.For(thrown) : null;
            GameObject stone;
            if (built != null)
            {
                stone = new GameObject("Thrown " + thrown.Id);
                stone.AddComponent<MeshFilter>().sharedMesh = built.Mesh;
                stone.AddComponent<MeshRenderer>().sharedMaterials = built.Materials;
            }
            else
            {
                stone = Shapes.Mesh(transform, "Thrown stone", MeshFactory.Sphere(1), MaterialLibrary.Surface(Art.Surface.Rock, new Color(0.55f, 0.54f, 0.5f)), Vector3.zero, null, false);
                stone.transform.localScale = Vector3.one * 0.09f;
            }
            stone.transform.position = from;
            float dist = Vector3.Distance(Flat(from), Flat(landing));
            float time = Mathf.Max(0.25f, dist / 17f), arc = Mathf.Min(4f, dist * 0.18f);
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                if (target.IsValid && Sync.ZombieViewOf(target) is ZombieView zv) landing = zv.transform.position + Vector3.up * 0.2f;
                float u = t / time;
                stone.transform.position = Vector3.Lerp(from, landing, u) + Vector3.up * (arc * 4f * u * (1f - u));
                if (built != null) stone.transform.Rotate(Time.deltaTime * 540f, 0f, Time.deltaTime * 120f, Space.Self);
                yield return null;
            }
            Destroy(stone);
            _strikePending = false;
            OpResult r = Session.ThrowItem(slot, landing.ToSim(), target);
            // A stone at a window goes through the pane.
            WindowPane pane = target.IsValid || !r.Ok || thrown?.Device != null ? null : WindowPane.On(landing);
            if (pane == null || !Session.ShatterWindow(pane.Key)) Audio.PlayAt(target.IsValid && r.Ok ? "hit_flesh" : "impact_stone", landing, 0.8f);
            if (target.IsValid && r.Ok) Sync.ZombieViewOf(target)?.Rig.Flash();
            if (!r.Ok) ToastThrottled(r.Message, Severity.Warning);
            else if (built != null) Toast(r.Message, Severity.Info);
        }

        private Vector3 CameraForwardFlat()
        {
            Vector3 f = Vector3.ProjectOnPlane(CameraRig.ViewTransform.forward, Vector3.up);
            return f.sqrMagnitude > 0.01f ? f.normalized : Player.transform.forward;
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>Ground height under a Unity position.</summary>
        public float GroundHeight(Vector3 p) => Session.World.Layout.HeightAt(p.x + Conversions.Origin.x, p.z + Conversions.Origin.z);

        public void Toast(string message, Severity severity = Severity.Info) => Ui.Toast(message, severity);

        /// <summary>Shows a message at most once every 2 seconds (for repeated failure reasons).</summary>
        public void ToastThrottled(string message, Severity severity)
        {
            if (string.IsNullOrEmpty(message)) return;
            if (_throttle.TryGetValue(message, out float until) && Time.unscaledTime < until) return;
            _throttle[message] = Time.unscaledTime + 2f;
            Toast(message, severity);
        }

        /// <summary>Saves to a slot; false when the file could not be written (the player has been told why).</summary>
        public bool Save(string slot) => App.Saves.Save(Session, slot, Playtime, out _);

        // ------------------------------------------------------------------ creative: flight and teleport

        public void ToggleFlight()
        {
            Player.LeaveBed();
            Player.Flight.Toggle(out string message);
            if (!string.IsNullOrEmpty(message)) Toast(message, Player.Flight.Active || message == "Landed." ? Severity.Info : Severity.Warning);
        }

        /// <summary>The inventory of the last container the player opened (target for spawning into a container).</summary>
        public EntityId LastContainer { get; set; }

        /// <summary>
        /// True once the terrain tile under a Unity position is resident.
        /// </summary>
        public bool IsWorldReadyAt(Vector3 position) => Running && TerrainTiles != null && TerrainTiles.IsReadyAt(position);

        /// <summary>
        /// Loads the ground around a place where the survivor is about to arrive at once (a journey, waking up, a teleport).
        /// True once all of it that is seen from there is resident; call it every frame until then.
        /// </summary>
        private bool LoadsForArrival(Vector3 position)
        {
            // Asked for again even when it is all there: that keeps it there until the survivor comes, however long the way.
            TerrainTiles?.Prefetch(position, TerrainStreamer.ArrivalRadius);
            bool ground = Running && TerrainTiles != null && TerrainTiles.IsReadyAround(position, TerrainStreamer.ArrivalRadius);
            return WoodsStandAround(position) && ground;
        }

        /// <summary>
        /// Teleports the survivor (developer tools): waits until the destination is ready, then lands
        /// on safe ground near it (a building's floor, never its roof). While flying, the flight
        /// camera moves there instead, 25 m above the ground. Await the returned coroutine to
        /// observe completion. Only a successful move invokes the per-request arrival callback.
        /// </summary>
        public Coroutine TeleportTo(Vector3 target, string label, bool recordHistory = true,
            float loadSeconds = 60f, System.Action onArrival = null)
        {
            return StartCoroutine(TeleportRoutine(target, label, recordHistory, loadSeconds, onArrival));
        }

        /// <summary>Set while a teleport waits for its destination (the tour waits on it).</summary>
        public bool Teleporting { get; private set; }

        private IEnumerator TeleportRoutine(Vector3 target, string label, bool recordHistory, float loadSeconds, System.Action onArrival)
        {
            if (recordHistory)
            {
                OpResult ok = Session.Creative.BeginTeleport(target.ToSim());
                if (!ok.Ok)
                {
                    Toast(ok.Message, Severity.Warning);
                    yield break;
                }
            }
            Teleporting = true;
            Vector3 worldTarget = target.ToWorld();
            float timeout = Time.realtimeSinceStartup + loadSeconds;
            // In a chunked world the destination's chunk is generated first (on a worker), then its tile painted.
            while (!LoadsForArrival(worldTarget.FromWorld()) && Time.realtimeSinceStartup < timeout) yield return null;
            target = worldTarget.FromWorld();
            if (!IsWorldReadyAt(target))
            {
                Teleporting = false;
                Debug.LogWarning($"[Afterfall] Teleport to {label} timed out ({TerrainTiles.LoadingStatus(target)}).");
                Toast("The destination did not finish loading; teleport canceled.", Severity.Warning);
                yield break;
            }
            float ground = GroundHeight(target);
            if (Player.Vehicle != null) ExitVehicle(true);
            if (Player.Flight.Active)
            {
                Player.Flight.MoveTo(new Vector3(target.x, Mathf.Max(target.y, ground) + 25f, target.z));
                Teleporting = false;
                Toast($"Flew to {label}.", Severity.Info);
                onArrival?.Invoke();
                yield break;
            }
            if (!SafeGround.TryFind(this, target, ground + 300f, 40f, out Vector3 spot))
            {
                Teleporting = false;
                Debug.LogWarning($"[Afterfall] Teleport to {label} found no safe ground within 40 m of {worldTarget}.");
                Toast($"No safe ground near {label}.", Severity.Warning);
                yield break;
            }
            Player.Teleport(spot);
            CameraRig.Settle();
            Session.ReportPlayerTransform(spot.ToSim(), Session.Player.Yaw, new Afterfall.Domain.World.PlayerActivity());
            Teleporting = false;
            Toast($"Teleported to {label}.", Severity.Info);
            onArrival?.Invoke();
        }

        /// <summary>Returns to where the last teleport started.</summary>
        public void TeleportBack()
        {
            if (!Session.Creative.TryPopPrevious(out Vec3 back))
            {
                Toast("No earlier location to return to.", Severity.Warning);
                return;
            }
            TeleportTo(back.ToUnity(), "your previous location", false);
        }

        // ------------------------------------------------------------------ vehicles

        private float _hotwire = -1f;
        private readonly WheelHints _wheelHints = new WheelHints();

        /// <summary>Drives without a keyboard (the scripted tour): x steer, y throttle, z handbrake (0/1).</summary>
        public Vector3? ScriptedDriving { get; set; }

        public void EnterVehicle(VehicleView v)
        {
            if (Player.Flight.Active || Player.Vehicle != null || _entering) return;
            // Check first (keys, locks, room), then duck in through the door and sit at the action's contact.
            string why = Session.Vehicles.EnterProblem(v.Id);
            if (why.Length > 0)
            {
                Toast(why, Severity.Warning);
                return;
            }
            float delay = Player.Act(BodyAction.EnterVehicle, v.Seat.position);
            StartCoroutine(SitAfter(v, delay));
        }

        private bool _entering;

        private System.Collections.IEnumerator SitAfter(VehicleView v, float delay)
        {
            _entering = true;
            yield return new WaitForSeconds(delay);
            _entering = false;
            if (v == null || Player.Vehicle != null || Player.Flight.Active || Session.Player.Vitals.IsDead) yield break;
            OpResult r = Session.Vehicles.Enter(v.Id);
            Toast(r.Message, r.Ok ? Severity.Info : Severity.Warning);
            if (!r.Ok) yield break;
            SeatDriver(v);
        }

        internal void MeetDriver(TrafficDriver driver)
        {
            if (_entering || Player.Flight.Active || Player.Vehicle != null) return;
            var car = driver.Car;
            bool ready = driver.Ready(this);
            var result = Session.Vehicles.Hail(car);
            if (!result.Ok || !ready)
            {
                Toast(result.Message, result.Ok ? Severity.Info : Severity.Warning);
                return;
            }
            StartCoroutine(ChangeDriver(driver, Player.Act(BodyAction.EnterVehicle, driver.FocusPoint)));
        }

        private IEnumerator ChangeDriver(TrafficDriver driver, float delay)
        {
            _entering = true;
            yield return new WaitForSeconds(delay);
            _entering = false;
            if (driver == null || Player.Vehicle != null || Player.Flight.Active) yield break;
            var result = Session.Vehicles.TakeWheel(driver.Car);
            Toast(result.Message, result.Ok ? Severity.Info : Severity.Warning);
            if (!result.Ok) yield break;
            driver.gameObject.SetActive(false);
            Destroy(driver.gameObject);
            Sync.Reconcile();
            SeatDriver(Sync.VehicleViewOf(Session.Player.VehicleId));
        }

        private void SeatDriver(VehicleView v)
        {
            v.SwingDriverDoor();
            Player.SitIn(v);
            Audio.PlayAt("door", v.Seat.position, 0.5f);
            CameraRig.SetVehicle(true);
            v.SetCameraIgnored(true);
        }

        /// <summary>Gets out beside the driver's door (or wherever there is room); <paramref name="force"/> skips the speed check.</summary>
        public void ExitVehicle(bool force = false)
        {
            VehicleView v = Player.Vehicle;
            if (v == null) return;
            if (force) Session.Vehicles.ForceExit();
            else
            {
                OpResult r = Session.Vehicles.Exit();
                Toast(r.Message, r.Ok ? Severity.Info : Severity.Warning);
                if (!r.Ok) return;
            }
            v.Throttle = 0f;
            v.Steer = 0f;
            v.Handbrake = true;
            v.SwingDriverDoor();
            v.SetCameraIgnored(false);
            if (!v.ExitSpot(out Vector3 spot)) spot = v.transform.position - v.transform.right * (v.Def.SizeX * 0.5f + 0.8f);
            Player.StandUp(spot);
            Player.Act(BodyAction.ExitVehicle, spot + v.transform.forward * 2f);
            CameraRig.SetVehicle(false);
            Audio.PlayAt("door", v.Seat.position, 0.6f);
            _hotwire = -1f;
            _wheelHints.Reset();
        }

        public void OpenVehicle(VehicleView v, Afterfall.Presentation.UI.VehicleWindow.Mode mode = Afterfall.Presentation.UI.VehicleWindow.Mode.Overview)
        {
            Session.Vehicles.MarkInspected(v.Id);
            if (mode != Afterfall.Presentation.UI.VehicleWindow.Mode.Overview && Player.Vehicle == null)
                ReachFor(v, new VehicleView.Aimed(mode == Afterfall.Presentation.UI.VehicleWindow.Mode.Glovebox ? Afterfall.Domain.Vehicles.VehiclePart.Glovebox : mode == Afterfall.Presentation.UI.VehicleWindow.Mode.Engine ? Afterfall.Domain.Vehicles.VehiclePart.Hood : Afterfall.Domain.Vehicles.VehiclePart.Trunk), BodyAction.Search, true);
            Ui.OpenWindow(new Afterfall.Presentation.UI.VehicleWindow(Ui, this, v.Id, mode));
        }

        /// <summary>
        /// The hands go to a part of a vehicle; for the glovebox the survivor steps into the opening of the open door first. With
        /// <paramref name="inside"/> they go in where it stands open (the trunk, the bed, under the hood), and not to the edge of its
        /// lid, wherever that is now: the survivor steps up and bends over. Returns the seconds until they are there.
        /// </summary>
        public float ReachFor(VehicleView v, VehicleView.Aimed part, BodyAction action, bool inside = false)
        {
            if (inside && Player.Vehicle == null && v.ReachOver(part.Part, Player.transform.position, out Vector3 before, out Vector3? round, out System.Func<HandHold> hold))
                return Player.ActFrom(action, hold().Point, hold, before, round);
            if (part.Part == Afterfall.Domain.Vehicles.VehiclePart.Glovebox && Player.Vehicle == null && v.ReachIn(Player.transform.position, out Vector3 spot, out Vector3? by, out Vector3? then, out Vector3 hand))
                return Player.ActFrom(action, hand, v.HoldWithin(spot, hand), spot, by, then);
            return Player.Act(action, v.ReachPoint(part));
        }

        /// <summary>A vehicle part was used: the survivor reaches for it, and the result is shown.</summary>
        public void VehicleAction(VehicleView v, VehicleView.Aimed part, OpResult r)
        {
            Toast(r.Message, r.Ok ? Severity.Info : Severity.Warning);
            if (!r.Ok) return;
            if (part.Part == Afterfall.Domain.Vehicles.VehiclePart.Door)
            {
                // The hand takes the handle, the latch gives at the contact moment, and the hand rides the door as it swings.
                int door = part.Door;
                float contact = v.InTheWayOf(door, Player.transform.position, out Vector3 clear)
                    ? Player.ActFrom(BodyAction.OpenDoor, v.DoorHandle(door), () => v.DoorHold(door), clear)
                    : Player.Act(BodyAction.OpenDoor, v.DoorHandle(door), () => v.DoorHold(door));
                v.LatchDoor(door, contact);
                Audio.PlayLater("door", v.ReachPoint(part), 0.7f, contact);
            }
            else
            {
                if (part.Part != Afterfall.Domain.Vehicles.VehiclePart.Trunk || !ClearOfLid(v, out float contact)) contact = ReachFor(v, part, BodyAction.Reach);
                Audio.PlayLater(part.Part == Afterfall.Domain.Vehicles.VehiclePart.Glovebox ? "click" : "door", v.ReachPoint(part), 0.6f, contact);
            }
        }

        /// <summary>
        /// The trunk was shut: whoever stands under its lid or between its doors, where they had both hands in it, steps back first,
        /// and it swings when the hand is at it. False if nobody is in its way.
        /// </summary>
        private bool ClearOfLid(VehicleView v, out float contact)
        {
            contact = 0f;
            if (Player.Vehicle != null || !v.UnderTheLid(Player.transform.position, out Vector3 clear)) return false;
            contact = Player.ActFrom(BodyAction.Reach, v.ReachPoint(new VehicleView.Aimed(Afterfall.Domain.Vehicles.VehiclePart.Trunk)), null, clear);
            v.LatchLid(contact);
            return true;
        }

        /// <summary>All of a vehicle was shut at once: whoever stands in the opening of a door steps clear and pulls that one shut, and whoever stands under the lid of the trunk steps back.</summary>
        public void ClearOfDoors(VehicleView v)
        {
            if (v == null || ClearOfLid(v, out _)) return;
            for (int door = 0; Player.Vehicle == null && door < v.Def.Doors; door++)
            {
                if (!v.InTheWayOf(door, Player.transform.position, out Vector3 clear)) continue;
                int shut = door;
                v.LatchDoor(door, Player.ActFrom(BodyAction.OpenDoor, v.DoorHandle(door), () => v.DoorHold(shut), clear));
                return;
            }
        }

        /// <summary>Starts fuel flowing between two ends (pump, tank, jerrycan); the survivor works at it until it stops.</summary>
        public void StartFuel(Afterfall.Services.FuelEnd from, Afterfall.Services.FuelEnd to, VehicleView at, VehicleView.Aimed part)
        {
            OpResult r = Session.Fuel.Start(from, to);
            Toast(r.Message, r.Ok ? Severity.Info : Severity.Warning);
            if (!r.Ok) return;
            Vector3 where = at != null ? at.ReachPoint(part) : Player.transform.position + Player.transform.forward;
            if (from.Point == Afterfall.Services.FuelPoint.Pump) Player.ActWith(CanIn(from, to), BodyAction.Pump, where);
            else if (at != null) Player.PourInto(CanIn(from, to), where, at.FillerSide(Player.transform.position));
            else Player.ActWith(CanIn(from, to), BodyAction.Pour, where);
            if (from.Point == Afterfall.Services.FuelPoint.Pump) Audio.PlayAt("pump", where, 0.5f);
        }

        /// <summary>As <see cref="StartFuel"/>, with the hands at <paramref name="where"/> (the pump window's nozzle in a filler or a can).</summary>
        public void StartFuelAt(Afterfall.Services.FuelEnd from, Afterfall.Services.FuelEnd to, Vector3 where)
        {
            OpResult r = Session.Fuel.Start(from, to);
            Toast(r.Message, r.Ok ? Severity.Info : Severity.Warning);
            if (!r.Ok) return;
            if (from.Point == Afterfall.Services.FuelPoint.Pump && to.Point == Afterfall.Services.FuelPoint.Jerrycan && Sync.NodeViewOf(from.Id) is ResourceNodeView pump)
            {
                Player.FillAt(CanIn(from, to), pump.transform);
                FuelHose.Run(this, pump);
            }
            else Player.ActWith(CanIn(from, to), from.Point == Afterfall.Services.FuelPoint.Pump ? BodyAction.Pump : BodyAction.Pour, where);
            Audio.PlayAt("pump", where, 0.5f);
        }

        /// <summary>The hose of the pump that fills a can (null before the first time).</summary>
        internal FuelHose Hose { get; set; }

        /// <summary>What fuel is moved with: the can at either end of it, or the bare hand on the pump's nozzle in a filler.</summary>
        private string CanIn(Afterfall.Services.FuelEnd from, Afterfall.Services.FuelEnd to)
        {
            int slot = from.Point == Afterfall.Services.FuelPoint.Jerrycan ? from.Slot : to.Point == Afterfall.Services.FuelPoint.Jerrycan ? to.Slot : -1;
            return ItemIn(slot);
        }

        /// <summary>The item in a backpack slot, or "" when there is none.</summary>
        private string ItemIn(int slot) => slot < 0 ? "" : Session.Player.Inventory.GetSlot(slot).ItemId ?? "";

        /// <summary>The gas station pump's window: which vehicle or jerrycan to fill.</summary>
        public void OpenPump(ResourceNodeView pump)
        {
            Player.Act(BodyAction.Reach, pump.transform.position + Vector3.up * 1.1f);
            Ui.OpenWindow(new Afterfall.Presentation.UI.FuelPumpWindow(Ui, this, pump.Id));
        }

        /// <summary>At the wheel: drive with WASD, Space handbrake, F engine (hold F to hotwire), E get out, R trunk and condition.</summary>
        private void UpdateVehicleInput()
        {
            VehicleView v = Player.Vehicle;
            CurrentPrompt = null;
            _target = null;
            if (!GameplayInputActive)
            {
                // Looking into the trunk or the map: the car rolls on, and is held once it stands.
                v.Throttle = 0f;
                v.Steer = 0f;
                v.Handbrake = v.Speed < 0.5f;
                return;
            }
            GameInput i = Input;
            Vector2 move = i.Drive();
            v.Throttle = move.y;
            v.Steer = move.x;
            v.Handbrake = i.Jump.IsPressed();
            if (ScriptedDriving.HasValue)
            {
                v.Steer = ScriptedDriving.Value.x;
                v.Throttle = ScriptedDriving.Value.y;
                v.Handbrake = ScriptedDriving.Value.z > 0.5f;
            }
            Afterfall.Domain.Vehicles.VehicleState state = Session.Vehicles.Current;
            if (state == null) return;
            if (i.Interact.WasPressedThisFrame())
            {
                ExitVehicle();
                return;
            }
            if (i.Rotate.WasPressedThisFrame()) OpenVehicle(v);
            if (i.Lights.WasPressedThisFrame())
            {
                v.Lights = v.Lights == VehicleView.LightMode.Auto ? VehicleView.LightMode.On : v.Lights == VehicleView.LightMode.On ? VehicleView.LightMode.Off : VehicleView.LightMode.Auto;
                Toast(v.Lights == VehicleView.LightMode.Auto ? "Headlights: automatic (on in the dark)." : v.Lights == VehicleView.LightMode.On ? "Headlights: on." : "Headlights: off.", Severity.Info);
            }

            string problem = Afterfall.Domain.Vehicles.VehicleRules.StartProblem(state, v.Def, Session.Player.Inventory);
            bool canHotwire = Session.Vehicles.CanTryHotwire(out string missing, out float chance);
            if (i.Engine.WasPressedThisFrame())
            {
                if (state.EngineOn || problem.Length == 0)
                {
                    OpResult r = Session.Vehicles.ToggleEngine();
                    Toast(r.Message, r.Ok ? Severity.Info : Severity.Warning);
                }
                else if (canHotwire && missing.Length == 0) _hotwire = 0f;
                else
                {
                    Toast(canHotwire ? $"Hotwiring {missing}." : problem, Severity.Warning);
                    // The key turns, but the starter is all there is.
                    if (!canHotwire) Audio.PlayAt("engine_fail", v.transform.position + Vector3.up * 0.6f, state.Battery < 5f ? 0.25f : 0.8f, 0.04f);
                }
            }
            if (_hotwire >= 0f)
            {
                if (!i.Engine.IsPressed())
                {
                    _hotwire = -1f;
                    Toast("You stop working on the ignition.", Severity.Info);
                }
                else
                {
                    _hotwire += Time.deltaTime;
                    CurrentPrompt = $"Hotwiring under the dashboard… {Mathf.Clamp01(_hotwire / v.Def.HotwireSeconds) * 100f:0}% · [F] keep holding (about {chance * 100f:0}% to work)";
                    if (_hotwire >= v.Def.HotwireSeconds)
                    {
                        _hotwire = -1f;
                        OpResult r = Session.Vehicles.Hotwire();
                        Toast(r.Message, r.Ok ? Severity.Success : Severity.Warning);
                        if (!r.Ok && r.Code == "failed") Audio.PlayAt("horn", v.transform.position + Vector3.up, 1f);
                    }
                    return;
                }
            }
            if (!_wheelHints.Shown(v.Speed, state.EngineOn, Time.deltaTime)) return;
            string engine = state.EngineOn ? "[F] Engine off" : problem.Length == 0 ? "[F] Start engine" : canHotwire ? (missing.Length == 0 ? $"[Hold F] Hotwire ({chance * 100f:0}%)" : $"Hotwiring {missing}") : problem;
            string lights = v.Lights == VehicleView.LightMode.Auto ? "auto" : v.Lights == VehicleView.LightMode.On ? "on" : "off";
            string radio = Afterfall.Domain.Vehicles.CarRadio.Has(v.Def) ? " · [T] radio" : "";
            // What only a running car can do is not offered before the engine runs: the row stays short.
            string wheel = state.EngineOn ? " · [W/S] drive · [A/D] steer · [Space] handbrake" : "";
            string view = CameraRig.FromSeat ? "outside view" : "driver's view";
            CurrentPrompt = $"{engine}{wheel} · [H] horn · [L] lights ({lights}){radio} · [E] {Afterfall.Domain.Vehicles.VehicleWords.Exit(v.Def)} · [R] {Afterfall.Domain.Vehicles.VehicleWords.Cargo(v.Def)} · [Mouse wheel] {view}";
        }

        /// <summary>Finds clear, level ground for a vehicle about <paramref name="distance"/> ahead of the survivor (creative spawning).</summary>
        public bool FindVehicleSpot(Afterfall.Domain.Vehicles.VehicleDefinition def, float distance, out Vector3 spot, out float yaw)
        {
            Transform t = Player.transform;
            yaw = t.eulerAngles.y + 90f;
            int blockers = Layers.Mask(Layers.Structure, Layers.Prop, Layers.Resource, Layers.Character, Layers.Zombie, Layers.Vehicle) | 1;
            for (float d = distance; d < distance + 14f; d += 2f)
            {
                for (int k = 0; k < 8; k++)
                {
                    float a = (k % 2 == 0 ? 1 : -1) * (k / 2) * 25f;
                    Vector3 p = t.position + Quaternion.Euler(0f, a, 0f) * t.forward * d;
                    var layout = Session.World.Layout;
                    Vector3 wp = p.ToWorld();
                    if (!layout.IsInsideMap(wp.x, wp.z, 6f) || layout.IsWater(wp.x, wp.z) || layout.Height.SlopeDegrees(wp.x, wp.z) > 18f) continue;
                    p.y = GroundHeight(p);
                    Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
                    Vector3 half = new Vector3(def.SizeX * 0.5f + 0.3f, def.SizeY * 0.5f, def.SizeZ * 0.5f + 0.3f);
                    if (Physics.CheckBox(p + Vector3.up * (def.SizeY * 0.5f + 0.25f), half, rot, blockers, QueryTriggerInteraction.Ignore)) continue;
                    spot = p;
                    return true;
                }
            }
            spot = t.position;
            return false;
        }
    }
}
