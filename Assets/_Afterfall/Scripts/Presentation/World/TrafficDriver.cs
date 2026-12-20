using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>Aim at an approaching car to signal its driver, then use the stopped car at arm's reach.</summary>
    public sealed class TrafficDriver : MonoBehaviour, IInteractable
    {
        internal StreetTraffic.Car Car;
        public bool PrimaryHarvests => false;
        public bool HoldToInteract => false;
        public Vector3 FocusPoint => transform.position + Vector3.up;
        public void InteractHeld(GameController gc, float dt) { }
        public void Interact(GameController gc) => gc.MeetDriver(this);

        internal bool Ready(GameController gc) =>
            Car.Speed <= .1f && (gc.Player.transform.position - transform.position).sqrMagnitude <= 4.5f * 4.5f;

        public string Prompt(GameController gc)
        {
            if (Afterfall.Core.Vec3.DistanceXZ(Car.Vehicle.Position, NorthbridgeJunction.Centre) < 14)
                return "Wait for the driver to clear the crossing";
            if (Ready(gc)) return "[E] Take the wheel";
            if (Car.HailedUntil > gc.Session.Now)
                return Car.Speed > .1f ? "Driver stopping" : "Move closer to take the wheel";
            return "[E] Signal the driver to stop";
        }
    }
}
