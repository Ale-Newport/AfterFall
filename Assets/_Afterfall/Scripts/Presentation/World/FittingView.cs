using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>Reuses the solid collider from the plan. Never inserts another navigation obstacle.</summary>
    public sealed class FittingView : MonoBehaviour, IInteractable
    {
        public string Kind { get; private set; }
        private string _key;
        private string _prompt;

        public static void Attach(GameObject go, string kind, string key = null)
        {
            var view = go.AddComponent<FittingView>();
            view.Kind = kind;
            view._key = key;
            string label = kind == "tv" ? "TV cabinet" : kind.Replace('_', ' ');
            view._prompt = $"[E] {Verb(kind)} · {label}";
        }

        public static void Seat(Transform parent, Vector3 center, Quaternion rotation, Vector3 size)
        {
            var go = new GameObject("Seat") { layer = Layers.Interactable };
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(center, rotation);
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            box.isTrigger = true;
            Attach(go, "bench");
        }

        internal static string Verb(string kind)
        {
            switch (GameSession.ActionFor(kind))
            {
                case FittingAction.Examine: return "Examine wounds";
                case FittingAction.Exercise: return "Exercise";
                case FittingAction.Play: return kind == "screen" ? "Watch" : "Play";
                case FittingAction.Dry: return "Dry clothes";
                case FittingAction.Dishes: return "Clean a vessel";
                case FittingAction.Appliance: return kind == "water_cooler" ? "Drink" : "Prepare food or drink";
                case FittingAction.Store: return "Open storage";
                case FittingAction.Toilet: return "Use toilet";
                case FittingAction.Laundry: return "Wash clothes";
                case FittingAction.Wash: return kind == "sink" ? "Wash hands" : "Wash";
                case FittingAction.Workbench: case FittingAction.Craft: return "Craft";
                default: return kind == "altar" || kind == "plant" ? "Pause and reflect" : kind == "bed" || kind == "sofa" ? "Rest or sleep" : "Rest";
            }
        }

        public string Prompt(GameController gc) => _prompt;
        public Vector3 FocusPoint => transform.position;
        public bool HoldToInteract => false;
        public bool PrimaryHarvests => false;
        public void InteractHeld(GameController gc, float dt) { }

        public void Interact(GameController gc)
        {
            if (!isActiveAndEnabled || !gc.InSight(this, FocusPoint)) return;
            Use(gc, Kind, _key, FocusPoint);
        }

        internal static void Use(GameController gc, string kind, string key, Vector3 point)
        {
            // A bed or a sofa: a moment's rest or a night's sleep, as the player chooses.
            if (GameSession.TrySpotOn(kind, point.ToSim(), out SleepSpot spot))
            {
                gc.OpenSleep(spot);
                return;
            }
            OpResult result = gc.Session.UseFitting(kind, key, point.ToSim(), out var store);
            if (result.Message.Length > 0) gc.Toast(result.Message, result.Ok ? Severity.Success : Severity.Warning);
            if (!result.Ok) return;
            if (store != null)
            {
                gc.Player.TakeFrom(point, true);
                var origin = point.ToSim();
                gc.Ui.OpenContainer(store.Id, store.Label, () => gc.Player.TakeFrom(origin.ToUnity(), true));
                return;
            }
            gc.Player.Act(BodyAction.Reach, point);
            FittingAction action = GameSession.ActionFor(kind);
            if (action == FittingAction.Workbench || action == FittingAction.Craft) gc.Ui.OpenInventory(true);
        }
    }
}
