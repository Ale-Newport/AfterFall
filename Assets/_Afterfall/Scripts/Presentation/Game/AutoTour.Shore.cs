using System.Collections;
using Afterfall.Core;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>Hands at the water, at a fire and on the furniture, seen from beside the survivor, and the ways to a clear picture of it.</summary>
    public sealed partial class AutoTour
    {
        /// <summary>
        /// Hangs the side camera beside the survivor, <paramref name="far"/> away and <paramref name="ahead"/> in front of them: on
        /// the right, or wherever from there on it has room and sees what the hands are at. True when it does.
        /// </summary>
        private static bool Beside(GameController gc, Camera side, Vector3 hands, float far, float ahead, float up)
        {
            Transform body = gc.Player.Rig.transform;
            Vector3 middle = Vector3.Lerp(hands, body.position + Vector3.up * 0.85f, 0.45f);
            FindUprights(gc, body.position, far + 14f);
            foreach (float share in new[] { 1f, 0.75f, 0.55f })
                for (int way = 0; way < 6; way++)
                {
                    // Right, left, then rather from ahead, then rather from behind.
                    float front = way < 2 ? ahead : way < 4 ? far * 0.8f : -far * 0.5f;
                    Vector3 eye = body.position + body.right * ((way % 2 == 0 ? far : -far) * share) + body.forward * (front * share) + Vector3.up * up;
                    eye.y = Mathf.Max(eye.y, gc.GroundHeight(eye) + 0.35f);
                    if (Physics.CheckSphere(eye, 0.2f, ViewMask, QueryTriggerInteraction.Ignore) || AmongUprights(eye, 0.3f)) continue;
                    if (!Sees(eye, hands + Vector3.up * 0.12f) || !Sees(eye, middle)) continue;
                    Look(side, eye, middle);
                    return true;
                }
            Look(side, body.position + body.right * far + body.forward * ahead + Vector3.up * up, middle);
            return false;
        }

        /// <summary>
        /// A vessel filled at the lake and water drunk out of both hands, by a survivor who stood sideways to it: they go to the water
        /// itself, turn to it, and the hand is at its surface when it happens. Looking away from it, nothing is offered.
        /// </summary>
        private IEnumerator AtTheShore(GameController gc, Vector3 edge, Vector3 lake, string vessel)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            StandAndLook(gc, edge, edge + (edge - lake));
            yield return Seconds(0.5f);
            string away = gc.CurrentPrompt ?? "";
            StandAndLook(gc, edge, lake);
            yield return Seconds(0.5f);
            string toward = gc.CurrentPrompt ?? "";
            Check(toward.Contains("Drink from the lake") && !away.Contains("Drink from"), $"At the shore, looking at the lake offers \"{toward}\"; with the back to it {(away.Length == 0 ? "nothing" : "\"" + away + "\"")} is offered");

            Camera side = SideCamera(gc);
            side.fieldOfView = 40f;
            try
            {
                int slot = SlotOf(bag, vessel);
                s.Player.NextActionTime = 0;
                OpResult fill = gc.FillAtWater(slot);
                yield return UntilContact(gc, BodyAction.Dip);
                yield return null;
                bool there = HandInWater(gc, lake, out string where);
                string held = InHand(gc);
                Instruments(gc, false);
                Beside(gc, side, gc.Player.Rig.Hand.position, 2.1f, 0.7f, 0.95f);
                side.enabled = true;
                yield return Still("19b_a_bottle_filled_at_the_lake");
                side.enabled = false;
                Instruments(gc, true);
                yield return Until(() => gc.Player.Rig.Action == BodyAction.None, 4f);
                Check(fill.Ok && there && FluidRules.FluidOf(bag.GetSlot(slot)) == "water_untreated", $"Filled a {s.Content.Items.NameOf(vessel)} at the lake from the backpack, {held} in the hand: {where}{(fill.Ok ? "" : " (" + fill.Message + ")")}");

                float thirst = s.Player.Vitals.Thirst;
                s.Player.Vitals.Thirst = 50f;
                s.Player.NextActionTime = 0;
                OpResult drink = gc.DrinkAtWater();
                yield return Until(() => gc.Player.Rig.Action == BodyAction.Scoop && gc.Player.Rig.ActionProgress > 0.38f, 4f);
                there = HandInWater(gc, lake, out where);
                float before = s.Player.Vitals.Thirst;
                Instruments(gc, false);
                Beside(gc, side, gc.Player.Rig.Hand.position, 2.1f, 0.7f, 0.95f);
                side.enabled = true;
                yield return Still("19c_hands_cupped_in_the_lake");
                yield return UntilContact(gc, BodyAction.Scoop);
                yield return null;
                float toMouth = Vector3.Distance(gc.Player.Rig.Hand.position, gc.Player.Rig.HeadCentre);
                yield return Still("19d_drinking_from_both_hands");
                side.enabled = false;
                Instruments(gc, true);
                yield return Until(() => gc.Player.Rig.Action == BodyAction.None, 4f);
                Check(drink.Ok && there && before < 51f && s.Player.Vitals.Thirst > 60f && toMouth < 0.35f,
                    $"Drank from the lake out of both hands ({where}; nothing drunk before the water was at the mouth, {toMouth * 100f:0} cm from the head){(drink.Ok ? "" : ": " + drink.Message)}");
                s.Player.Vitals.Thirst = Mathf.Max(thirst, s.Player.Vitals.Thirst);
                s.Player.Vitals.Sickness = 0f;
            }
            finally
            {
                Instruments(gc, true);
                Object.Destroy(side.gameObject);
            }
        }

        /// <summary>The flame at the kindling of a campfire that is being lit: both hands inside its ring of stones, seen from the side.</summary>
        private IEnumerator HandsAtTheFire(GameController gc, Vector3 fire, string capture)
        {
            yield return UntilContact(gc, BodyAction.Kindle);
            yield return null;
            HumanoidRig rig = gc.Player.Rig;
            Vector3 right = rig.GripPoint(true) - fire, left = rig.GripPoint(false) - fire;
            float turned = Vector3.Angle(rig.transform.forward, Flat(fire - gc.Player.transform.position));
            Check(rig.Action == BodyAction.Kindle && Flat(right).magnitude < 0.5f && Flat(left).magnitude < 0.6f && right.y < 0.4f && left.y < 0.4f && turned < 40f,
                $"The flame is held to the kindling: the right hand {Flat(right).magnitude * 100f:0} cm from the middle of the fire and {right.y * 100f:0} cm up, the left {Flat(left).magnitude * 100f:0} cm and {left.y * 100f:0} cm, {turned:0}° turned from it");
            Camera side = SideCamera(gc);
            side.fieldOfView = 40f;
            Instruments(gc, false);
            Beside(gc, side, fire + Vector3.up * 0.15f, 2.2f, 0.5f, 0.9f);
            side.enabled = true;
            yield return Still(capture);
            Instruments(gc, true);
            Object.Destroy(side.gameObject);
        }

        /// <summary>Whether the right hand is over or in water, near its surface, and the survivor faces it.</summary>
        private static bool HandInWater(GameController gc, Vector3 lake, out string where)
        {
            WorldLayout layout = gc.Session.World.Layout;
            Vector3 hand = gc.Player.Rig.Hand.position;
            var at = hand.ToSim();
            bool over = WaterEdge.Under(layout, at.X, at.Z, 0f, out float level);
            float above = hand.y - level, turned = Vector3.Angle(gc.Player.Rig.transform.forward, Flat(lake - gc.Player.transform.position));
            where = over ? $"the hand {Mathf.Abs(above) * 100f:0} cm {(above < 0f ? "under" : "above")} the water, {turned:0}° turned from the lake" : "the hand over dry ground";
            return over && Mathf.Abs(above) < 0.3f && turned < 70f;
        }
    }
}
