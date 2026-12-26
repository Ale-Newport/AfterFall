using Afterfall.Domain.Content;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The body of a tree, fallen trunk or boulder of the woodland near the survivor: only colliders, <see cref="Woods"/> draws it.
    /// Working on it makes it a resource node, which then has a view of its own.
    /// </summary>
    public sealed class GrowthView : MonoBehaviour, IInteractable
    {
        public ResourceNodeDefinition Def;
        public float X, Z;
        public int Slot;

        public bool HoldToInteract => false;
        public bool PrimaryHarvests => true;
        public Vector3 FocusPoint => transform.position + Vector3.up;

        public string Prompt(GameController gc) =>
            $"[E / LMB] {Def.Verb} {Def.Name}" + (Def.RequiredTool != ToolType.None ? $"  — needs {HarvestRules.ToolName(Def.RequiredTool)}" : "");

        public void Interact(GameController gc) => gc.HarvestGrowth(this);

        public void InteractHeld(GameController gc, float dt) { }
    }
}
