using Afterfall.Core;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>A grave, with or without a marker, or the ashes of a pyre.</summary>
    internal sealed class GraveView : MonoBehaviour, IInteractable
    {
        internal GraveState Grave;
        internal GraveKind Shown;

        public bool HoldToInteract => false;
        public bool PrimaryHarvests => false;
        public Vector3 FocusPoint => transform.position + Vector3.up * 0.2f;

        internal static GraveView Create(Transform parent, GraveState g)
        {
            var go = new GameObject(g.Kind == GraveKind.Ashes ? "Ashes" : "Grave") { layer = Layers.Prop };
            go.transform.SetParent(parent, false);
            Vector3 at = g.Position.ToUnity(), up = Vector3.up;
            // It was made at the height of a body's feet; the ground under its middle may be another.
            if (Physics.Raycast(at + Vector3.up * 1.2f, Vector3.down, out RaycastHit hit, 3f, Layers.SolidMask, QueryTriggerInteraction.Ignore))
            {
                at = hit.point;
                up = hit.normal;
            }
            go.transform.SetPositionAndRotation(at, Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, g.Yaw, 0f));
            var view = go.AddComponent<GraveView>();
            view.Grave = g;
            view.Shown = g.Kind;
            if (g.Kind == GraveKind.Ashes)
            {
                Shapes.Mesh(go.transform, "Ash", MeshFactory.Ashes(), MaterialLibrary.Surface(Art.Surface.Soil, Color.white, null, null, true), Vector3.zero, null, false);
                return view;
            }
            Shapes.Mesh(go.transform, "Mound", MeshFactory.GraveMound(), MaterialLibrary.Surface(Art.Surface.Soil, Color.white, null, null, true), Vector3.zero);
            if (g.Kind == GraveKind.Marked) Shapes.Mesh(go.transform, "Marker", MeshFactory.GraveMarker(), MaterialLibrary.Surface(Art.Surface.Wood, Color.white, null, null, true), Vector3.zero);
            var reach = new GameObject("Reach") { layer = Layers.Interactable };
            reach.transform.SetParent(go.transform, false);
            var box = reach.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, 0.25f, 0f);
            box.size = new Vector3(1.1f, 0.6f, 2.2f);
            return view;
        }

        public string Prompt(GameController gc) => Grave.Kind == GraveKind.Marked ? "A grave" :
            $"A grave · [E] Put up a marker ({CorpseRules.MarkerPlanks} plank, {CorpseRules.MarkerNails} nails)";

        public void Interact(GameController gc)
        {
            if (Grave.Kind != GraveKind.Mound) return;
            // The hammering only starts when there is something to put up.
            Inventory bag = gc.Session.Player.Inventory;
            if (bag.Available(DismantleRules.PlankItem) >= CorpseRules.MarkerPlanks && bag.Available(DismantleRules.NailItem) >= CorpseRules.MarkerNails)
                gc.Player.Act(BodyAction.Hammer, transform.TransformPoint(new Vector3(0f, 0.6f, 1.1f)));
            OpResult r = gc.Session.MarkGrave(Grave.Position);
            gc.Toast(r.Message, r.Ok ? Severity.Success : Severity.Warning);
            if (r.Ok) gc.Audio.PlayAt("build", transform.position, 0.8f, 0.2f);
        }

        public void InteractHeld(GameController gc, float dt) { }
    }
}
