using System.Collections;
using Afterfall.Core;
using Afterfall.Domain.Events;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    // Livestock: shearing is done crouched at the sheep, both hands at the fleece; the wool comes off at the contact moment.
    public sealed partial class GameController
    {
        private bool _shearPending;

        /// <summary>
        /// Shears the animal <paramref name="view"/> shows: the survivor crouches at its side (<see cref="BodyAction.Harvest"/>) and
        /// <see cref="Services.GameSession.ShearAnimal"/> happens at the contact moment. A shearing that cannot happen says why at
        /// once, without the motion.
        /// </summary>
        public OpResult ShearAnimal(AnimalView view)
        {
            if (view == null) return OpResult.Fail("missing", "There is no animal there.");
            if (Busy() || _shearPending) return OpResult.Fail("busy", "");
            string problem = Session.ShearProblem(view.Id);
            if (problem.Length > 0) return OpResult.Fail("shear", problem);
            float contact = Player.ActWith(ItemIn(Afterfall.Domain.Animals.LivestockRules.FindShears(new[] { Session.Player.Inventory }, out _).Slot), BodyAction.Harvest, view.transform.position + Vector3.up * 0.55f);
            StartCoroutine(ShearAt(view.Id, contact));
            return OpResult.Success("");
        }

        private IEnumerator ShearAt(EntityId id, float delay)
        {
            _shearPending = true;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            _shearPending = false;
            OpResult r = Session.ShearAnimal(id);
            Toast(r.Message, r.Ok ? Severity.Success : Severity.Warning);
        }

        /// <summary>
        /// Ties the bow tie in <paramref name="slot"/> on the nearest animal within reach: the survivor reaches to its neck and
        /// <see cref="Services.GameSession.DressAnimal"/> happens at the contact moment.
        /// </summary>
        public OpResult TieBowTie(int slot)
        {
            if (Busy() || _shearPending) return OpResult.Fail("busy", "");
            Afterfall.Domain.Animals.AnimalState a = Session.NearestAnimal(Afterfall.Domain.Animals.LivestockRules.Reach);
            if (a == null) return OpResult.Fail("no_animal", "Walk up to an animal kept at the settlement to tie it on.");
            if (!a.Kept && !a.Led) return OpResult.Fail("stray", $"{a.Name} shies away: lead {a.Name} home first.");
            AnimalView v = Sync.AnimalViewOf(a.Id);
            float contact = v != null ? Player.ActWith(ItemIn(slot), BodyAction.Reach, v.CollarPoint) : 0f;
            StartCoroutine(TieAt(a.Id, slot, Session.Player.Inventory.GetSlot(slot).ItemId, contact));
            return OpResult.Success("");
        }

        private IEnumerator TieAt(EntityId id, int slot, string itemId, float delay)
        {
            _shearPending = true;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            _shearPending = false;
            OpResult r = Session.Player.Inventory.GetSlot(slot).ItemId != itemId ? OpResult.Fail("moved", "It is no longer in that slot.") : Session.DressAnimal(id, slot);
            Toast(r.Message, r.Ok ? Severity.Success : Severity.Warning);
        }

        /// <summary>
        /// Pours water the survivor carries into the water dish <paramref name="dish"/> shows: the survivor tips the vessel over it
        /// (<see cref="BodyAction.Pour"/>) and <see cref="Services.GameSession.FillWaterDish"/> happens at the contact moment.
        /// </summary>
        public OpResult FillWaterDish(StructureView dish)
        {
            if (dish == null) return OpResult.Fail("missing", "There is no dish there.");
            if (Busy()) return OpResult.Fail("busy", "");
            string problem = Session.DishProblem(dish.Id);
            if (problem.Length > 0) return OpResult.Fail("pour", problem);
            Session.World.Structures.TryGetValue(dish.Id, out Afterfall.Domain.Construction.Structure s);
            Afterfall.Domain.Animals.LivestockRules.FindWater(Session.Content, s, Session.Player.Inventory, out int vessel, out _);
            float contact = Player.ActWith(ItemIn(vessel), BodyAction.Pour, dish.transform.position + Vector3.up * 0.1f);
            StartCoroutine(PourAt(dish.Id, contact));
            return OpResult.Success("");
        }

        private IEnumerator PourAt(EntityId dish, float delay)
        {
            _shearPending = true;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            _shearPending = false;
            OpResult r = Session.FillWaterDish(dish);
            Toast(r.Message, r.Ok ? Severity.Info : Severity.Warning);
        }
    }
}
