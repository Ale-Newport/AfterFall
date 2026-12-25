using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    /// <summary>The keys that are held for work at a thing: X takes apart, forces and prises planks off; F boards up.</summary>
    internal enum Held { None, TakeApart, BoardUp }

    // The first hours: taking furniture apart, forcing and boarding up doors, silencing alarms, all by holding a key at them.
    public sealed partial class GameController
    {
        private enum HeldJob { None, Fitting, Furniture, Unboard, Padlock, Pry, Shoulder, Board, Bury, Burn, BoardWindow, UnboardWindow, ClearWindow, ShutWindow, SmashWindow }

        /// <summary>Seconds between two calls of a held job.</summary>
        private const float HeldTick = 0.2f;

        /// <summary>Which of the two keys the scripted tour keeps down.</summary>
        internal Held ScriptedHold { get; set; }

        private HeldJob _job;
        private IInteractable _jobTarget;
        private float _jobTick;
        private bool _jobStopped;
        private float _toolScan, _workUntil;

        /// <summary>A held job (prising a door open, taking planks off) is in hand: its body motion goes on.</summary>
        internal bool HandsAtWork => Time.time < _workUntil;

        /// <summary>A hammer, a crowbar or an axe is in the backpack (looked up twice a second for the prompts).</summary>
        public bool CanTakeApart { get; private set; }

        /// <summary>A crowbar or a hammer is in the backpack.</summary>
        public bool CanUnboard { get; private set; }

        /// <summary>A crowbar is in the backpack.</summary>
        public bool HasCrowbar { get; private set; }

        /// <summary>A hammer, planks and nails are in the backpack.</summary>
        public bool CanBoardUp { get; private set; }

        partial void InitializeScavenging()
        {
            Session.RestingPlace = RestingPlace;
            _subscriptions.Add(Session.Events.Subscribe<FittingRemoved>(e =>
            {
                if (!WorldState.TryFitting(e.Key, out string plan, out int ordinal)) return;
                if (CityBuildings != null) CityBuildings.Refit(plan, ordinal);
                RefittablePlan.Refit(plan);
            }));
            var alarms = new GameObject("Alarms");
            alarms.transform.SetParent(_worldRoot, false); // world coordinates under the anchor, so they follow the floating origin
            alarms.AddComponent<AlarmPanels>().Initialize(this);
            _subscriptions.Add(Session.Events.Subscribe<ObjectiveMet>(e =>
            {
                if (!Session.World.Settings.IsCreative()) Toast($"Journal: {e.Text.Substring(0, 1).ToLowerInvariant()}{e.Text.Substring(1)} — done.", Severity.Success);
            }));
            _subscriptions.Add(Session.Events.Subscribe<AlarmRinging>(e => Audio.SetCaption("[A burglar alarm starts ringing]")));
        }

        partial void UpdateScavenging()
        {
            RefittablePlan.Work(this);
            _toolScan -= Time.deltaTime;
            if (_toolScan > 0f) return;
            _toolScan = 0.5f;
            CanTakeApart = Session.CarriedTool(DismantleRules.Tools).Found;
            CanUnboard = Session.CarriedTool(PlankRules.RemoveTools).Found;
            HasCrowbar = Session.CarriedTool(BreakInRules.CrowbarAction).Found;
            Inventory bag = Session.Player.Inventory;
            CanBoardUp = bag.Available(DismantleRules.PlankItem) > 0 && bag.Available(DismantleRules.NailItem) >= PlankRules.NailsEach && Session.CarriedTool("hammer").Found;
        }

        partial void ScavengingKeys()
        {
            if (Input.Journal.WasPressedThisFrame()) Ui.ToggleJournal();
            if (Input.Search.WasPressedThisFrame() && GameplayInputActive && !Session.Player.InVehicle && !Player.Climbing) Ui.ToggleNearby();
        }

        private static readonly string[] Compass = { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" };

        partial void IntroScavenging(ref string text)
        {
            if (Session.World.Settings.IsCoast())
                text = "The bus has set you down at your stop on the Kessel Coast. " + WhereToGo() + " (F1 for help)";
        }

        /// <summary>Where the survivor's own house is, or what to look for when they have none.</summary>
        private string WhereToGo()
        {
            StartingHome home = Session.World.Home;
            if (home == null) return "Look for food, water and a door that locks in the houses around you.";
            Vec3 at = Session.Player.Position;
            string way = Compass[(int)Mathf.Repeat(Mathf.Round(MapGeometry.Bearing(at, home.Door) / 45f), 8f)];
            return $"Your house, {home.Name}, is {Vec3.DistanceXZ(at, home.Door):0} m to the {way}: it is marked on your map.";
        }

        // ------------------------------------------------------------------ held jobs

        /// <summary>
        /// What holding X (take apart, force, take planks off) or F (board up) does to the thing aimed at. Runs before the
        /// demolish key: true while one of these jobs is in hand.
        /// </summary>
        private bool HoldJob()
        {
            bool down = Input.Deconstruct.IsPressed() || ScriptedHold == Held.TakeApart, up = !down && (Input.Engine.IsPressed() || ScriptedHold == Held.BoardUp);
            HeldJob job = down || up ? JobAt(_target, up) : HeldJob.None;
            if (job == HeldJob.None)
            {
                if (_job != HeldJob.None) EndJob();
                if (!down && !up) _jobStopped = false;
                _smash = 0f;
                // Still holding on after a job: nothing behind it is demolished before the key is let go.
                return _jobStopped && down;
            }
            if (_jobStopped) return true; // done or refused: let go of the key first
            if (job != _job || _target != _jobTarget)
            {
                _job = job;
                _jobTarget = _target;
                _jobTick = HeldTick;
                _smash = 0f;
            }
            _jobTick += Time.deltaTime;
            _workUntil = Time.time + 0.15f;
            Player.FaceAim(0.3f);
            if (_jobTick >= HeldTick)
            {
                float dt = Mathf.Min(_jobTick, 2f * HeldTick);
                _jobTick = 0f;
                Do(job, dt);
            }
            if (_job == HeldJob.SmashWindow || _job == HeldJob.ShutWindow) CurrentPrompt = Doing(job) + "…";
            else if (_job != HeldJob.None) CurrentPrompt = $"{Doing(job)}… {Session.HeldWork01 * 100f:0}%";
            return true;
        }

        private HeldJob JobAt(IInteractable target, bool up)
        {
            if (target is CorpseView body) return body.InTow || !Session.BodyInReach(body.Id, out _) ? HeldJob.None : up ? HeldJob.Burn : HeldJob.Bury;
            if (target is WindowPane pane) return pane == null ? HeldJob.None : WindowJob(pane, up);
            if (target is FittingView fitting) return !up && fitting.ComesApart ? HeldJob.Fitting : HeldJob.None;
            if (!(target is StructureView view) || view == null || !Session.World.Structures.TryGetValue(view.Id, out Structure s) || !s.IsComplete) return HeldJob.None;
            if (view.Def.IsDoor)
            {
                if (up) return DoorRules.IsPassable(s, view.Def) ? HeldJob.None : HeldJob.Board;
                if (PlankRules.Boarded(s)) return HeldJob.Unboard;
                if (s.PlayerBuilt || !s.DoorLocked || DoorRules.IsPassable(s, view.Def)) return HeldJob.None;
                if (LockRules.Padlocked(s)) return HeldJob.Padlock;
                return HasCrowbar ? HeldJob.Pry : HeldJob.Shoulder;
            }
            return !up && Services.GameSession.ComesApart(s) ? HeldJob.Furniture : HeldJob.None;
        }

        private string Doing(HeldJob job)
        {
            switch (job)
            {
                case HeldJob.Unboard: return "Taking the planks off";
                case HeldJob.Pry: return "Prising the door open";
                case HeldJob.Shoulder: return "Throwing your shoulder at the door";
                case HeldJob.Board: case HeldJob.BoardWindow: return "Nailing up a plank";
                case HeldJob.UnboardWindow: return "Taking the planks off";
                case HeldJob.ClearWindow: return "Picking the glass out of the frame";
                case HeldJob.ShutWindow: return "Shutting the window";
                case HeldJob.SmashWindow: return "Drawing back to break the glass";
                case HeldJob.Padlock: return "Working at the padlock";
                case HeldJob.Bury: return "Digging a grave";
                case HeldJob.Burn: return Session.PyreWith() == "wood" ? "Stacking wood round the body" : "Pouring petrol over the body";
                default: return "Taking it apart";
            }
        }

        private void Do(HeldJob job, float dt)
        {
            if (_jobTarget is WindowPane pane)
            {
                DoWindow(job, pane, dt);
                return;
            }
            Vector3 at = _jobTarget.FocusPoint;
            OpResult r;
            var view = _jobTarget as StructureView;
            Structure s = null;
            if (view != null && Session.World.Structures.TryGetValue(view.Id, out s) && view.Def.IsDoor) at = LockPoint(s);
            switch (job)
            {
                case HeldJob.Fitting:
                    var fitting = (FittingView)_jobTarget;
                    r = Session.DismantleFitting(fitting.Kind, fitting.Key, at.ToSim(), dt);
                    if (r.Ok && r.Message.Length > 0) fitting.Remove();
                    break;
                case HeldJob.Furniture: r = Session.DismantleStructure(view.Id, dt); break;
                case HeldJob.Bury:
                case HeldJob.Burn:
                    if (!DoToBody(job, dt)) return;
                    EndJob();
                    _jobStopped = true;
                    return;
                case HeldJob.Board: r = Session.BoardDoor(view.Id, dt); break;
                case HeldJob.Unboard: r = Session.UnboardDoor(view.Id, dt); break;
                case HeldJob.Pry: r = Session.PryDoor(view.Id, dt); break;
                case HeldJob.Padlock:
                    ToolRef cutter = Session.CarriedTool(LockRules.CutAction + "|" + LockRules.PryAction);
                    r = cutter.Found ? BreakPadlock(view.Id, cutter.Slot) : OpResult.Fail("no_tool", "It is padlocked. Bolt cutters cut a padlock off; a crowbar prises its hasp off.");
                    if (r.Code == "busy") return;
                    _jobStopped = true;
                    if (r.Ok) _workUntil = Time.time + BodyActions.Duration(BodyAction.Repair);
                    else ToastThrottled(r.Message, Severity.Warning);
                    return;
                default:
                    if (Session.Now < Session.Player.NextActionTime || _strikePending) return;
                    Shoulder(view.Id, at);
                    return;
            }
            if (!r.Ok)
            {
                EndJob();
                _jobStopped = true;
                ToastThrottled(r.Message, Severity.Warning);
                return;
            }
            bool pry = job == HeldJob.Pry || job == HeldJob.Unboard;
            BodyAction motion = pry ? BodyAction.Repair : BodyAction.Hammer;
            if (r.Message.Length == 0)
            {
                // Each blow of the hammer is heard as it lands; a crowbar works on without a break.
                if (Player.Rig.Action == motion) return;
                float contact = Player.Act(motion, at);
                if (!pry) StartCoroutine(Knock(contact, at));
                return;
            }
            Toast(r.Message, Severity.Success);
            Audio.PlayAt("impact_wood", at, 1f, 0.2f);
            WorldEffects.Impact(at, CameraRig.Camera.transform.position, 0.5f);
            if (job == HeldJob.Pry) CameraRig.Shake(0.15f);
            // Another plank goes up while the key stays down; everything else is finished.
            if (job == HeldJob.Board && PlankRules.Count(s) < PlankRules.MaxPlanks) return;
            EndJob();
            _jobStopped = true;
        }

        private System.Collections.IEnumerator Knock(float delay, Vector3 at)
        {
            Vec3 sim = at.ToSim();
            yield return new WaitForSeconds(delay);
            Audio.PlayAt("build", sim.ToUnity(), 0.8f, 0.2f);
        }

        /// <summary>One shoulder charge: the body goes in with a short blow, and what the door does shows at the impact.</summary>
        private void Shoulder(EntityId door, Vector3 at)
        {
            _strikePending = true;
            StartCoroutine(ShoulderAt(Player.Act(BodyAction.Punch, at), door, at.ToSim()));
        }

        private System.Collections.IEnumerator ShoulderAt(float delay, EntityId door, Vec3 at)
        {
            yield return new WaitForSeconds(delay);
            _strikePending = false;
            OpResult r = Session.ShoulderDoor(door);
            if (r.Code == "busy") yield break;
            if (!r.Ok)
            {
                _jobStopped = true;
                ToastThrottled(r.Message, Severity.Warning);
                yield break;
            }
            bool open = Session.World.Structures.TryGetValue(door, out Structure s) && s.DoorOpen;
            Audio.PlayAt(open ? "impact_wood" : "door", at.ToUnity(), 1f, 0.15f);
            CameraRig.Shake(open ? 0.3f : 0.18f);
            if (open) Toast(r.Message, Severity.Success);
            else ToastThrottled(r.Message, Severity.Info);
        }

        private void EndJob()
        {
            if (_job != HeldJob.None && Player.Rig.Action == BodyAction.Repair) Player.EndAction();
            _job = HeldJob.None;
            _jobTarget = null;
        }

        /// <summary>
        /// The blow of an axe or a sledgehammer that hit nobody lands on the locked or boarded door ahead, if there is one.
        /// </summary>
        private bool StrikeDoorAhead()
        {
            if (!(_target is StructureView door) || door == null || !door.Def.IsDoor || !Session.World.Structures.TryGetValue(door.Id, out Structure s)) return false;
            if (!BreakInRules.BreaksDoors(Session.EquippedItem) || DoorRules.IsPassable(s, door.Def) || (!s.DoorLocked && !PlankRules.Boarded(s))) return false;
            Vector3 at = LockPoint(s);
            OpResult r = Session.StrikeDoor(door.Id);
            if (r.Code == "busy") return true;
            if (!r.Ok)
            {
                ToastThrottled(r.Message, Severity.Warning);
                return true;
            }
            Audio.PlayAt("impact_wood", at, 1f, 0.15f);
            WorldEffects.Impact(at, CameraRig.Camera.transform.position, 0.7f);
            CameraRig.Shake(0.2f);
            ToastThrottled(r.Message, Severity.Info);
            return true;
        }
    }
}
