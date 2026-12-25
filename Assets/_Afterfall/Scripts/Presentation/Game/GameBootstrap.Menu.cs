using System.Collections;
using System.Threading.Tasks;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.Rendering;

namespace Afterfall.Presentation
{
    /// <summary>The living main menu: starts the view behind the menu once the menu is up, and takes it away before any game begins.</summary>
    public sealed partial class GameBootstrap
    {
        private GameController _backdrop;
        private Task<GameSession> _menuWorld;
        private Coroutine _menuRoutine;

        /// <summary>Whether the menu has, or is getting, a view of the world behind it.</summary>
        internal bool LivingMenu => _menuRoutine != null || _backdrop != null;

        /// <summary>The view is complete: the menu's dark page may fade away.</summary>
        internal bool BackdropReady => _backdrop != null && _backdrop.BackdropReady;

        /// <summary>The world behind the menu, if any (the tour).</summary>
        internal GameController BackdropView => _backdrop;

        /// <summary>The tour asks for the view itself, so that its other pictures of the menu stay the same from run to run.</summary>
        internal bool ScriptedMenu { get; set; }

        private bool WantsBackdrop => Settings.LivingMenu && string.IsNullOrEmpty(ContentError) && _game == null &&
            SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null && (ScriptedMenu || !Scripted);

        /// <summary>Whether a game stays covered until its first streets stand (scripted runs start their clocks at once).</summary>
        internal bool OpensOnStreets => ScriptedMenu || !Scripted;

        private static bool Scripted
        {
            get
            {
#if UNITY_EDITOR
                if (PlayModeSaveRoot != null) return true;
#endif
                return AutoTour.RequestedDirectory() != null || ModelGallery.RequestedDirectory() != null;
            }
        }

        /// <summary>Brings the view behind the main menu in line with the setting and with what is running.</summary>
        internal void RefreshBackdrop()
        {
            if (!WantsBackdrop) EndBackdrop();
            else if (!LivingMenu) _menuRoutine = StartCoroutine(StartBackdrop(GameController.MenuView.Dusk));
        }

        private IEnumerator StartBackdrop(GameController.MenuView view)
        {
            // The menu itself comes first, and what an ended game leaves behind is cleared before more is made.
            yield return null;
            yield return Resources.UnloadUnusedAssets();
            var content = Content;
            Task<GameSession> making = _menuWorld = Task.Run(() => GameController.MenuWorld(content, view));
            while (!making.IsCompleted) yield return null;
            _menuWorld = null;
            _menuRoutine = null;
            if (making.IsFaulted)
            {
                // The menu works just as well on its dark page.
                Debug.LogException(making.Exception);
                yield break;
            }
            _backdrop = GameController.CreateBackdrop(this, making.Result, view);
            // Sixty pictures a second are plenty for a menu, also on a display that can show twice as many.
            OnDemandRendering.renderFrameInterval = Mathf.Max(1, Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value / 60f));
        }

        /// <summary>Takes the view away with everything in it; the same steps as leaving a game.</summary>
        internal void EndBackdrop()
        {
            if (_menuRoutine != null) StopCoroutine(_menuRoutine);
            _menuRoutine = null;
            FinishMenuWorld();
            if (_backdrop == null) return;
            OnDemandRendering.renderFrameInterval = 1;
            _renderScale.Restore();
            _backdrop.FinishBackgroundWork();
            Destroy(_backdrop.gameObject);
            _backdrop = null;
            Resources.UnloadUnusedAssets();
        }

        private void FinishMenuWorld()
        {
            Task<GameSession> making = _menuWorld;
            _menuWorld = null;
            if (making == null) return;
            try { making.GetAwaiter().GetResult(); }
            catch (System.Exception ex) { Debug.LogException(ex); }
        }

        /// <summary>The loading page fades in over the menu's view, which is gone by the time the next world is made.</summary>
        private IEnumerator LeaveMenu()
        {
            if (BackdropReady) yield return Ui.CoverWithLoading();
            EndBackdrop();
            // Lets the loading page show before the work that follows, and the old view's objects go.
            yield return null;
        }
    }
}
