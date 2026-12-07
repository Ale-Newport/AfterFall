using System.Collections;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The scripted tour's wall-finish scene: a roofless room of a wooden wall, a brick wall, a window wall and a doorway;
    /// from inside, the survivor papers the wooden wall in stripes, plasters the brick one and paints the window wall cream,
    /// each with a hand to the wall and the tool it needs, and the linings show.
    /// </summary>
    public sealed partial class AutoTour
    {
        private IEnumerator FinishesScene(GameController gc, Settlement town)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            var before = new Dictionary<string, int>();
            foreach (KeyValuePair<string, int> kv in bag.Totals()) before[kv.Key] = kv.Value;

            Structure foundation = null;
            yield return Construct(gc, "foundation", town.Site + new Vector3(18f, 0f, -26f), x => foundation = x);
            if (foundation == null) yield break;
            Vector3 c = foundation.Position.ToUnity();
            Structure papered = null, plastered = null, painted = null, door = null;
            yield return Construct(gc, "wall", c + new Vector3(0f, 0f, 1.4f), x => papered = x, 0f, 0.5f);
            yield return Construct(gc, "brick_wall", c + new Vector3(1.4f, 0f, 0f), x => plastered = x, 0f, 0.5f);
            yield return Construct(gc, "window_wall", c + new Vector3(-1.4f, 0f, 0f), x => painted = x, 0f, 0.5f);
            yield return Construct(gc, "doorway", c + new Vector3(0f, 0f, -1.4f), x => door = x, 0f, 0.5f);
            if (papered == null || plastered == null || painted == null) yield break;

            Grant(bag, "paintbrush", 1);
            Grant(bag, "plaster_trowel", 1);
            Grant(bag, "wallpaper_stripe", 1);
            Grant(bag, "bucket_wallpaper_paste", 1);
            Grant(bag, "bucket_plaster", 1);
            Grant(bag, "paint_light", 1);
            // A crack in the brick wall for the plaster to fill.
            s.Construction.Damage(plastered, 120f, "the weather");
            float cracked = plastered.Health;

            yield return FinishFromInside(gc, papered, "wallpaper_stripe");
            yield return FinishFromInside(gc, plastered, "bucket_plaster");
            yield return FinishFromInside(gc, painted, "paint_light");
            float max = s.Content.Building("brick_wall").MaxHealth;
            Check(papered.Finish == "wallpaper_stripe" && plastered.Finish == "plaster" && painted.Finish == "paint_light",
                $"From inside the room, the wall was papered in stripes ({papered.Finish}), the brick wall plastered ({plastered.Finish}) and the window wall painted cream ({painted.Finish})");
            Check(plastered.Health >= max && cracked < max, $"The plaster filled the brick wall's cracks ({cracked:0} -> {plastered.Health:0}/{max:0})");
            Check(bag.Count("bucket") >= 2, $"The paste and plaster buckets came back empty ({bag.Count("bucket")} buckets)");
            bool lined = true;
            foreach (Structure w in new[] { papered, plastered, painted })
            {
                StructureView view = gc.Sync.StructureViewOf(w.Id);
                Transform lining = view != null ? view.transform.Find("Finish") : null;
                lined &= lining != null && lining.GetComponent<MeshRenderer>() != null && lining.GetComponent<MeshFilter>().sharedMesh != null;
            }
            Check(lined, "Each finished wall shows its lining on the inside face");

            // Seen through the doorway: stripes ahead, plaster to the right, cream paint and the window to the left.
            StandAndLook(gc, c + new Vector3(0.3f, 0f, -3.2f), c + new Vector3(0f, 1.4f, 0.8f));
            yield return Seconds(0.8f);
            yield return Capture("20n_papered_plastered_and_painted");

            // Leave the backpack as it was.
            var extra = new List<KeyValuePair<string, int>>();
            foreach (KeyValuePair<string, int> kv in bag.Totals())
            {
                int was = before.TryGetValue(kv.Key, out int n) ? n : 0;
                if (kv.Value > was) extra.Add(new KeyValuePair<string, int>(kv.Key, kv.Value - was));
            }
            foreach (KeyValuePair<string, int> kv in extra) bag.TryRemove(kv.Key, kv.Value);
        }

        /// <summary>Stands a metre inside the room in front of <paramref name="wall"/> and puts <paramref name="itemId"/> on it.</summary>
        private IEnumerator FinishFromInside(GameController gc, Structure wall, string itemId)
        {
            Quaternion rot = Quaternion.Euler(0f, wall.Yaw, 0f);
            Vector3 origin = wall.Position.ToUnity();
            Vector3 stand = origin + rot * new Vector3(0f, 0f, -1.05f) + Vector3.up * 0.05f;
            StandAndLook(gc, stand, origin + Vector3.up * 1.3f);
            yield return null;
            Structure near = gc.Session.WallToFinishNear(stand.ToSim());
            gc.Session.Player.NextActionTime = 0;
            int slot = SlotOf(gc.Session.Player.Inventory, itemId);
            OpResult r = gc.FinishWall(wall.Id, slot);
            if (!r.Ok || near == null || near.Id != wall.Id)
            {
                Line($"FAIL: finishing the {wall.DefId} with {itemId}: {r.Message} (the wall in reach: {near?.DefId ?? "none"})");
                yield break;
            }
            yield return Seconds(1.6f);
        }
    }
}
