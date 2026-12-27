using System.Collections;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.AI;

namespace Afterfall.Presentation
{
    // Windows: what the keys do at one, how it looks and sounds when it changes, and the infected's ways through those that stand open.
    public sealed partial class GameController
    {
        /// <summary>The NavMesh area of ways through windows. Only the infected climb; everyone else keeps to doors.</summary>
        private const int WindowArea = 2;

        /// <summary>The areas for those who do not climb.</summary>
        internal const int OnFoot = NavMesh.AllAreas & ~(1 << WindowArea);

        /// <summary>What a metre through a window counts for a metre of walking: a door close by is taken first.</summary>
        private const float ClimbCost = 5f;

        private sealed class WindowLink
        {
            public string Key;
            public Vec3 Out, In;
            public NavMeshLinkInstance Instance;
        }

        private readonly List<WindowLink> _windowLinks = new List<WindowLink>();
        private readonly HashSet<string> _linked = new HashSet<string>();
        private float _linkScan;
        private int _linkShift;
        private bool _linkBaking;

        private string _easing = "";
        private float _easeUntil, _smash;
        private bool _easeRefused;

        partial void InitializeWindows()
        {
            Session.Footing = Footing;
            Session.Windows.Shuttered = Shopfront.ShutterDown;
            _subscriptions.Add(Session.Events.Subscribe<WindowChanged>(OnWindowChanged));
            _subscriptions.Add(Session.Events.Subscribe<InfectedClimbs>(e =>
            {
                if (!Session.Windows.TryFind(e.Window, out WindowSite site)) return;
                Vector3 at = site.Middle.ToUnity();
                Audio.PlayAt("impact_soft", at, 0.8f);
                if (Player != null && Vector3.Distance(at, Player.transform.position) < 18f) Audio.SetCaption($"[Something climbs through a window {Audio.Direction(at)}]", Domain.Audio.CaptionRank.Danger);
            }));
        }

        // What a body can stand on out there: the roof of a car, a crate, or the ground.
        private float Footing(Vec3 at)
        {
            Vector3 from = at.ToUnity() + Vector3.up * 0.15f;
            return Physics.Raycast(from, Vector3.down, out RaycastHit hit, 30f, Layers.SolidMask | Layers.Mask(Layers.Vehicle), QueryTriggerInteraction.Ignore) && hit.normal.y > 0.7f
                ? hit.point.ToSim().Y : Session.World.Layout.HeightAt(at.X, at.Z);
        }

        // ------------------------------------------------------------------ showing them

        /// <summary>Gives the windows of a floor that was just made the look of now. True when one changed while it was being made.</summary>
        internal bool ShowWindows(PlanBuilder.FloorWork floor)
        {
            if (floor.Windows == null) return false;
            bool again = false;
            foreach (WindowPane pane in floor.Windows)
            {
                WindowState s = Session.World.WindowAt(pane.Key);
                // One changed and changed back while the floor was made was drawn as it was in between.
                if (s != null || !pane.InBatch || pane.Redrawn) again |= pane.Show(s);
            }
            return again;
        }

        /// <summary>
        /// The same while the floor is still hidden, from the window at <paramref name="next"/> on and until the time is spent: the
        /// fall leaves whole rows of changed windows. True when all of them have been seen to.
        /// </summary>
        internal bool ShowWindows(PlanBuilder.FloorWork floor, ref int next, float budgetMs)
        {
            if (floor.Windows == null) return true;
            var spent = System.Diagnostics.Stopwatch.StartNew();
            while (next < floor.Windows.Count)
            {
                WindowPane pane = floor.Windows[next++];
                WindowState s = Session.World.WindowAt(pane.Key);
                if (s == null && pane.InBatch) continue;
                pane.Show(s);
                if (spent.Elapsed.TotalMilliseconds >= budgetMs) break;
            }
            return next >= floor.Windows.Count;
        }

        private void OnWindowChanged(WindowChanged e)
        {
            WindowPane pane = WindowPane.At(e.Key);
            Vector3 at = e.Position.ToUnity();
            WindowState s = Session.World.WindowAt(e.Key);
            if (e.Change != WindowChange.Struck && PlanWindows.TryKey(e.Key, out string plan, out int floor))
            {
                if (pane == null) CityBuildings?.RedrawOutside(plan, floor);
                else if (pane.Show(s))
                {
                    if (CityBuildings != null) CityBuildings.RefitFloor(plan, floor);
                    RefittablePlan.Refit(plan);
                }
            }
            RoomLighting.WindowChanged(e.Key);
            _linkScan = 0f;
            if (Player == null || (at - Player.transform.position).sqrMagnitude > 70f * 70f) return;
            Vector3 eye = CameraRig.ViewTransform.position;
            switch (e.Change)
            {
                case WindowChange.Opened:
                case WindowChange.Closed: Audio.PlayAt("window", at, 0.6f); break;
                case WindowChange.Broken:
                    Audio.PlayAt("glass_break", at, 1f, 0.12f);
                    if (Audio.Carries("glass_break", at)) Audio.SetCaption($"[Glass breaks {Audio.Direction(at)}]", Audio.RankAt(at));
                    WorldEffects.Impact(at, eye, 0.5f);
                    break;
                case WindowChange.Cleared: Audio.PlayAt("glass_clear", at, 0.7f, 0.12f); break;
                case WindowChange.Curtain: Audio.PlayAt("curtain", at, 0.5f); break;
                case WindowChange.Struck:
                    bool planks = WindowRules.Planks(s) > 0;
                    Audio.PlayAt(planks ? "impact_wood" : "glass_tap", at, 1f, 0.15f);
                    if (planks) WorldEffects.Impact(at, eye, 0.4f);
                    break;
                default:
                    Audio.PlayAt("impact_wood", at, 1f, 0.2f);
                    WorldEffects.Impact(at, eye, 0.5f);
                    break;
            }
        }

        // ------------------------------------------------------------------ what the survivor does

        /// <summary>The window the survivor is at and looks at, or null (diagnostics, the tour).</summary>
        internal WindowPane WindowAhead => _target as WindowPane;

        /// <summary>E at a window: through it when nothing is in the way, otherwise to its latch.</summary>
        internal void UseWindow(WindowPane pane)
        {
            _easeRefused = false;
            WindowState s = Session.World.WindowAt(pane.Key);
            if (WindowRules.Passable(s) || (WindowRules.Broken(s) && WindowRules.Planks(s) > 0)) ClimbWindow(pane);
            else EaseWindow(pane, 0f);
        }

        /// <summary>E held at a window that is shut: it is eased open.</summary>
        internal void EaseWindow(WindowPane pane, float dt)
        {
            if (_easeRefused || Player.Climbing || WindowRules.Open(Session.World.WindowAt(pane.Key)) || WindowRules.Broken(Session.World.WindowAt(pane.Key))) return;
            OpResult r = Session.OpenWindow(pane.Key, dt);
            if (!r.Ok || r.Message.Length > 0)
            {
                // Done or refused: the key does nothing more until it is pressed again.
                _easeRefused = true;
                _easing = "";
                if (!r.Ok) ToastThrottled(r.Message, Severity.Warning);
                return;
            }
            _easing = pane.Key;
            _easeUntil = Time.time + 0.4f;
            Player.FaceAim(0.4f);
            if (Player.Rig.Action != BodyAction.Reach) Player.Act(BodyAction.Reach, pane.FocusPoint);
        }

        /// <summary>How far the window with this key has been eased open while E is held at it, 0 to 1, or -1.</summary>
        internal float Easing(string key) => _easing == key && Time.time < _easeUntil ? Session.HeldWork01 : -1f;

        /// <summary>Climbs through a window from the side the survivor is on.</summary>
        internal bool ClimbWindow(WindowPane pane)
        {
            if (Player.Climbing || Player.Vehicle != null || _strikePending || !Player.IsGrounded) return false;
            OpResult r = Session.CanClimb(pane.Key, out _, out Vec3 to);
            if (!r.Ok || !Session.Windows.TryFind(pane.Key, out WindowSite site))
            {
                ToastThrottled(r.Message, Severity.Warning);
                return false;
            }
            string key = pane.Key;
            Player.ClimbThrough(site.OverSill, to, () => Session.ClimbedThrough(key));
            return true;
        }

        /// <summary>R at a window from inside: its curtains or its blind. True when there was something to draw.</summary>
        internal bool DrawCurtainAhead()
        {
            if (!(_target is WindowPane pane) || pane == null || pane.Window.Dress == WindowDress.None || !pane.Inside(Player.transform.position)) return false;
            OpResult r = Session.DrawCurtain(pane.Key);
            if (r.Ok) Player.Act(BodyAction.Reach, pane.FocusPoint + Vector3.up * 0.3f);
            else ToastThrottled(r.Message, Severity.Warning);
            return true;
        }

        /// <summary>One tick of what X or F does at a window.</summary>
        private void DoWindow(HeldJob job, WindowPane pane, float dt)
        {
            Vector3 at = pane.FocusPoint;
            OpResult r;
            switch (job)
            {
                case HeldJob.BoardWindow: r = Session.BoardWindow(pane.Key, dt); break;
                case HeldJob.UnboardWindow: r = Session.UnboardWindow(pane.Key, dt); break;
                case HeldJob.ClearWindow: r = Session.ClearWindow(pane.Key, dt); break;
                case HeldJob.ShutWindow:
                    r = Session.CloseWindow(pane.Key);
                    if (r.Ok) Player.Act(BodyAction.Reach, at);
                    break;
                default:
                    // Not at a touch of the key: glass that is broken stays broken.
                    _smash += dt;
                    if (_smash < 0.6f || _strikePending) return;
                    _smash = 0f;
                    StartCoroutine(SmashAt(Player.Act(StrikeFor(Session.EquippedItem), at), pane.Key));
                    EndJob();
                    _jobStopped = true;
                    return;
            }
            if (!r.Ok)
            {
                EndJob();
                _jobStopped = true;
                ToastThrottled(r.Message, Severity.Warning);
                return;
            }
            if (r.Message.Length == 0)
            {
                BodyAction motion = job == HeldJob.BoardWindow ? BodyAction.Hammer : BodyAction.Repair;
                if (Player.Rig.Action == motion) return;
                Player.ActWith(_jobItem, motion, at);
                return;
            }
            Toast(r.Message, Severity.Success);
            if (job == HeldJob.BoardWindow && WindowRules.Planks(Session.World.WindowAt(pane.Key)) < PlankRules.MaxPlanks) return;
            EndJob();
            _jobStopped = true;
        }

        private IEnumerator SmashAt(float delay, string key)
        {
            _strikePending = true;
            yield return new WaitForSeconds(delay);
            _strikePending = false;
            if (Session.Player.Vitals.IsDead) yield break;
            StrikeWindow(key);
        }

        private void StrikeWindow(string key)
        {
            OpResult r = Session.StrikeWindow(key);
            if (r.Code == "busy") return;
            if (r.Ok) CameraRig.Shake(0.2f);
            ToastThrottled(r.Message, r.Ok ? Severity.Info : Severity.Warning);
        }

        /// <summary>A blow that met nobody goes into the window ahead: planks give way to an axe, glass to anything.</summary>
        private bool StrikeWindowAhead()
        {
            // Only one that is looked at: a swing beside a window leaves it whole.
            if (!(_target is WindowPane pane) || pane == null || AimPoint == null || Session.Windows.ShutterDown(pane.Window)) return false;
            WindowState s = Session.World.WindowAt(pane.Key);
            bool planks = WindowRules.Planks(s) > 0;
            if (planks ? !BreakInRules.BreaksDoors(Session.EquippedItem) : WindowRules.Open(s) || (WindowRules.Broken(s) && (s.Cleared || Session.EquippedItem?.Tool == null))) return false;
            StrikeWindow(pane.Key);
            return true;
        }

        // ------------------------------------------------------------------ shots through glass

        private readonly List<string> _shotPanes = new List<string>();

        /// <summary>As a raycast for a round: through the panes on its way (<paramref name="through"/> remembers them), stopped by planks.</summary>
        private bool ShotRay(Vector3 from, Vector3 along, float reach, out RaycastHit hit, List<string> through)
        {
            for (int i = 0; ; i++)
            {
                if (!Physics.Raycast(from, along, out hit, reach, ShotMask, QueryTriggerInteraction.Ignore)) return false;
                if (i >= 6 || !hit.collider.TryGetComponent(out WindowPane pane) || WindowRules.Planks(Session.World.WindowAt(pane.Key)) > 0) return true;
                if (through != null && !through.Contains(pane.Key)) through.Add(pane.Key);
                reach -= hit.distance + 0.02f;
                from = hit.point + along * 0.02f;
                if (reach <= 0f) return true;
            }
        }

        private void ShatterShotPanes()
        {
            foreach (string key in _shotPanes) Session.ShatterWindow(key);
            _shotPanes.Clear();
        }

        // ------------------------------------------------------------------ sight

        /// <summary>Whether nothing but clear glass is between two points: no wall, no curtain, no boarded window.</summary>
        internal bool InPlainSight(Vector3 eye, Vector3 at) => GlassSight.Clear(eye, at) && !Session.Windows.Hidden(eye.ToSim(), at.ToSim());

        // ------------------------------------------------------------------ the infected's ways through

        partial void UpdateWindows()
        {
            if (!NavReady || _surface == null) return;
            if (_linkBaking && !NavBaking || _linkShift != OriginShifts)
            {
                // New ground under them, or all of them moved: they are laid again.
                RemoveWindowLinks();
                _linkShift = OriginShifts;
                _linkScan = 0f;
            }
            _linkBaking = NavBaking;
            _linkScan -= Time.deltaTime;
            if (_linkScan > 0f || NavBaking) return;
            _linkScan = 1.5f;
            _linked.Clear();
            for (int i = _windowLinks.Count - 1; i >= 0; i--)
            {
                WindowLink link = _windowLinks[i];
                if (WindowRules.Passable(Session.World.WindowAt(link.Key)) && WindowPane.At(link.Key) != null) _linked.Add(link.Key);
                else
                {
                    NavMesh.RemoveLink(link.Instance);
                    _windowLinks.RemoveAt(i);
                }
            }
            foreach (KeyValuePair<string, WindowState> kv in Session.World.Windows)
                if (WindowRules.Passable(kv.Value) && !_linked.Contains(kv.Key) && WindowPane.At(kv.Key) != null) Link(kv.Key);
        }

        // The NavMesh is Unity's and outlives a game: what is laid in it has to be taken up again.
        private void RemoveWindowLinks()
        {
            foreach (WindowLink link in _windowLinks) NavMesh.RemoveLink(link.Instance);
            _windowLinks.Clear();
        }

        private void Link(string key)
        {
            if (!Session.Windows.TryFind(key, out WindowSite site) || site.Window.Floor != 0) return;
            if (!Session.Windows.TryWay(site, true, Session.Windows.Ground, out Vec3 from, out Vec3 to, out _)) return;
            if (!NavMesh.SamplePosition(from.ToUnity(), out NavMeshHit outside, 0.9f, OnFoot) || !NavMesh.SamplePosition(to.ToUnity(), out NavMeshHit inside, 0.6f, OnFoot)) return;
            // Both on their own side: next to a wall the nearest ground may lie beyond it.
            if (site.Outward(outside.position.ToSim()) <= 0f || site.Outward(inside.position.ToSim()) >= 0f) return;
            NavMeshLinkInstance made = NavMesh.AddLink(new NavMeshLinkData
            {
                startPosition = outside.position, endPosition = inside.position, width = 0f, bidirectional = true, area = WindowArea, costModifier = ClimbCost, agentTypeID = _surface.agentTypeID
            });
            if (NavMesh.IsLinkValid(made)) _windowLinks.Add(new WindowLink { Key = key, Out = outside.position.ToSim(), In = inside.position.ToSim(), Instance = made });
        }

        /// <summary>The window whose way through an infected has come to, or null.</summary>
        internal string WindowLinkAt(Vector3 at)
        {
            Vec3 p = at.ToSim();
            string best = null;
            float nearest = 1.2f;
            foreach (WindowLink link in _windowLinks)
            {
                float d = Mathf.Min(Vec3.Distance(link.Out, p), Vec3.Distance(link.In, p));
                if (d >= nearest) continue;
                nearest = d;
                best = link.Key;
            }
            return best;
        }

        /// <summary>How many windows the infected can climb through now (diagnostics, the tour).</summary>
        public int WindowWays => _windowLinks.Count;
    }
}
