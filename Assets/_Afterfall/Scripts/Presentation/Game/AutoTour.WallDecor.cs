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
    /// The scripted tour's wall scene: a wooden wall is built a few steps from the settlement's crate; a seascape, an oval
    /// mirror and a mounted stag skull are hung on it by aiming at it, as the build ghost does, each flush on its face at
    /// the height it was aimed; one aimed at open air is refused; the colonist counts the pictures on the walls; and the
    /// painting is taken down whole again.
    /// </summary>
    public sealed partial class AutoTour
    {
        private IEnumerator WallDecorScene(GameController gc, Settlement town)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            RemoveZombies(gc);
            Structure foundation = null, wall = null;
            yield return Construct(gc, "foundation", town.Crate.Position.ToUnity() + new Vector3(-4f, 0f, -7f), x => foundation = x, 0f, 12f);
            if (foundation == null) yield break;
            yield return Construct(gc, "wall", foundation.Position.ToUnity() + new Vector3(0f, 0f, 1.4f), x => wall = x, 0f, 0.5f);
            if (wall == null) yield break;

            // The survivor stands two steps out from the wall's outer face and aims at it.
            Vector3 origin = wall.Position.ToUnity();
            Vector3 outward = origin - foundation.Position.ToUnity();
            outward.y = 0f;
            outward.Normalize();
            Vector3 along = Vector3.Cross(Vector3.up, outward);
            Vector3 stand = origin + outward * 2.2f;
            StandAndLook(gc, stand, origin + Vector3.up * 1.4f);
            yield return Seconds(0.5f);
            Vector3 eye = gc.Player.transform.position + Vector3.up * 1.6f;
            var pieces = new (string Id, float Along, float Up)[]
            {
                ("seascape_painting", -0.75f, 1.6f),
                ("oval_mirror", 0.2f, 1.5f),
                ("mounted_stag_skull", 0.9f, 1.7f),
            };
            var hung = new List<Structure>();
            var problems = new List<string>();
            foreach (var p in pieces)
            {
                Grant(bag, p.Id, 1);
                Vector3 target = origin + along * p.Along + Vector3.up * p.Up;
                OpResult r = gc.Build.HangAt(s.Content.Building(FurnitureRules.Hung), SlotOf(bag, p.Id), eye, target, out Structure st);
                if (r.Ok && st != null) hung.Add(st);
                else problems.Add($"{p.Id}: {r.Message}");
                yield return Seconds(0.3f);
            }
            Check(hung.Count == pieces.Length && hung.All(h => bag.Count(h.SourceItem) == 0 && h.DefId == FurnitureRules.Hung),
                "Hung a seascape, an oval mirror and a mounted stag skull on a wall by aiming at it" +
                (problems.Count > 0 ? " (" + string.Join("; ", problems) + ")" : ""));

            // Aimed at the wall from seven metres off, a poster is out of reach and stays in the backpack.
            Grant(bag, "robot_poster", 1);
            StandAndLook(gc, origin + outward * 7f, origin + Vector3.up * 1.4f);
            yield return null;
            Vector3 farEye = gc.Player.transform.position + Vector3.up * 1.6f;
            OpResult far = gc.Build.HangAt(s.Content.Building(FurnitureRules.Hung), SlotOf(bag, "robot_poster"), farEye, origin + along * -0.2f + Vector3.up * 1.2f, out _);
            Check(!far.Ok && bag.Count("robot_poster") == 1, $"A poster aimed at the wall from 7 m off is not hung: {far.Message}");
            bag.TryRemove("robot_poster", bag.Count("robot_poster"));

            // Each hangs flush on the wall's face, facing out, at its own size and the height it was aimed.
            Collider face = gc.Sync.StructureViewOf(wall.Id)?.GetComponentsInChildren<Collider>().FirstOrDefault(c => !c.isTrigger);
            int flush = 0;
            var gaps = new List<string>();
            foreach (Structure st in hung)
            {
                StructureView view = gc.Sync.StructureViewOf(st.Id);
                FurnitureStats f = FurnitureRules.StatsOf(s.Content, st);
                Renderer model = view != null ? view.GetComponentsInChildren<MeshRenderer>().FirstOrDefault(m => m.name == "Furniture") : null;
                if (model == null || f == null || face == null) continue;
                Vector3 c = model.bounds.center;
                float gap = Vector3.Distance(face.ClosestPoint(c), c) - f.Depth * 0.5f;
                float facing = Vector3.Dot(view.transform.forward, outward);
                bool solid = view.GetComponentsInChildren<BoxCollider>().Any(b => !b.isTrigger);
                gaps.Add($"{st.SourceItem} {gap * 100f:0} cm");
                if (Mathf.Abs(gap) < 0.06f && facing > 0.95f && Mathf.Abs(model.bounds.size.y - f.Height) < 0.15f && !solid && c.y > origin.y + 1f) flush++;
            }
            Check(flush == hung.Count && hung.Count > 0, $"Each hangs flush on the wall, facing out, at its own size and height ({string.Join(", ", gaps)})");
            StandAndLook(gc, origin + outward * 3.4f + along * 0.6f, origin + Vector3.up * 1.5f);
            AimAt(gc, origin + Vector3.up * 1.45f);
            yield return Seconds(0.8f);
            yield return Capture("20z_pictures_on_the_wall");

            // The settlement has pictures on its walls, and a mirror and a trophy about the place.
            float start = Time.realtimeSinceStartup;
            string[] reasons = { ComfortStats.KindOf("pictures").Reason, ComfortStats.KindOf("decor").Reason };
            while (Time.realtimeSinceStartup - start < P(4f) && !reasons.All(r => town.Mara.MoraleReasons.Any(m => m.Reason == r))) yield return null;
            Check(reasons.All(r => town.Mara.MoraleReasons.Any(m => m.Reason == r)),
                $"The pictures cheer {town.Mara.Name}: {string.Join(", ", town.Mara.MoraleReasons.Where(m => reasons.Contains(m.Reason)).Select(m => $"{m.Reason} {m.Points:+0;-0}"))}");

            // The painting comes down whole.
            Structure painting = hung.FirstOrDefault(h => h.SourceItem == "seascape_painting");
            OpResult down = painting != null ? s.Construction.PackUp(painting, bag) : OpResult.Fail("missing", "the painting was never hung");
            yield return Seconds(0.3f);
            Check(down.Ok && bag.Count("seascape_painting") == 1, $"Took the painting down again: {down.Message}");
            foreach (Structure st in hung)
                if (s.World.Structures.ContainsKey(st.Id)) s.Construction.PackUp(st, bag);
            foreach (var p in pieces) bag.TryRemove(p.Id, bag.Count(p.Id));
        }
    }
}
