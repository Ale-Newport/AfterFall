using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    // R and X, which many things answer to: which of them they are for now (KeyRules), and the doing of it.
    public sealed partial class GameController
    {
        private string _rawPrompt, _toldPrompt;
        private bool _toldLoads, _toldJammed;
        private IInteractable _demolishAt, _heldAt;

        /// <summary>What the target is to R.</summary>
        private KeyTarget Near()
        {
            switch (_target)
            {
                case null: return KeyTarget.Nothing;
                case WindowPane _: return KeyTarget.Window;
                case CorpseView _: return KeyTarget.Body;
                case VehicleView _: return KeyTarget.Vehicle;
                case AnimalView _: return KeyTarget.Animal;
                case StructureView view: return view.Def.IsDoor ? KeyTarget.Door : HasTap(view, out _) ? KeyTarget.Sink : KeyTarget.Other;
                default: return KeyTarget.Other;
            }
        }

        /// <summary>A sink whose tap can be used beside what is kept under it.</summary>
        private bool HasTap(StructureView view, out Structure sink)
        {
            sink = null;
            return view.Def.Id == "loot_sink" && Session.World.Structures.TryGetValue(view.Id, out sink) && !sink.StorageLocked && Session.PlacedUse(sink) == "sink";
        }

        /// <summary>The target's own prompt with R as it is meant now, put together again only when one of them changes.</summary>
        private string Told(string prompt, RotateUse turn)
        {
            if (prompt == null || turn != RotateUse.Reload) return prompt;
            bool loads = Session.HeldFirearmLoads, jammed = Session.HeldFirearmJammed;
            if (prompt == _rawPrompt && loads == _toldLoads && jammed == _toldJammed) return _toldPrompt;
            _rawPrompt = prompt;
            _toldLoads = loads;
            _toldJammed = jammed;
            return _toldPrompt = KeyRules.Told(prompt, turn, loads, jammed);
        }

        /// <summary>A blow, a shove or a firearm to load: whatever else the hands hold is let go of for it.</summary>
        private bool Fights(GameInput i) =>
            i.Primary.WasPressedThisFrame() || i.Shove.WasPressedThisFrame() || (i.Rotate.WasPressedThisFrame() && Session.HeldFirearmLoads);

        /// <summary>R was pressed at the target.</summary>
        private void PressRotate(RotateUse turn)
        {
            switch (turn)
            {
                case RotateUse.Reload:
                    Warn(Reload());
                    break;
                case RotateUse.Curtain:
                    DrawCurtainAhead();
                    break;
                case RotateUse.Drag:
                    if (!_takingHold) StartCoroutine(TakeHoldOf((CorpseView)_target));
                    break;
                case RotateUse.Lock:
                    if (!Session.World.Structures.TryGetValue(((StructureView)_target).Id, out Structure door)) break;
                    OpResult locked = Session.SetDoorLocked(door.Id, !door.DoorLocked);
                    Toast(locked.Message, locked.Ok ? Severity.Info : Severity.Warning);
                    break;
                case RotateUse.Tap:
                    if (HasTap((StructureView)_target, out Structure sink)) FittingView.Use(this, "sink", null, sink.Position.ToUnity());
                    break;
                case RotateUse.Inspect:
                    OpenVehicle((VehicleView)_target);
                    break;
                case RotateUse.Shear:
                    Warn(ShearAnimal((AnimalView)_target));
                    break;
            }
        }

        /// <summary>X is held down (the scripted tour holds it too).</summary>
        private bool Pulls => Input.Deconstruct.IsPressed() || ScriptedHold == Held.TakeApart;

        /// <summary>F is held down.</summary>
        private bool Boards => Input.Engine.IsPressed() || ScriptedHold == Held.BoardUp;

        /// <summary>
        /// X and F, held, stay with the thing they were pressed at, or came to first. When it is lost from view, or one of the
        /// infected comes between, whatever else stands there is not taken apart instead: the key has to be let go first.
        /// </summary>
        private bool HoldsHere()
        {
            if (!Pulls && !Boards)
            {
                _heldAt = null;
                return true;
            }
            // At one of the dead in a fight: nothing comes of it, here or beside them.
            if (_quiet && _target == null) _jobStopped = true;
            // What was taken apart is gone; a window is made anew with its floor and stays the same one.
            if (_heldAt == null || (_heldAt is Object made && made == null && !(_heldAt is WindowPane))) _heldAt = _target;
            return Same(_heldAt, _target);
        }

        /// <summary>
        /// X held at the target: true once <paramref name="seconds"/> have passed. It begins again at another target, and does
        /// nothing more before the key is let go, so what stands behind stays whole.
        /// </summary>
        private bool HeldLongEnough(string doing, float seconds)
        {
            if (_demolishAt != _target) _demolishHold = 0f;
            _demolishAt = _target;
            _demolishHold += Time.deltaTime;
            CurrentPrompt = $"{doing}… {Mathf.Clamp01(_demolishHold / seconds) * 100:0}%";
            if (_demolishHold < seconds) return false;
            _demolishHold = 0f;
            return _jobStopped = true;
        }
    }
}
