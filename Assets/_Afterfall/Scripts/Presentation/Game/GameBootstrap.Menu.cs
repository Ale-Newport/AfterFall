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
        internal bool LivingMenu => (_menuRoutine != null || _backdrop != null) && Settings.LivingMenu;

        /// <summary>The view is complete: the menu's dark page may fade away.</summary>
        internal bool BackdropReady => _backdrop != null && _backdrop.BackdropReady;

        /// <summary>The world behind the menu, if any (the tour).</summary>
        internal GameController BackdropView => _backdrop;

        /// <summary>A world for the menu is being made on its worker, wanted or not (the tour).</summary>
        internal bool MakingMenuWorld => _menuWorld != null;

        /// <summary>The tour asks for the view itself, so that its other pictures of the menu stay the same from run to run.</summary>
        internal bool ScriptedMenu { get; set; }

        // The menu is hidden as soon as a game is chosen, long before there is one.
        private bool WantsBackdrop => Settings.LivingMenu && string.IsNullOrEmpty(ContentError) && _game == null && Ui.OnMainMenu &&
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
            if (WantsBackdrop)
            {
                if (!LivingMenu) _menuRoutine = StartCoroutine(StartBackdrop(GameController.MenuView.Dusk));
            }
            // What is still being made is StartBackdrop's to take away.
            else if (_menuRoutine == null) EndBackdrop();
        }

        /// <summary>
        /// Makes the view, and takes it away again if by then nobody wants it any more. A world cannot be stopped half-way, nor
        /// can the work a view begins with, and waiting for them would stop the picture.
        /// </summary>
        private IEnumerator StartBackdrop(GameController.MenuView view)
        {
            // The menu itself comes first, and what an ended game leaves behind is cleared before more is made.
            yield return null;
            yield return Resources.UnloadUnusedAssets();
            if (!WantsBackdrop)
            {
                _menuRoutine = null;
                yield break;
            }
            var content = Content;
            Task<GameSession> making = _menuWorld = Task.Run(() => GameController.MenuWorld(content, view));
            while (!making.IsCompleted) yield return null;
            _menuWorld = null;
            if (making.IsFaulted)
            {
                // The menu works just as well on its dark page.
                Debug.LogException(making.Exception);
                _menuRoutine = null;
                yield break;
            }
            if (WantsBackdrop)
            {
                _backdrop = GameController.CreateBackdrop(this, making.Result, view);
                // Sixty pictures a second are plenty for a menu, also on a display that can show twice as many.
                OnDemandRendering.renderFrameInterval = Mathf.Max(1, Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value / 60f));
                while (_backdrop != null && !_backdrop.BackdropReady) yield return null;
            }
            _menuRoutine = null;
            // Meanwhile the setting may have changed, or a game been chosen that could not be loaded.
            RefreshBackdrop();
        }

        /// <summary>Takes the view away with everything in it; the same steps as leaving a game.</summary>
        internal void EndBackdrop()
        {
            if (_backdrop == null) return;
            OnDemandRendering.renderFrameInterval = 1;
            _renderScale.Restore();
            _backdrop.FinishBackgroundWork();
            Destroy(_backdrop.gameObject);
            _backdrop = null;
            Resources.UnloadUnusedAssets();
        }

        // Only for quitting and script reloads: this waits.
        private void FinishMenuWorld()
        {
            Task<GameSession> making = _menuWorld;
            _menuWorld = null;
            if (making == null) return;
            try { making.GetAwaiter().GetResult(); }
            catch (System.Exception ex) { Debug.LogException(ex); }
        }

        /// <summary>The loading page covers the menu's view, which is gone by the time the next world is made.</summary>
        private IEnumerator LeaveMenu()
        {
            // Every frame is drawn again, so one is enough to show the loading page before the work that follows.
            OnDemandRendering.renderFrameInterval = 1;
            if (BackdropReady) yield return Ui.CoverWithLoading();
            // Two worlds are never made at once: one the menu had begun is finished and dropped first, behind the loading page.
            do yield return null;
            while (_menuWorld != null);
            if (_backdrop == null) yield break;
            EndBackdrop();
            // The old view's objects go.
            yield return null;
        }
    }
}
