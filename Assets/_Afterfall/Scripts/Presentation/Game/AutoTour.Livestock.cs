using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Animals;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The scripted tour's livestock scene, after the raised bed: one of Dawson's sheep grazing by the farm is clipped to a
    /// leash and follows the survivor on the NavMesh. Brought to the settlement (a tour shortcut for the walk home) and let go
    /// by the crate, it is kept there: a feed bag and a water dish are set down, the dish filled from bottles of water, and the
    /// sheep eats and drinks from them when hungry and thirsty. The colonist is glad of an animal to look after; a bow tie
    /// makes the sheep a prize, and electric shears take its fleece off as wool.
    /// </summary>
    public sealed partial class AutoTour
    {
        private IEnumerator LivestockScene(GameController gc, Settlement town)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            RemoveZombies(gc);
            string[] handed = { "leash", "animal_feed_bag", "water_dish", "water_bottle", "empty_bottle", "animal_bowtie", "sheep_electric_shears", "wool" };
            Dictionary<string, int> had = handed.ToDictionary(id => id, id => bag.Count(id));
            List<ItemAmount> left = MakeRoom(s, bag, town.Crate.Storage, 6f);
            SkipTo(gc, 10.0); // by day, to see the sheep

            // A sheep of the flock grazing by the farm.
            AnimalState sheep = s.World.Animals.Values.Where(a => !a.Kept && !a.Led).OrderBy(a => a.Id.Value).FirstOrDefault();
            Check(sheep != null, $"Sheep graze out in the world ({s.World.Animals.Count} of them)");
            if (sheep != null)
            {
                Vector3 field = sheep.Position.ToUnity();
                // Away from the farm's buildings is open pasture: the camera stands out there and looks back at the flock.
                PoiInfo farm = s.World.Layout.PoiAt(sheep.Position.X, sheep.Position.Z);
                Vector3 outward = farm != null ? field - farm.Center.ToUnity() : Vector3.forward;
                outward.y = 0f;
                outward = outward.sqrMagnitude > 0.01f ? outward.normalized : Vector3.forward;
                StandAndLook(gc, FreeSpotNear(gc, field + outward * 5f + Vector3.Cross(Vector3.up, outward) * 2f, 0f), field);
                yield return Seconds(2f);
                AnimalView view = gc.Sync.AnimalViewOf(sheep.Id);
                Check(view != null && view.OnNavMesh, $"{sheep.Name} the sheep grazes at {s.World.Layout.PoiAt(sheep.Position.X, sheep.Position.Z)?.Name ?? "the farm"} on the NavMesh, " +
                                                    $"its fleece {sheep.Fleece * 100f:0} % grown: \"{(view != null ? view.Prompt(gc) : "")}\"");
                if (view != null) AimAt(gc, view.FocusPoint);
                yield return Seconds(0.6f);
                yield return Capture("21m_sheep_grazing_by_the_farm");

                // Clipped to a leash, it follows the survivor.
                Grant(bag, "leash", 1);
                StandAt(gc, FreeSpotNear(gc, sheep.Position.ToUnity(), 1.4f), sheep.Position.ToUnity());
                OpResult led = s.LeadAnimal(sheep.Id);
                Check(led.Ok && sheep.Led && bag.Count("leash") == had["leash"], $"Clipped a leash to {sheep.Name}'s collar: {led.Message}");
                Vector3 start = gc.Player.transform.position;
                // The walk goes the way nearest the open pasture that is clear for it and for the camera behind the survivor.
                Vector3 away = FreeSpotNear(gc, start + ClearWay(gc, start, outward, 16f) * 10f, 0f);
                for (int i = 1; i <= 10; i++)
                {
                    StandAndLook(gc, Vector3.Lerp(start, away, i / 10f), away + (away - start));
                    yield return Seconds(0.35f);
                }
                float wait = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - wait < P(4f) && Vector3.Distance(gc.Player.transform.position, sheep.Position.ToUnity()) > 3.5f) yield return null;
                float behind = Vector3.Distance(gc.Player.transform.position, sheep.Position.ToUnity());
                Check(sheep.Led && behind < 4f && sheep.Activity == AnimalActivity.Following,
                    $"Walked off with {sheep.Name} on the lead: it follows {behind:0.0} m behind ({sheep.Activity})");
                // Turned round where they stand, the survivor faces the sheep on the end of the leash.
                view = gc.Sync.AnimalViewOf(sheep.Id);
                // The camera turns first, then aims down at the sheep, so it shows over the survivor and not behind them.
                StandAndLook(gc, gc.Player.transform.position, sheep.Position.ToUnity());
                yield return Seconds(0.3f);
                if (view != null) AimAt(gc, view.FocusPoint);
                yield return Seconds(0.4f);
                yield return Capture("21m_sheep_on_the_lead");

                // Tour shortcut: the survivor and the sheep on its lead are brought to open ground by the settlement's crate.
                OpenGround(gc, town.Crate.Position.ToUnity(), out Vector3 open, out Vector3 forward);
                Vector3 side = Vector3.Cross(Vector3.up, forward);
                Vector3 pen = Ground(gc, open - forward * 4f);
                sheep.Position = sheep.MoveTarget = (pen + side * 1.5f).ToSim();
                StandAt(gc, pen, pen + side * 1.5f); // at once, or the lead would slip over the distance
                yield return Seconds(1.5f);
                bool keepable = LivestockRules.AtSettlement(s.World, sheep.Position);
                OpResult home = s.LetAnimalGo(sheep.Id);
                Check(home.Ok && sheep.Kept && !sheep.Led && bag.Count("leash") == had["leash"] + 1,
                    $"Let {sheep.Name} off the lead by the settlement's crate ({Vector3.Distance(pen, town.Crate.Position.ToUnity()):0} m away, at the settlement: {keepable}): {home.Message}");

                // A feed bag and a water dish set down by the pen, the dish filled from bottles of water.
                float face = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
                Grant(bag, "animal_feed_bag", 1);
                Grant(bag, "water_dish", 1);
                Grant(bag, "water_bottle", 2);
                Vector3 feedSpot = Ground(gc, pen - side * 2f - forward * 1.5f), dishSpot = Ground(gc, pen - side * 2f + forward * 1f);
                OpResult fed = gc.Build.FromItemAt(s.Content.Building(LivestockRules.Feeder), SlotOf(bag, "animal_feed_bag"), feedSpot, face, out Structure feeder);
                OpResult dished = gc.Build.FromItemAt(s.Content.Building(LivestockRules.WaterDish), SlotOf(bag, "water_dish"), dishSpot, face, out Structure dish);
                Check(fed.Ok && dished.Ok && feeder != null && dish != null && LivestockRules.Left(s.Content, feeder) == 12,
                    $"Set down a feed bag (12 feeds) and a water dish by the pen{(fed.Ok ? "" : " (" + fed.Message + ")")}{(dished.Ok ? "" : " (" + dished.Message + ")")}");
                if (feeder != null && dish != null)
                {
                    yield return Seconds(0.6f);
                    StandAt(gc, FreeSpotNear(gc, dish.Position.ToUnity(), 1.1f), dish.Position.ToUnity());
                    yield return Seconds(0.3f);
                    StructureView dishView = gc.Sync.StructureViewOf(dish.Id);
                    OpResult pour = gc.FillWaterDish(dishView);
                    yield return UntilContact(gc, BodyAction.Pour);
                    yield return Capture("21m_water_into_the_dish");
                    yield return Until(() => LivestockRules.Left(s.Content, dish) >= LivestockRules.BottleMl, 6f);
                    yield return Seconds(1f);
                    Check(gc.Player.Rig.Action == BodyAction.None, $"The bottle was tipped over the dish and put away ({gc.Player.Rig.Action})");
                    OpResult second = s.FillWaterDish(dish.Id);
                    string dishPrompt = dishView != null ? dishView.Prompt(gc) : "";
                    int water = LivestockRules.Left(s.Content, dish);
                    Check(pour.Ok && second.Ok && water == 2 * LivestockRules.BottleMl && bag.Count("empty_bottle") >= had["empty_bottle"] + 2,
                        $"Poured two bottles of water into the dish ({water} ml): \"{dishPrompt}\"");

                    // Hungry, then thirsty (a tour shortcut for half a day kept), the sheep walks to the bag and to the dish.
                    sheep.Fed = 0.3f;
                    sheep.Until = 0.0;
                    bool captured = false;
                    // Timed by the game clock, which falls behind the real one when frames are slow.
                    double began = s.World.Clock.ElapsedSeconds;
                    wait = Time.realtimeSinceStartup;
                    while (s.World.Clock.ElapsedSeconds - began < 40.0 && Time.realtimeSinceStartup - wait < P(90f) && sheep.Fed < 0.95f)
                    {
                        if (!captured && sheep.Activity == AnimalActivity.Eating && sheep.Until > 0.0)
                        {
                            captured = true;
                            yield return Seconds(1.2f);
                            // Side-on to the sheep and the bag, from the open side, so both are in the picture.
                            Vector3 at = feeder.Position.ToUnity(), eating = sheep.Position.ToUnity(), mid = (at + eating) * 0.5f;
                            Vector3 across = Vector3.Cross(Vector3.up, eating - at);
                            across.y = 0f;
                            across = across.sqrMagnitude > 0.01f ? across.normalized : forward;
                            if (Vector3.Dot(across, forward) < 0f) across = -across;
                            StandAndLook(gc, FreeSpotNear(gc, mid + across * 3.4f, 0f), mid);
                            yield return Seconds(0.3f);
                            AimAt(gc, mid + Vector3.up * 0.3f);
                            yield return Seconds(0.4f);
                            yield return Capture("21m_sheep_at_the_feed_bag");
                        }
                        yield return null;
                    }
                    Check(sheep.Fed >= 0.95f && LivestockRules.Left(s.Content, feeder) == 11, $"Hungry, {sheep.Name} ate from the feed bag ({LivestockRules.Left(s.Content, feeder)} feeds left)");
                    sheep.Watered = 0.3f;
                    sheep.Until = 0.0;
                    began = s.World.Clock.ElapsedSeconds;
                    wait = Time.realtimeSinceStartup;
                    while (s.World.Clock.ElapsedSeconds - began < 40.0 && Time.realtimeSinceStartup - wait < P(90f) && sheep.Watered < 0.95f) yield return null;
                    Check(sheep.Watered >= 0.95f && LivestockRules.Left(s.Content, dish) == water - LivestockRules.DrinkMl,
                        $"Thirsty, {sheep.Name} drank from the water dish ({LivestockRules.Left(s.Content, dish)} ml left)");
                }

                // A sheep kept at the settlement cheers the colonist; in a bow tie it is a prize.
                string animals = ComfortStats.KindOf(LivestockRules.Comforts.Animals).Reason;
                string prize = ComfortStats.KindOf(LivestockRules.Comforts.PrizeAnimal).Reason;
                yield return Until(() => town.Mara.MoraleReasons.Any(m => m.Reason == animals), (float)ColonySystem.MoraleInterval * 6f);
                Check(town.Mara.MoraleReasons.Any(m => m.Reason == animals), $"{town.Mara.Name} is glad of {animals} at the settlement");
                Grant(bag, "animal_bowtie", 1);
                Vector3 now = sheep.Position.ToUnity();
                StandAt(gc, FreeSpotNear(gc, now, 1.3f), now);
                OpResult tie = gc.TieBowTie(SlotOf(bag, "animal_bowtie"));
                yield return Until(() => sheep.BowTie.Length > 0 && town.Mara.MoraleReasons.Any(m => m.Reason == prize), 8f);
                Check(tie.Ok && sheep.BowTie == "animal_bowtie" && town.Mara.MoraleReasons.Any(m => m.Reason == prize),
                    $"Tied a bow tie on {sheep.Name}: {town.Mara.Name} is proud of {prize} ({tie.Message})");
                // Stood still facing the camera out on the open ground (a tour shortcut), the bow tie under its chin.
                now = sheep.Position.ToUnity();
                Vector3 cam = FreeSpotNear(gc, now + forward * 3.2f + side * 1.2f, 0f);
                Pose(gc, sheep, cam - now);
                StandAndLook(gc, cam, now);
                yield return SheepPortrait(gc, sheep, false, "21m_prize_sheep_in_a_bow_tie");

                // Electric shears take the fleece off as wool, at the sheep's side.
                sheep.Fleece = 1f; // tour shortcut: a full fleece, grown over three days kept
                Grant(bag, "sheep_electric_shears", 1);
                now = sheep.Position.ToUnity();
                StandAt(gc, FreeSpotNear(gc, now, 1.2f), now);
                yield return Seconds(0.3f);
                view = gc.Sync.AnimalViewOf(sheep.Id);
                string prompt = view != null ? view.Prompt(gc) : "";
                int wool = bag.Count("wool");
                OpResult shear = gc.ShearAnimal(view);
                yield return Until(() => bag.Count("wool") > wool, 6f);
                int got = bag.Count("wool") - wool;
                Check(shear.Ok && got == 5 && sheep.Fleece < 0.01f && LightRules.Spent(bag.GetSlot(SlotOf(bag, "sheep_electric_shears"))) > 0f,
                    $"Sheared {sheep.Name} with the electric shears: {got} wool, a tenth of the batteries spent (\"{prompt}\"{(shear.Ok ? "" : ", " + shear.Message)})");
                // Side on to the camera so the legs show against the shorn body.
                now = sheep.Position.ToUnity();
                cam = FreeSpotNear(gc, now + forward * 3.2f - side * 1.2f, 0f);
                Pose(gc, sheep, Vector3.Cross(Vector3.up, cam - now));
                StandAndLook(gc, cam, now);
                yield return SheepPortrait(gc, sheep, true, "21m_sheep_shorn_for_wool");

                // The bow tie comes off again; the sheep stays at the settlement, the bag and the dish are packed up.
                StandAt(gc, FreeSpotNear(gc, sheep.Position.ToUnity(), 1.2f), sheep.Position.ToUnity());
                OpResult untie = s.UndressAnimal(sheep.Id);
                bool packed = feeder == null || !s.World.Structures.ContainsKey(feeder.Id) || s.Construction.PackUp(feeder, bag).Ok;
                packed &= dish == null || s.Construction.PackUp(dish, bag).Ok;
                Check(untie.Ok && packed && sheep.BowTie.Length == 0, $"Untied the bow tie and packed up the feed bag and the dish ({untie.Message})");
            }

            // What the scene handed out is taken back; what was set aside comes out of the crate.
            foreach (string id in handed)
                if (bag.Count(id) > had[id]) bag.TryRemove(id, bag.Count(id) - had[id]);
            foreach (ItemAmount a in left) InventoryTransfers.TryTransfer(town.Crate.Storage, bag, a.ItemId, a.Quantity);
        }

        /// <summary>
        /// The direction nearest <paramref name="prefer"/> along which <paramref name="length"/> metres from
        /// <paramref name="from"/> are clear of trees, props, buildings and cars on ground of about the same height.
        /// </summary>
        private static Vector3 ClearWay(GameController gc, Vector3 from, Vector3 prefer, float length)
        {
            int blockers = Layers.Mask(Layers.Resource, Layers.Prop, Layers.Structure, Layers.Vehicle);
            float start = Mathf.Atan2(prefer.z, prefer.x);
            for (int i = 0; i < 16; i++)
            {
                // 0, +1, -1, +2, -2 … steps of 22.5 degrees away from the preferred way.
                int step = (i + 1) / 2 * (i % 2 == 0 ? -1 : 1);
                float a = start + step * Mathf.PI / 8f;
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                if (Physics.SphereCast(from + Vector3.up * 1.2f, 1.2f, d, out _, length, blockers, QueryTriggerInteraction.Ignore)) continue;
                if (Mathf.Abs(gc.GroundHeight(from + d * length) - from.y) > 2.5f) continue;
                return d;
            }
            return prefer;
        }

        // The player camera can still be turning away from the feed bag. Frame the animal where it actually stands.
        private IEnumerator SheepPortrait(GameController gc, AnimalState sheep, bool shorn, string capture)
        {
            yield return Seconds(0.6f);
            AnimalView animal = gc.Sync.AnimalViewOf(sheep.Id);
            Check(animal != null, $"The sheep is in view for {capture}");
            if (animal == null) yield break;
            Transform body = animal.transform;
            Vector3 angle = shorn ? body.right + 0.35f * body.forward : body.forward + 0.55f * body.right;
            Camera side = SideCamera(gc);
            Vector3 at = body.position + Vector3.up * 0.54f + body.forward * 0.08f;
            Look(side, at + angle.normalized * 2.15f + Vector3.up * 0.32f, at);
            Instruments(gc, false);
            side.enabled = true;
            yield return Still(capture);
            Instruments(gc, true);
            Object.Destroy(side.gameObject);
        }

        /// <summary>Stands <paramref name="sheep"/> still a while, facing <paramref name="facing"/> (a tour shortcut for a picture).</summary>
        private static void Pose(GameController gc, AnimalState sheep, Vector3 facing)
        {
            facing.y = 0f;
            if (facing.sqrMagnitude < 0.01f) return;
            sheep.Until = gc.Session.World.Clock.ElapsedSeconds + 30.0;
            sheep.MoveTarget = sheep.Position;
            sheep.Yaw = Quaternion.LookRotation(facing).eulerAngles.y;
            AnimalView view = gc.Sync.AnimalViewOf(sheep.Id);
            if (view == null) return;
            if (view.OnNavMesh)
            {
                view.Agent.ResetPath();
                view.Agent.isStopped = true;
            }
            view.transform.rotation = Quaternion.Euler(0f, sheep.Yaw, 0f);
        }

        /// <summary>
        /// Stands the survivor at <paramref name="at"/> looking at <paramref name="look"/>, and puts their simulated position
        /// there at once, so a command in the same frame (one made within reach) finds them there.
        /// </summary>
        private static void StandAt(GameController gc, Vector3 at, Vector3 look)
        {
            StandAndLook(gc, at, look);
            gc.Session.Player.Position = gc.Player.transform.position.ToSim();
        }
    }
}
