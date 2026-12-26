using Afterfall.Core;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Events;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    // What the survivor does with the dead: goes through their pockets, drags them away, buries and burns them.
    public sealed partial class GameController
    {
        internal static string BodyName(CorpseState c) => c.Name.Length > 0 ? c.Name + "'s body" : c.WasInfected ? "dead infected" : "dead body";

        internal string BodyPrompt(CorpseState c)
        {
            string who = Capital(BodyName(c));
            if (c.Burning) return $"{who} — burning";
            float done = Session.SearchedBody01(c.Id);
            if (done > 0f) return $"Searching {GameSession.CalledBody(c)}… {done * 100f:0}%";
            string prompt = who + (!c.Searched ? " · [Hold E] Search" : c.Contents != null && !c.Contents.IsEmpty ? " · [E] Look again" : " (searched)");
            // With a firearm in hand R loads it: there are bodies about where that matters.
            if (Session.HeldFirearm == null) prompt += " · [R] Drag";
            if (_canDig && Session.SoftGround(CorpseRules.Middle(c))) prompt += " · [Hold X] Bury";
            if (_canBurn && Session.BurnsHere(CorpseRules.Middle(c))) prompt += " · [Hold F] Burn";
            return prompt;
        }

        private bool _canDig, _canBurn, _takingHold;
        private float _bodyToolScan;

        partial void InitializeCorpses()
        {
            // Only earth is dug: not a slab, a deck, a bridge or the street laid over it.
            Session.GroundGives = at => Physics.Raycast(at.ToUnity() + Vector3.up, Vector3.down, out RaycastHit hit, 3f, Layers.SolidMask, QueryTriggerInteraction.Ignore) && hit.collider is TerrainCollider;
            _subscriptions.Add(Session.Events.Subscribe<BodyLit>(e =>
            {
                WorldEffects.Sparks(e.Position.ToUnity() + Vector3.up * 0.3f, CameraRig.ViewTransform.position);
                Audio.SetCaption("[A fire takes hold]");
            }));
            InitializeKinds();
        }

        /// <summary>What the work needs is looked up twice a second, for the prompts.</summary>
        partial void UpdateCorpses()
        {
            UpdateKinds();
            _bodyToolScan -= Time.deltaTime;
            if (_bodyToolScan > 0f || Session.World.Corpses.Count == 0) return;
            _bodyToolScan = 0.5f;
            _canDig = Session.CarriedTool(CorpseRules.DigAction).Found;
            _canBurn = Session.PyreWith().Length > 0;
        }

        /// <summary>
        /// R takes a body by the ankles and lets go of it again. True while one is in tow: then nothing else is used but doors, and
        /// a blow lets go of it first.
        /// </summary>
        private bool HaulBody(GameInput i)
        {
            if (!Session.DraggedBody.IsValid)
            {
                if (i.Rotate.WasPressedThisFrame() && _target is CorpseView body && !_takingHold && Session.HeldFirearm == null) StartCoroutine(TakeHoldOf(body));
                return false;
            }
            if (i.Primary.WasPressedThisFrame() || i.Shove.WasPressedThisFrame())
            {
                Session.LetGo();
                return false;
            }
            var door = _target as StructureView;
            if (door != null && !door.Def.IsDoor) door = null;
            CurrentPrompt = (door != null ? door.Prompt(this) + " · " : "") + "[R] Let go of the body";
            if (i.Rotate.WasPressedThisFrame()) Session.LetGo();
            else if (door != null && i.Interact.WasPressedThisFrame()) door.Interact(this);
            return true;
        }

        /// <summary>Steps up to its feet, bends down and takes hold.</summary>
        internal System.Collections.IEnumerator TakeHoldOf(CorpseView body)
        {
            if (!Session.World.Corpses.TryGetValue(body.Id, out CorpseState c) || c.Burning) yield break;
            _takingHold = true;
            Afterfall.Core.EntityId id = body.Id;
            yield return new WaitForSeconds(Player.WorkOver(BodyAction.PickUp, c.Position.ToUnity() + Vector3.up * 0.12f));
            _takingHold = false;
            OpResult r = Session.TakeHold(id);
            if (r.Ok) Audio.PlayAt("impact_soft", c.Position.ToUnity(), 0.5f, 0.2f);
            else ToastThrottled(r.Message, Severity.Warning);
        }

        /// <summary>A stretch of digging or of building a pyre; true when it is finished or cannot go on.</summary>
        private bool DoToBody(HeldJob job, float dt)
        {
            var view = (CorpseView)_jobTarget;
            Vector3 at = view.FocusPoint;
            OpResult r = job == HeldJob.Bury ? Session.BuryBody(view.Id, dt) : Session.BurnBody(view.Id, dt);
            if (!r.Ok)
            {
                ToastThrottled(r.Message, Severity.Warning);
                return true;
            }
            if (r.Message.Length > 0)
            {
                Toast(r.Message, Severity.Success);
                return true;
            }
            if (Player.Occupied) return false;
            Vector3 beside = at + Flat(Player.transform.position - at).normalized * 0.35f;
            if (job == HeldJob.Bury) StartCoroutine(Dig(Player.WorkOver(BodyAction.Thrust, beside), beside));
            else Player.WorkOver(BodyAction.Harvest, at);
            return false;
        }

        private System.Collections.IEnumerator Dig(float delay, Vector3 at)
        {
            Afterfall.Core.Vec3 sim = at.ToSim();
            yield return new WaitForSeconds(delay);
            WorldEffects.Impact(sim.ToUnity(), CameraRig.ViewTransform.position, 0.35f);
            Audio.PlayAt("impact_soft", sim.ToUnity(), 0.8f, 0.2f);
        }

        /// <summary>E at a body: held, it is searched, and what was found is shown; one searched before opens at once.</summary>
        internal void TouchBody(CorpseView view, float dt)
        {
            if (!Session.World.Corpses.TryGetValue(view.Id, out CorpseState c)) return;
            if (c.Searched)
            {
                // Only a new press: the one that searched it is still held.
                if (dt > 0f) return;
                if (c.Contents.IsEmpty) Toast("There is nothing left on " + GameSession.CalledBody(c) + ".", Severity.Info);
                else OpenPockets(view, c);
                return;
            }
            OpResult r = Session.SearchBody(view.Id, dt);
            if (!r.Ok)
            {
                ToastThrottled(r.Message, Severity.Warning);
                return;
            }
            if (!c.Searched)
            {
                Player.Rummage(view.FocusPoint, view.transform.right);
                return;
            }
            if (r.Message.Length > 0) Toast(r.Message, Severity.Info);
            else OpenPockets(view, c);
        }

        private void OpenPockets(CorpseView view, CorpseState c)
        {
            Ui.OpenContainer(c.Contents.Id, Capital(BodyName(c)), () =>
            {
                if (view != null) Player.WorkOver(BodyAction.Harvest, view.FocusPoint);
            });
        }
    }
}
