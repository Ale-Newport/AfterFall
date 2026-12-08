using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The scripted tour's furniture scene: an armchair, a round table, a kitchen chair and a potted fern set down from
    /// the backpack near the settlement's crate, each standing at its real size; the solid ones are walked round; the
    /// colonist counts somewhere to sit, a table and something green among the reasons for her morale; and the fern is
    /// packed up whole again.
    /// </summary>
    public sealed partial class AutoTour
    {
        private IEnumerator FurnitureScene(GameController gc, Settlement town)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            RemoveZombies(gc);
            OpenGround(gc, town.Crate.Position.ToUnity(), out Vector3 open, out Vector3 forward);
            Vector3 side = Vector3.Cross(Vector3.up, forward);
            // The ground just behind the open spot is clear too, and a few steps nearer the settlement.
            Vector3 spot = Ground(gc, open - forward * 3f);
            // The survivor stands a few steps out, facing back towards the settlement, the pieces between.
            Vector3 stand = spot + forward * 3.5f;
            StandAndLook(gc, stand, spot);
            yield return Seconds(0.5f);
            float face = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            var pieces = new (string Id, Vector3 At, float Yaw)[]
            {
                ("armchair", spot - side * 1.6f - forward * 0.3f, face),
                ("round_table", spot, 0f),
                ("kitchen_chair", spot + side * 1.1f, face - 90f),
                ("potted_fern", spot + side * 2.0f - forward * 0.7f, 0f),
            };
            var placed = new List<Structure>();
            var problems = new List<string>();
            foreach (var p in pieces)
            {
                Grant(bag, p.Id, 1);
                OpResult r = gc.Build.FromItemAt(s.Content.Building(FurnitureRules.Placed), SlotOf(bag, p.Id), Ground(gc, p.At), p.Yaw, out Structure st);
                if (r.Ok && st != null) placed.Add(st);
                else problems.Add($"{p.Id}: {r.Message}");
                yield return Seconds(0.3f);
            }
            float far = placed.Count > 0 ? placed.Max(p => Vec3.DistanceXZ(p.Position, town.Crate.Position)) : 0f;
            Check(placed.Count == pieces.Length && placed.All(p => p.SourceItem != null && bag.Count(p.SourceItem) == 0),
                $"Set down an armchair, a round table, a kitchen chair and a potted fern from the backpack, up to {far:0} m from the settlement's crate" +
                (problems.Count > 0 ? " (" + string.Join("; ", problems) + ")" : ""));

            // Each stands at its own size, and the solid ones are something to walk round.
            int solid = 0, walls = 0;
            foreach (Structure st in placed)
            {
                StructureView view = gc.Sync.StructureViewOf(st.Id);
                FurnitureStats f = FurnitureRules.StatsOf(s.Content, st);
                if (view == null || f == null) continue;
                Renderer model = view.GetComponentsInChildren<MeshRenderer>().FirstOrDefault(m => m.name == "Furniture");
                bool sized = model != null && Mathf.Abs(model.bounds.size.y - f.Height) < 0.15f;
                bool collides = view.GetComponentsInChildren<BoxCollider>().Any(b => !b.isTrigger);
                if (FurnitureRules.Solid(f))
                {
                    solid++;
                    if (sized && collides) walls++;
                }
                else if (sized) walls++;
            }
            StandAndLook(gc, spot + forward * 4.2f + side * 1.5f + Vector3.up * 0.3f, spot + Vector3.up * 0.5f);
            gc.CameraRig.Look(face + 180f - 15f, 16f);
            yield return Seconds(0.8f);
            yield return Capture("20y_furniture_at_the_settlement");
            Check(walls == placed.Count && placed.Count > 0,
                $"Each piece stands at its own size, the {solid} solid ones walked round ({walls} of {placed.Count} as they should be)");

            // The settlement is more of a home: a seat, a table and something green, each counted once.
            float start = Time.realtimeSinceStartup;
            string[] kinds = { "seating", "tables", "plants" };
            string[] reasons = kinds.Select(k => ComfortStats.KindOf(k).Reason).ToArray();
            while (Time.realtimeSinceStartup - start < P(4f) && !reasons.All(r => town.Mara.MoraleReasons.Any(m => m.Reason == r))) yield return null;
            Check(reasons.All(r => town.Mara.MoraleReasons.Any(m => m.Reason == r)),
                $"The furniture cheers {town.Mara.Name}: {string.Join(", ", town.Mara.MoraleReasons.Where(m => reasons.Contains(m.Reason)).Select(m => $"{m.Reason} {m.Points:+0;-0}"))}");

            // The fern packs up whole and goes back into the backpack.
            Structure fern = placed.FirstOrDefault(p => p.SourceItem == "potted_fern");
            OpResult packed = fern != null ? s.Construction.PackUp(fern, bag) : OpResult.Fail("missing", "the fern was never set down");
            yield return Seconds(0.3f);
            Check(packed.Ok && bag.Count("potted_fern") == 1 && !s.World.Structures.ContainsKey(fern.Id),
                $"Packed the potted fern up again: {packed.Message}");
            foreach (Structure st in placed)
                if (s.World.Structures.ContainsKey(st.Id)) s.Construction.PackUp(st, bag);
            foreach (var p in pieces) bag.TryRemove(p.Id, bag.Count(p.Id));
        }
    }
}
