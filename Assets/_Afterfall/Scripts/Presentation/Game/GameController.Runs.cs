using System.Collections;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The frame around play: time stands still behind a pausing window, and a survivor who wakes up
    /// far away (or falls out of the world) is put down only once there is ground under them.
    /// </summary>
    public sealed partial class GameController
    {
        // ------------------------------------------------------------------ the pause

        private bool _frozen;
        private float _resumeScale = 1f;

        /// <summary>
        /// Stops the physics, agents and animation with the simulation, and restores the speed that was
        /// running before (the scripted tour plays some scenes at 2 or 4 times the speed).
        /// </summary>
        private void FreezeTime(bool freeze)
        {
            if (freeze)
            {
                if (Time.timeScale > 0f)
                {
                    _resumeScale = Time.timeScale;
                    Time.timeScale = 0f;
                }
                _frozen = true;
                return;
            }
            if (!_frozen) return;
            _frozen = false;
            if (Time.timeScale == 0f) Time.timeScale = _resumeScale;
        }

        // ------------------------------------------------------------------ the gamepad

        /// <summary>
        /// The pad's way back (B): out of a question, a window or what was begun in the strategic view, and at last
        /// out of that view. On foot the same button crouches.
        /// </summary>
        private void StepBack()
        {
            // An open list closes itself.
            if (Ui.ListOpen) return;
            if (Ui.Asking) Ui.CancelQuestion();
            else if (Ui.CurrentWindow is UI.SettingsWindow || Ui.CurrentWindow is UI.LoadWindow || Ui.CurrentWindow is UI.WorldRulesWindow) Ui.OpenPause();
            else if (Ui.WindowOpen) Ui.CloseWindow();
            else if (!CameraRig.TacticalActive) return;
            else if (Build.IsPlacing) Build.Cancel();
            else if (!Tactical.StepBack()) SetTactical(false);
        }

        private void PauseWithoutPad()
        {
            if (!Input.PadLost) return;
            Input.PadLost = false;
            if (IsDead || Ui.AnyWindowOpen) return;
            Ui.OpenPause();
            Toast("Controller disconnected. The game is paused.", Severity.Warning);
        }

        // ------------------------------------------------------------------ saves and the end of a run

        /// <summary>What the death screen says of the last death.</summary>
        public sealed class Death
        {
            public string Cause;
            public int Day;
            public string TimeOfDay;
            public bool EndsRun;

            /// <summary>Where the belongings are: with what the survivor became, or in a heap where the body lies (or there were none).</summary>
            public bool Turned, LeftThings;

            /// <summary>The town whose last buses took the survivor out of the region: the run is over, and not by death.</summary>
            public string EvacuatedFrom;
            public Epitaph Epitaph;
        }

        public Death LastDeath { get; private set; }

        partial void InitializeRuns()
        {
            _subscriptions.Add(Session.Events.Subscribe<PlayerDied>(OnDied));
            _subscriptions.Add(Session.Events.Subscribe<Afterfall.Domain.Outbreak.SurvivorEvacuated>(OnEvacuated));
        }

        private void OnDied(PlayerDied e)
        {
            WorldState w = Session.World;
            // Windows lie over the pages: one left open would hide the way to wake up.
            Ui.CloseWindow();
            var death = new Death { Cause = e.Cause, Day = w.Clock.Day, TimeOfDay = w.Clock.FormatTime(), EndsRun = w.Settings.Permadeath, Turned = e.Turned, LeftThings = e.BelongingsDropId.IsValid };
            LastDeath = death;
            if (!death.EndsRun) return;
            try
            {
                death.Epitaph = App.Saves.EndRun(Session, e.Cause, Playtime);
            }
            catch (System.Exception ex) when (ex is System.IO.IOException || ex is System.UnauthorizedAccessException)
            {
                Debug.LogException(ex);
                Ui.Toast("The end of this run could not be written down: " + ex.Message, Severity.Danger, outlasts: true);
            }
        }

        private float _savingUntil;

        /// <summary>Whether the HUD shows that a save is being written; long enough to be seen when it takes no time.</summary>
        public bool ShowSaving => App.Saves.Writing || Time.unscaledTime < _savingUntil;

        /// <summary>Saves while the game goes on (autosaves and the quicksave key).</summary>
        public void SaveInBackground(string slot)
        {
            if (App.Saves.SaveInBackground(Session, slot, Playtime)) _savingUntil = Time.unscaledTime + 1.5f;
        }

        partial void UpdateRuns()
        {
            App.Saves.Poll();
            PauseWithoutPad();
        }

        private void OnSaved(SaveCompleted s)
        {
            // The sign in the corner is enough for a save the player did not ask for.
            if (!s.Success) Ui.Toast(s.Message, Severity.Danger, outlasts: true);
            else if (!RunSlots.IsAuto(s.Slot)) Toast(s.Message, Severity.Success);
        }

        /// <summary>Keeps the game as it is now in a slot nothing else writes to.</summary>
        public bool SaveCopy() => Save(RunSlots.IsId(Session.World.RunId) ? App.Saves.Store.NextCopy(Session.World.RunId) : CurrentSlot);

        private void QuickLoad()
        {
            App.Saves.Finish();
            string slot = RunSlots.IsId(Session.World.RunId) ? RunSlots.Quick(Session.World.RunId) : SaveService.QuickSlot;
            if (App.Saves.Store.Exists(slot)) App.LoadGame(slot);
            else ToastThrottled("No quicksave in this run yet.", Severity.Warning);
        }

        // ------------------------------------------------------------------ the first look at the world

        /// <summary>How far around the survivor the streets have to stand before a game is shown (m), and the longest wait for them (s).</summary>
        internal const float OpeningSight = 180f, OpeningPatience = 8f;

        /// <summary>How long the loading page waited for the streets and the woods (s; the tour).</summary>
        internal float OpeningWait { get; private set; }

        /// <summary>
        /// The loading page stays, and with it the pause, until the buildings, the streets and the woods around the survivor stand:
        /// the first thing to be seen of a game is not a town or a forest putting itself together. A slow computer opens after a
        /// while all the same. The pause stops the streaming too, and a load makes less land than those streets run through, so
        /// the rest is asked for here.
        /// </summary>
        internal IEnumerator WaitForSurroundings()
        {
            Respawning = true;
            try
            {
                bool town = Chunks != null && Streets != null;
                float began = Time.realtimeSinceStartup;
                do
                {
                    yield return null;
                    OpeningWait = Time.realtimeSinceStartup - began;
                    if (town)
                    {
                        Session.World.Layout.RequestSurrounded(Player.transform.position.ToSim(), OpeningSight);
                        Vector3 at = Player.transform.position.ToWorld();
                        town = OpeningWait < OpeningPatience && !(Chunks.CompleteAround(at, OpeningSight) && Streets.LaidAround(at, OpeningSight));
                    }
                    Ui.ShowLoading(town ? "Opening the streets…" : "Growing the forest…");
                }
                while (!WoodsStandAround(Player.transform.position) || town);
                if (Wet != null) Wet.Recast();
            }
            finally
            {
                Respawning = false;
            }
        }

        // ------------------------------------------------------------------ waking up somewhere else

        /// <summary>Set while the survivor waits for the place they wake up or start in (the tour and tests wait on it).</summary>
        public bool Respawning { get; private set; }

        /// <summary>The simulation has put the survivor at their bed or first camp: move the body there once the place exists.</summary>
        public void OnRespawned()
        {
            if (Respawning) return;
            PlayerState p = Session.Player;
            Structure bed = null;
            if (p.SpawnStructureId.IsValid && Session.World.Structures.TryGetValue(p.SpawnStructureId, out Structure s) && s.IsComplete) bed = s;
            StartCoroutine(Arrive(bed != null ? bed.Position : p.Position, bed, "Waking up…"));
        }

        /// <summary>The survivor fell through ground that was not there yet: back to where they last stood.</summary>
        internal void RecoverFall()
        {
            if (Respawning || Teleporting || Travelling) return;
            StartCoroutine(Arrive(Player.LastFooting ?? Session.Player.WorldSpawn, null, "Finding your feet…"));
        }

        private IEnumerator Arrive(Vec3 place, Structure bed, string words)
        {
            Respawning = true;
            try
            {
                // The place is kept in the simulation's coordinates: the floating origin follows the survivor while the ground loads.
                MoveBody(place.ToUnity() + Vector3.up * 0.2f);
                if (!LoadsForArrival(place.ToUnity()) || !StandsAt(place, bed))
                {
                    // The loading screen pauses the game, so nothing happens to a body with no floor yet.
                    Ui.ShowLoading(words);
                    float until = Time.realtimeSinceStartup + 90f;
                    while (!LoadsForArrival(place.ToUnity()) && Time.realtimeSinceStartup < until) yield return null;
                    until = Time.realtimeSinceStartup + 20f;
                    while (!StandsAt(place, bed) && Time.realtimeSinceStartup < until) yield return null;
                    // Props and furniture are placed in the frame they are made in; colliders follow.
                    yield return null;
                    yield return null;
                }
                Physics.SyncTransforms();
                Vector3 at = place.ToUnity();
                float ground = GroundHeight(at);
                if (bed == null || !FindBedside(bed, out Vector3 spot))
                    if (!SafeGround.TryFind(this, at, at.y + 1.5f, 6f, out spot) && !SafeGround.TryFind(this, at, ground + 300f, 40f, out spot))
                        spot = new Vector3(at.x, Mathf.Max(at.y, ground) + 0.2f, at.z);
                MoveBody(spot);
            }
            finally
            {
                Respawning = false;
                Ui.HideLoading();
            }
        }

        private void MoveBody(Vector3 position)
        {
            Player.Teleport(position);
            Session.ReportPlayerTransform(position.ToSim(), Session.Player.Yaw, new PlayerActivity());
            CameraRig.Settle();
        }

        /// <summary>Whether the ground, the props, the building and the bed at a place all exist yet.</summary>
        private bool StandsAt(Vec3 place, Structure bed) => IsWorldReadyAt(place.ToUnity())
            && (Chunks == null || Chunks.StandsAt(place)) && (CityBuildings == null || CityBuildings.StandsAt(place))
            && (bed == null || Sync.StructureViewOf(bed.Id) != null);

        /// <summary>Clear floor next to a bed, on the bed's own side of any wall.</summary>
        private bool FindBedside(Structure bed, out Vector3 spot)
        {
            Vector3 head = bed.Position.ToUnity() + Vector3.up * 0.95f;
            for (float r = 1.1f; r <= 3.3f; r += 0.4f)
                for (int i = 0; i < 16; i++)
                {
                    // Its long sides first.
                    float side = bed.Yaw + (i % 2 == 0 ? 90f : -90f) + (i / 2) * 22.5f;
                    Vector3 p = head + Quaternion.Euler(0f, side, 0f) * Vector3.forward * r;
                    if (!SafeGround.TryFind(this, p, head.y, 0f, out spot) || Mathf.Abs(spot.y - bed.Position.Y) > 0.7f) continue;
                    if (OpenBetween(head, spot + Vector3.up * 0.95f, bed)) return true;
                }
            spot = head;
            return false;
        }

        private bool OpenBetween(Vector3 from, Vector3 to, Structure except)
        {
            Vector3 way = to - from;
            int mask = Layers.Mask(Layers.Structure, Layers.Prop, Layers.Terrain) | 1;
            int n = Physics.RaycastNonAlloc(from, way.normalized, _sightHits, way.magnitude, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                StructureView view = _sightHits[i].collider.GetComponentInParent<StructureView>();
                if (view == null || view.Id != except.Id) return false;
            }
            return true;
        }
    }
}
