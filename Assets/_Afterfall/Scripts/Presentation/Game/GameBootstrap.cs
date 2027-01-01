using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Afterfall.Domain.Content;
using Afterfall.Domain.Events;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Presentation.UI;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Scene entry point (the only component in Main.unity). Loads content, settings and input,
    /// shows the main menu and starts/loads/ends game sessions. Everything else is created in code.
    /// </summary>
    public sealed partial class GameBootstrap : MonoBehaviour
    {
        private GameController _game;
        private readonly GameRenderScale _renderScale = new GameRenderScale();
        internal float RenderScaleFactor => _renderScale.Factor;
        internal bool FixedTourScale { get; set; }
        internal bool AdaptiveScaleActive => _renderScale.Active;

#if AFTERFALL_URP && UNITY_STANDALONE_OSX && !UNITY_EDITOR
        private void LateUpdate()
        {
            _renderScale.Update((_game != null ? _game.Running : BackdropReady) && Settings.AdaptiveScale && !FixedTourScale);
        }
#endif

        public AppSettings Settings { get; private set; }
        public GameInput Input { get; private set; }
        public ContentDatabase Content { get; private set; }
        public SaveService Saves { get; private set; }
        public UiManager Ui { get; private set; }
        public string ContentError { get; private set; }

        public static string SaveDirectory => Path.Combine(Application.persistentDataPath, "Saves");

#if UNITY_EDITOR
        // The editor and standalone Mac player can share a persistentDataPath.
        public static string PlayModeSaveRoot { private get; set; }
#endif

        /// <summary>The game speaks English, so its numbers are written the English way whatever the machine is set to: 2.5 kg, not 2,5 kg.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void WriteNumbersInEnglish()
        {
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        }

        private void Awake()
        {
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += FinishBackgroundWork;
#endif
#if UNITY_STANDALONE_OSX && ENABLE_IL2CPP && !UNITY_EDITOR
            // Leave room for the render thread on a busy Mac. Keep incremental
            // collection enabled and respect any smaller per-slice limit.
            if (UnityEngine.Scripting.GarbageCollector.isIncremental &&
                UnityEngine.Scripting.GarbageCollector.incrementalTimeSliceNanoseconds > 1000000UL)
                UnityEngine.Scripting.GarbageCollector.incrementalTimeSliceNanoseconds = 1000000UL;
#endif
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
            GameCadence.Install();
#else
            QualitySettings.vSyncCount = 1;
#endif
            GameCadence.Target = 120;
            Settings = AppSettings.Load();
            ApplyQuality();
            AudioListener.volume = Settings.MasterVolume;
            Input = new GameInput();
            // A scripted tour or the gallery saves and autosaves into its own folder, never next to the player's saves.
            string tourDir = AutoTour.RequestedDirectory() ?? ModelGallery.RequestedDirectory();
#if UNITY_EDITOR
            tourDir ??= PlayModeSaveRoot;
#endif
            Saves = new SaveService(new SaveFileStore(tourDir != null ? Path.Combine(tourDir, "Saves") : SaveDirectory));
            Content = LoadContent(out string error);
            ContentError = error;
            Ui = UiManager.Create(this);
            Ui.ShowMainMenu();
            if (!string.IsNullOrEmpty(error)) Ui.Toast("Content failed to load: " + error, Severity.Danger);
            AutoTour.TryAttach(this);
            ModelGallery.TryAttach(this);
            RefreshBackdrop();
        }

        public static ContentDatabase LoadContent(out string error)
        {
            error = null;
            try
            {
                ContentDatabase db = ContentJson.Load(ContentJson.FromLookup(name =>
                {
                    var asset = Resources.Load<TextAsset>("Content/" + name);
                    return asset != null ? asset.text : null;
                }));
                var problems = ContentValidator.Validate(db);
                if (problems.Count > 0)
                {
                    error = $"{problems.Count} content problem(s): {problems[0]}";
                    foreach (string p in problems) Debug.LogError("[Afterfall content] " + p);
                }
                return db;
            }
            catch (System.Exception ex)
            {
                error = ex.Message;
                Debug.LogException(ex);
                return new ContentDatabase();
            }
        }

        public void StartNewGame(DifficultyPreset preset, int seed, GameMode mode = GameMode.Survival, int worldVersion = 1, bool coast = false, bool legacyCoast = false, bool previousCity = false, NewGameSetup setup = null)
        {
            EndGame();
            Ui.HideMainMenu();
            Ui.ShowLoading("Generating world…");
            StartCoroutine(NewGameRoutine(preset, seed, mode, worldVersion, coast, legacyCoast, previousCity, setup));
        }

        private System.Collections.IEnumerator NewGameRoutine(DifficultyPreset preset, int seed, GameMode mode, int worldVersion, bool coast, bool legacyCoast, bool previousCity, NewGameSetup setup)
        {
            yield return LeaveMenu(); // the loading screen shows before the synchronous generation step
            GameSettings settings = GameSettings.FromPreset(preset);
            settings.Mode = mode;
            settings.WorldVersion = worldVersion;
            if (worldVersion == 3 && coast) settings.BasinContent = legacyCoast ? GameSettings.CoastContent : previousCity ? GameSettings.NorthbridgeContent : GameSettings.FurnishedCoastContent;
            setup?.Configure(settings);
            GameSession session = NewGameFactory.Create(Content, seed, settings);
            setup?.Begin(session);
            Saves.BeginRun(session.World);
            _game = GameController.Create(this, session, RunSlots.Main(session.World.RunId));
        }

        public void LoadGame(string slot)
        {
            Saves.Finish();
            if (!Saves.Store.Exists(slot))
            {
                Ui.Toast($"No save named '{slot}'.", Severity.Warning);
                return;
            }
            // Say so before the running game is given up for it.
            if (Saves.Store.Describe(slot).FromNewerVersion)
            {
                Ui.Toast(SaveSerializer.NewerVersionText, Severity.Warning);
                return;
            }
            EndGame();
            Ui.HideMainMenu();
            Ui.ShowLoading("Loading…");
            StartCoroutine(LoadRoutine(slot));
        }

        private System.Collections.IEnumerator LoadRoutine(string slot)
        {
            yield return LeaveMenu();
            LoadResult result;
            try
            {
                result = Saves.Load(slot, Content);
            }
            catch (System.Exception ex)
            {
                // Whatever went wrong, the player is back at the menu and not in front of a loading screen for ever.
                Debug.LogException(ex);
                result = new LoadResult { Error = ex.Message };
            }
            if (!result.Ok)
            {
                Ui.HideLoading();
                Ui.ShowMainMenu();
                Ui.Toast("Could not load: " + result.Error, Severity.Danger);
                RefreshBackdrop();
                yield break;
            }
            Saves.BeginRun(result.Session.World);
            _game = GameController.Create(this, result.Session, RunSlots.Main(result.Session.World.RunId), result.Header?.PlaytimeSeconds ?? 0);
            foreach (string w in result.Warnings) Ui.Toast(w, Severity.Warning);
        }

        public void ReturnToMainMenu()
        {
            EndGame();
            Ui.ShowMainMenu();
            RefreshBackdrop();
        }

        private void EndGame()
        {
            if (_game == null) return;
            _renderScale.Restore();
            Ui.DetachGame();
            _game.FinishBackgroundWork();
            Destroy(_game.gameObject);
            _game = null;
            // Terrain data, generated textures, meshes and NavMesh data of the old session.
            Resources.UnloadUnusedAssets();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void ApplyQuality()
        {
            int level = System.Array.IndexOf(QualitySettings.names, Settings.GraphicsQuality);
            if (!Settings.AdaptiveScale) _renderScale.Restore();
            if (level >= 0 && level != QualitySettings.GetQualityLevel())
            {
                _renderScale.Restore();
                QualitySettings.SetQualityLevel(level, true);
            }
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
            // A quality change also writes vSyncCount. Apply the player's
            // pacing choice last so changing the preset keeps it intact.
            int sync = Settings.SyncToDisplay ? 1 : 0;
            if (QualitySettings.vSyncCount != sync) QualitySettings.vSyncCount = sync;
#endif
            // The adaptive scale works from the chosen one.
            _renderScale.Restore();
            SceneResolution.Apply(Settings.SceneScale);
            SkyRig.Brightness = Settings.Brightness;
        }

        public void ApplySettings()
        {
            ApplyQuality();
            Ui.ApplyScale(Settings.UiScale);
            AudioListener.volume = Settings.MasterVolume;
            if (_game != null && _game.CameraRig != null) _game.CameraRig.ApplySettings(Settings);
            CharacterModels.ShowsBites = Settings.Gore != Gore.Off;
            if (Ui.OnMainMenu) RefreshBackdrop();
        }

        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // Script reload need not destroy scene objects. Join work before the managed
        // domain is unloaded, even when the editor is still showing the loading screen.
        private void OnApplicationQuit() => FinishBackgroundWork();

        private void FinishBackgroundWork()
        {
            _renderScale.Restore();
            // A new game or load can still be waiting for its first frame.
            StopAllCoroutines();
            if (_game != null) _game.FinishBackgroundWork();
            FinishMenuWorld();
            if (_backdrop != null) _backdrop.FinishBackgroundWork();
            SoundBank.Stop();
            try
            {
                Task.WhenAll(WorldBuilder.FinishWarmup(), ProceduralTextures.FinishWarmup(), ItemIcons.FinishWarmup(), LeafMaterial.FinishWarmup(), WoodsKit.FinishWarmup(), VehicleKit.FinishWarmup())
                    .GetAwaiter().GetResult();
            }
            catch (System.Exception ex) { Debug.LogException(ex); }
        }

        private void OnDestroy()
        {
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
            GameCadence.Remove();
#endif
#if UNITY_EDITOR
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= FinishBackgroundWork;
#endif
            FinishBackgroundWork();
            if (_game != null) Destroy(_game.gameObject);
            if (_backdrop != null) Destroy(_backdrop.gameObject);
            if (Ui != null) Destroy(Ui.gameObject);
            Input?.Dispose();
        }

        /// <summary>The running game, if any (used by tools and PlayMode tests).</summary>
        public GameController Game => _game;
    }
}
