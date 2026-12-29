using System.Collections;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The scripted tour's outdoors scene on the far shore of the lake, with a compass in the backpack giving the heading
    /// under the minimap: fishing with a rod (refused without a hook, then
    /// cast with a hook, chum and a bobber until a fish bites), a tent pitched and a sleeping bag laid out as beds, a snare
    /// set and baited that catches something, and everything packed up again.
    /// </summary>
    public sealed partial class AutoTour
    {
        private IEnumerator OutdoorsScene(GameController gc, Settlement town)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            WorldLayout layout = s.World.Layout;
            string[] used = { "fishing_rod", "fishing_hook", "chum", "bobber", "tent", "sleeping_bag", "trap_snare", "carrots" };
            var had = new int[used.Length];
            for (int k = 0; k < used.Length; k++) had[k] = bag.Count(used[k]);
            // Everything the backpack held, so the scene can leave it as it found it (the catch and any rubbish included).
            var before = new Dictionary<string, int>();
            foreach (KeyValuePair<string, int> kv in bag.Totals()) before[kv.Key] = kv.Value;
            List<ItemDefinition> fish = FishingRules.Catches(s.Content.Items, false);
            var fishHad = new Dictionary<string, int>();
            foreach (ItemDefinition f in fish) fishHad[f.Id] = bag.Count(f.Id);
            EntityId spawn = s.Player.SpawnStructureId;

            // The far shore: out from the lake's centre, away from the settlement, to the first dry ground.
            Vec3 c = layout.LakeCenter;
            Vector3 away = Flat(layout.LakeCenter.ToUnity() - town.Site).normalized;
            if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
            float r = 0f;
            while (r < layout.LakeRadius * 3f && layout.IsWater(c.X + away.x * r, c.Z + away.z * r)) r += 0.5f;
            Vector3 shore = Ground(gc, new Vec3(c.X + away.x * (r + 1.2f), c.Y, c.Z + away.z * (r + 1.2f)).ToUnity());
            Vector3 lake = layout.LakeCenter.ToUnity();
            StandAndLook(gc, shore, new Vector3(lake.x, shore.y, lake.z));
            yield return Seconds(0.5f);

            // A compass in the backpack puts the heading under the minimap (it shows in the screenshots below).
            bool hadCompass = CompassRules.Carried(bag, s.Content.Items);
            string noHeading = CompassRules.Reading(bag, s.Content.Items, 0f);
            Grant(bag, "compass_directional", 1);
            yield return null;
            string heading = CompassRules.Reading(bag, s.Content.Items, gc.CameraRig.ViewTransform.eulerAngles.y);
            Check((hadCompass || noHeading.Length == 0) && heading.StartsWith("Heading "), $"A compass in the backpack gives the heading under the minimap ({heading})");

            // A rod needs a hook or a lure on its line. It stays in the backpack: casting it brings it into the hand, whatever is
            // picked on the hotbar.
            Grant(bag, "fishing_rod", 1);
            int rodWas = SlotOf(bag, "fishing_rod"), aside = -1;
            for (int i = PlayerState.HotbarSize; i < bag.SlotCount && aside < 0; i++)
                if (bag.GetSlot(i).IsEmpty) aside = i;
            if (rodWas >= PlayerState.HotbarSize) aside = -1;
            else if (rodWas >= 0 && aside >= 0) bag.MoveSlot(rodWas, aside);
            OpResult bare = s.CanFish(SlotOf(bag, "fishing_rod"));
            Grant(bag, "fishing_hook", 1);
            Grant(bag, "bobber", 1);
            int casts = 0, tries = 0;
            OpResult last = OpResult.Fail("none", "no cast");
            while (casts < 10 && tries++ < 20 && Caught(bag, fish, fishHad) == null)
            {
                if (bag.Count("chum") == 0) Grant(bag, "chum", 2);
                if (bag.Count("fishing_hook") == 0) Grant(bag, "fishing_hook", 1);
                s.Player.NextActionTime = 0;
                OpResult cast = gc.Fish(SlotOf(bag, "fishing_rod"));
                if (!cast.Ok && cast.Message.Length > 0)
                {
                    last = cast;
                    break;
                }
                if (cast.Ok)
                {
                    casts++;
                    if (casts == 1)
                    {
                        yield return Seconds(0.5f);
                        yield return Until(() => gc.LineOut || !gc.FishPending, 2f);
                        Vec3 bobber = gc.LineOut ? gc.FloatPosition : default;
                        Check(gc.LineOut && WaterEdge.Under(layout, bobber.X, bobber.Z, WaterEdge.Deep, out float surface) &&
                            Mathf.Abs(bobber.Y - surface) < 0.03f, "The line runs from the rod to a float on open water");
                        yield return Capture("20h_casting_a_line");
                        string picked = s.EquippedItem != null ? s.EquippedItem.Name : "nothing";
                        Check(picked != s.Content.Items.NameOf("fishing_rod") && gc.Player.Rig.HeldItem == "fishing_rod", $"With {picked} picked on the hotbar, {InHand(gc)} is in the hand while the line is out");
                    }
                }
                // Wait for the line to come in (the bite wait is game time, which runs slower when frames are slow).
                yield return UntilLineIn(gc, P(GameController.BiteWait + 20f));
                if (cast.Ok) last = gc.LastFish;
                else if (gc.FishPending) break;
            }
            yield return UntilLineIn(gc, P(GameController.BiteWait + 20f));
            Check(!gc.LineOut, "The line and float come in with the rod");
            string landed = Caught(bag, fish, fishHad);
            Check(!bare.Ok && bare.Message.Contains("hook") && landed != null,
                $"Fishing from the far shore: refused without a hook ({bare.Message}); with a hook, chum and a bobber a {s.Content.Items.NameOf(landed ?? "?")} bit in {casts} cast(s) ({last.Message})");
            // The rod back where it came from.
            if (aside >= 0 && bag.GetSlot(aside).ItemId == "fishing_rod") bag.MoveSlot(aside, rodWas);

            // Camp: a tent pitched up from the shore and a sleeping bag laid out beside it.
            Vector3 side = Vector3.Cross(Vector3.up, away).normalized;
            Vector3 camp = Ground(gc, shore + away * 5f);
            Grant(bag, "tent", 1);
            Grant(bag, "sleeping_bag", 1);
            float yaw = Quaternion.LookRotation(-away).eulerAngles.y - 90f;
            OpResult pitched = gc.Build.FromItemAt(s.Content.Building("pitched_tent"), SlotOf(bag, "tent"), camp, yaw, out Structure tent);
            GroundPose tentAimed = gc.Build.LastPose;
            OpResult laid = gc.Build.FromItemAt(s.Content.Building("laid_sleeping_bag"), SlotOf(bag, "sleeping_bag"), camp + side * 3f, yaw, out Structure bed);
            GroundPose bagAimed = gc.Build.LastPose;
            bool dry = tent != null && Climate.IsSheltered(s.World, s.Content, tent.Position + new Vec3(0f, 0.5f, 0f));
            Check(pitched.Ok && laid.Ok && tent != null && bed != null && bag.Count("tent") == had[4] && bag.Count("sleeping_bag") == had[5] && dry,
                $"A tent was pitched ({pitched.Message}), dry inside, and a sleeping bag laid out beside it ({laid.Message})");
            OpResult rest = OpResult.Fail("none", "no bed");
            if (bed != null)
            {
                StandAndLook(gc, bed.Position.ToUnity() + side * 1.2f, bed.Position.ToUnity());
                yield return null;
                rest = s.SetSpawnPoint(bed.Id);
            }
            Check(rest.Ok && s.Player.SpawnStructureId == (bed != null ? bed.Id : EntityId.None), $"Resting on the sleeping bag makes it the respawn point ({rest.Message})");
            StandAndLook(gc, camp - away * 4.5f + side * 5f + Vector3.up * 0.5f, camp + side * 1.5f);
            yield return Seconds(1f);
            Check(!(gc.CurrentPrompt ?? "").Contains("Drink from"), "With the lake behind the survivor, drinking from it is not offered");
            yield return Capture("20i_camp_by_the_lake");
            Check(LiesOnGround(gc, tent, tentAimed, out string how), "The tent stands on the slope as it was aimed: " + how);
            Check(LiesOnGround(gc, bed, bagAimed, out how), "The sleeping bag lies on the slope as it was aimed: " + how);
            if (bed != null)
            {
                // Nothing is put into it, nor into a sack.
                Grant(bag, "sleeping_bag", 1);
                WorldDrop sack = s.Construction.CreateDrop(new List<ItemStack> { new ItemStack("wood", 2) }, Ground(gc, camp - side * 3f).ToSim(), s.Content.Items.NameOf("wood"), false);
                OpResult inBed = gc.Build.FromItemAt(s.Content.Building("laid_sleeping_bag"), SlotOf(bag, "sleeping_bag"), bed.Position.ToUnity() + side * 0.4f, yaw, out _);
                OpResult inSack = gc.Build.FromItemAt(s.Content.Building("laid_sleeping_bag"), SlotOf(bag, "sleeping_bag"), camp - side * 3f, yaw, out _);
                Check(!inBed.Ok && inBed.Message.Contains("sleeping bag") && !inSack.Ok && inSack.Message.Contains("sack"), $"A second bag is laid neither into the first ({inBed.Message}) nor into a sack ({inSack.Message})");
                yield return Seconds(0.5f);
                DropView bundle = gc.Sync.DropViewOf(sack.Id);
                Check(bundle != null && bundle.Prompt(gc) == "[E] Open sack: " + s.Content.Items.NameOf("wood"), $"The sack is called one: \"{(bundle != null ? bundle.Prompt(gc) : "")}\"");
                s.World.RemoveDrop(sack.Id);
                bag.TryRemove("sleeping_bag", 1);
            }

            // A snare, baited with a carrot; four days pass for it.
            Grant(bag, "trap_snare", 1);
            Grant(bag, "carrots", 1);
            Vector3 snareAt = Ground(gc, camp - side * 3f);
            OpResult set = gc.Build.FromItemAt(s.Content.Building("set_snare"), SlotOf(bag, "trap_snare"), snareAt, yaw, out Structure snare);
            string catchId = null;
            if (snare != null)
            {
                StandAndLook(gc, StandSpot(gc, snare), snare.Position.ToUnity());
                yield return null;
                yield return Deposit(gc, snare, "carrots", 1, snare.Storage);
                catchId = TrapRules.Check(s.World, s.Content, snare, s.World.Clock.GameHours + 96.0);
            }
            Check(set.Ok && catchId != null && snare.Storage.Count(catchId) == 1 && snare.Storage.Count("carrots") == 0,
                $"A snare was set ({set.Message}), baited with a carrot, and in four days caught a {s.Content.Items.NameOf(catchId ?? "?")} (the bait taken)");
            if (snare != null)
            {
                gc.Ui.OpenContainer(snare.Storage.Id, "Snare", () => { });
                yield return Seconds(0.6f);
                yield return Capture("20j_a_catch_in_the_snare");
                gc.Ui.CloseWindow();
            }

            // Packed up: the catch and every piece of gear come back to the backpack.
            int caughtBefore = catchId != null ? bag.Count(catchId) : 0;
            var packed = new List<string>();
            foreach (Structure st in new[] { snare, bed, tent })
            {
                if (st == null) continue;
                StandAndLook(gc, StandSpot(gc, st), st.Position.ToUnity());
                yield return null;
                OpResult p = s.Demolish(st.Id);
                packed.Add(p.Message);
            }
            Check(bag.Count("trap_snare") == had[6] + 1 && bag.Count("tent") == had[4] + 1 && bag.Count("sleeping_bag") == had[5] + 1 &&
                  (catchId == null || bag.Count(catchId) == caughtBefore + 1) && (tent == null || !s.World.Structures.ContainsKey(tent.Id)),
                $"Packed up the snare, the sleeping bag and the tent; each came back whole, with the catch ({string.Join(" ", packed)})");

            s.Player.SpawnStructureId = spawn;
            var extra = new List<KeyValuePair<string, int>>();
            foreach (KeyValuePair<string, int> kv in bag.Totals())
            {
                int was = before.TryGetValue(kv.Key, out int n) ? n : 0;
                if (kv.Value > was) extra.Add(new KeyValuePair<string, int>(kv.Key, kv.Value - was));
            }
            foreach (KeyValuePair<string, int> kv in extra) bag.TryRemove(kv.Key, kv.Value);
        }

        /// <summary>Whether what was set up touches the ground at all its corners and stands as its outline did.</summary>
        private static bool LiesOnGround(GameController gc, Structure s, in GroundPose aimed, out string how)
        {
            StructureView view = s != null ? gc.Sync.StructureViewOf(s.Id) : null;
            how = "nothing there";
            if (view == null) return false;
            GroundFit.Footprint(view.Def, FurnitureRules.StatsOf(gc.Session.Content, s), out float width, out float depth);
            float least = float.MaxValue, most = float.MinValue;
            for (int i = 0; i < 9; i++)
            {
                Vector3 foot = view.transform.TransformPoint(new Vector3(width * (i % 3 - 1) * 0.5f, 0f, depth * (i / 3 - 1) * 0.5f));
                float over = foot.y - gc.GroundHeight(foot);
                least = Mathf.Min(least, over);
                most = Mathf.Max(most, over);
            }
            GroundPose now = GroundFit.Of(gc.Session.World, gc.Session.Content, s);
            how = $"{now.Degrees:0} degrees, its foot {least * 100f:0} to {most * 100f:0} cm over the ground";
            return least > -0.06f && most < 0.15f && Mathf.Abs(now.Lift - aimed.Lift) < 0.01f && Mathf.Abs(now.RiseX - aimed.RiseX) < 0.01f && Mathf.Abs(now.RiseZ - aimed.RiseZ) < 0.01f;
        }

        /// <summary>Waits until a cast line is in, or <paramref name="budget"/> real seconds pass.</summary>
        private static IEnumerator UntilLineIn(GameController gc, float budget)
        {
            float until = Time.realtimeSinceStartup + budget;
            while (gc.FishPending && Time.realtimeSinceStartup < until) yield return null;
        }

        /// <summary>The fish (or anything a cast brings in) the backpack holds more of than before, or null.</summary>
        private static string Caught(Inventory bag, List<ItemDefinition> fish, Dictionary<string, int> before)
        {
            foreach (ItemDefinition f in fish)
                if (bag.Count(f.Id) > before[f.Id]) return f.Id;
            return null;
        }
    }
}
