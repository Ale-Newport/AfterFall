using System.Collections;
using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    public sealed partial class GameController
    {
        public bool Travelling { get; private set; }

        /// <summary>
        /// Reserve the arrival ground before consuming time. Simulate the wait and journey in bounded slices. Bodies cannot follow
        /// a clock that fast, so the infected break off the wait and are out of reach during the ride.
        /// </summary>
        public IEnumerator Travel(TransitStop from, TransitStop to)
        {
            if (Travelling || Teleporting || Player.Vehicle != null || Player.Flight.Active || Player.Climbing || IsDead) yield break;
            var check = Session.CheckBoarding(from, to, out double departs, out double due);
            if (!check.Ok) { Toast(check.Message, Severity.Warning); yield break; }
            Ui.CloseWindow();
            Travelling = true;
            Ui.ShowLoading($"{from.Mode} · Preparing {to.Name}…");
            try
            {
                float until = Time.realtimeSinceStartup + 120;
                while (!IsWorldReadyAt(to.Arrival.ToUnity()) && Time.realtimeSinceStartup < until)
                {
                    if (!StillWaiting()) yield break;
                    TerrainTiles.Prefetch(to.Arrival.ToUnity());
                    yield return null;
                }
                Vector3 p = to.Arrival.ToUnity();
                if (!IsWorldReadyAt(p) || !SafeGround.TryFind(this, p, p.y + 30, 3, out _))
                {
                    Toast("No safe arrival point. Service cancelled.", Severity.Warning);
                    yield break;
                }
                while (Session.Now < due && !IsDead)
                {
                    TerrainTiles.Prefetch(to.Arrival.ToUnity());
                    Session.Paused = false;
                    for (int i = 0; i < 6 && Session.Now < due && !IsDead; i++)
                    {
                        if (Session.Now >= departs) Aboard(true);
                        else if (!StillWaiting()) yield break;
                        Session.Update(System.Math.Min(.25, due - Session.Now));
                    }
                    Session.Paused = true;
                    Ui.ShowLoading($"{from.Mode} to {to.Name} · {Session.World.Clock.FormatTime()}");
                    yield return null;
                }
                if (IsDead) yield break;
                p = to.Arrival.ToUnity();
                if (!IsWorldReadyAt(p) || !SafeGround.TryFind(this, p, p.y + 30, 3, out var spot))
                {
                    Toast("Arrival blocked. Returned to the departure point.", Severity.Warning);
                    yield break;
                }
                Player.Teleport(spot);
                Vector3 face = to.Position.ToUnity() - spot;
                CameraRig.Look(Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg, 12);
                Session.ReportPlayerTransform(spot.ToSim(), Session.Player.Yaw, new PlayerActivity());
                Toast($"Arrived at {to.Name} · {to.Mode}", Severity.Info);
            }
            finally
            {
                Aboard(false);
                Travelling = false;
                Ui.HideLoading();
                Session.Paused = false;
            }
        }

        /// <summary>False, and says why, once the infected have caught up with the survivor at the stop.</summary>
        private bool StillWaiting()
        {
            OpResult wait = Session.CanWaitHere();
            if (!wait.Ok) Toast(wait.Message, Severity.Danger);
            return wait.Ok;
        }

        /// <summary>The survivor stays at the stop in the simulation until they arrive, but nothing there can see or reach a passenger.</summary>
        private void Aboard(bool riding) =>
            Session.ReportPlayerTransform(Session.Player.Position, Session.Player.Yaw, new PlayerActivity { Flying = riding });
    }
}
