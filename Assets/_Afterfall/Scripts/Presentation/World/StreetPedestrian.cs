using Afterfall.Domain.Events;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>The interaction target moves with the walker until the colony takes over.</summary>
    public sealed class StreetPedestrian : MonoBehaviour, IInteractable
    {
        private StreetTraffic.District _area;
        public bool PrimaryHarvests => false;
        public bool HoldToInteract => false;
        public Vector3 FocusPoint => transform.position + Vector3.up * 1.4f;
        public void InteractHeld(GameController gc, float dt) { }

        internal void Initialize(StreetTraffic.District area)
        {
            _area = area;
            gameObject.layer = Layers.Interactable;
            var hit = gameObject.AddComponent<BoxCollider>();
            hit.isTrigger = true;
            hit.center = Vector3.up * .9f;
            hit.size = new Vector3(.8f, 1.8f, .8f);
        }

        /// <summary>Nobody to talk to any more: the walker has left the street, or does not listen.</summary>
        internal bool Gone(GameController gc) => !gc.Session.Traffic.CanMeet(_area) && gc.Session.Traffic.AfraidLine(_area) == null;

        public string Prompt(GameController gc) => gc.Session.Traffic.CanMeet(_area)
            ? ColonistView.Invitation(gc, _area.Name, gc.Session.Colony.TermsOf(_area))
            : gc.Session.Traffic.AfraidLine(_area) != null ? ColonistView.Frightened(_area.Name) : null;

        public void Interact(GameController gc)
        {
            var result = gc.Session.RecruitPedestrian(_area);
            if (result.Ok) gameObject.SetActive(false);
            gc.Toast(result.Message, result.Ok ? Severity.Success : Severity.Warning);
        }
    }
}
