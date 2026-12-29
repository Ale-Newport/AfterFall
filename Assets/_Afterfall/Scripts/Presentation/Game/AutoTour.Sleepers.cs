using System.Collections;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Presentation.Art;
using Afterfall.Services;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    /// <summary>
    /// A colonist who sleeps lies in their bed (part of <c>-afterfall-tour-scene condition</c>): seen from the side by night and by
    /// day in every kind of bed, with how high the hips and the head are over the mattress, and out of it again without a jump
    /// when the bed is taken away or an infected comes.
    /// </summary>
    public sealed partial class AutoTour
    {
        /// <summary>The beds of the pictures: a building, and the item that was set down where it is one.</summary>
        private static readonly (string Def, string Item)[] BedsToTry =
        {
            ("bed", ""), ("bed_double", ""), ("laid_sleeping_bag", ""), ("placed_bed", "folding_cot"), ("placed_bed", "single_mattress"), ("placed_bed", "hospital_gurney"), ("pitched_improvised_tent", "")
        };

        /// <summary>How high the hips and the head are over what is lain on, and whether that is a body lying on it.</summary>
        private static bool LiesOn(HumanoidRig rig, Structure bed, Berth b, out string how)
        {
            float hips = rig.HipsPosition.y - bed.Position.Y - b.Height, head = rig.HeadCentre.y - bed.Position.Y - b.Height;
            how = $"hips {hips * 100f:0} cm and head {head * 100f:0} cm over the mattress";
            // A bag on uneven ground lies on whatever is higher; against a back rest the head is up.
            float slope = b.OnGround ? 0.25f : 0f;
            return hips > 0.05f - slope && hips < 0.18f + slope && head > 0.05f - slope && head < (b.Recline > 0f ? 0.65f : 0.27f + slope);
        }

        private static Structure MakeBed(GameController gc, string def, string item, Vector3 at, float yaw)
        {
            GameSession s = gc.Session;
            Structure bed = StructureFactory.Create(s.World, s.Content.Building(def), at.ToSim(), yaw, StructureState.Complete);
            if (item.Length > 0) bed.SourceItem = item;
            StructureFactory.InitializeComponents(s.World, s.Content, bed);
            s.World.AddStructure(bed);
            return bed;
        }

        private IEnumerator SleeperShots(GameController gc)
        {
            GameSession s = gc.Session;
            ColonistState c = s.World.Colonists.Values.Where(x => !x.Recruited && x.Activity != ColonistActivity.Down).OrderBy(x => x.Id).FirstOrDefault();
            Check(c != null, "There is somebody to put to bed");
            if (c == null) yield break;
            RemoveZombies(gc);
            SkipTo(gc, 21.5);
            OpenGround(gc, gc.Player.transform.position, out Vector3 spot, out Vector3 forward);
            StandAndLook(gc, spot, spot + forward * 4f);
            Vector3 at = Ground(gc, spot + forward * 4f) - Vector3.up * 0.05f;
            Vec3 home = c.Position;
            EntityId before = c.HomeBed;
            Camera side = SideCamera(gc);
            side.fieldOfView = 34f;
            var lamp = new GameObject("Tour lantern").AddComponent<Light>();
            lamp.color = new Color(1f, 0.82f, 0.6f);
            lamp.range = 9f;
            lamp.intensity = 5f;
            Structure bed = null;
            c.Recruited = true;
            c.HomeBed = EntityId.None;
            c.Position = Ground(gc, at - forward * 2.6f).ToSim();
            try
            {
                yield return Seconds(1f);
                ColonistView view = gc.Sync.ColonistViewOf(c.Id);
                Check(view != null, $"{c.Name} has a body");
                if (view == null) yield break;
                view.PlaceAt(c);
                // Long enough in sight to go to bed on foot.
                yield return Seconds(3.5f);
                bed = MakeBed(gc, BedsToTry[0].Def, BedsToTry[0].Item, at, 20f);
                c.HomeBed = bed.Id;
                Vector3 was = view.Rig.HipsPosition;
                float fastest = 0f;
                IEnumerator UntilThey(System.Func<bool> done, float seconds)
                {
                    was = view.Rig.HipsPosition;
                    fastest = 0f;
                    for (float end = Time.realtimeSinceStartup + P(seconds); !done() && Time.realtimeSinceStartup < end;)
                    {
                        c.Vitals.Hunger = c.Vitals.Thirst = c.Vitals.Warmth = 100f;
                        yield return null;
                        Vector3 now = view.Rig.HipsPosition;
                        // What a long frame hides is no jump.
                        fastest = Mathf.Max(fastest, (now - was).magnitude / Mathf.Max(Time.deltaTime, 0.02f));
                        was = now;
                    }
                }

                for (int i = 0; i < BedsToTry.Length; i++)
                {
                    (string def, string item) = BedsToTry[i];
                    string name = item.Length > 0 ? item : def;
                    if (i > 0)
                    {
                        // The bed goes away under them: down to the ground, up, and on to the next.
                        Structure old = bed;
                        bed = MakeBed(gc, def, item, at + (i % 2 == 0 ? Vector3.zero : new Vector3(0f, 0f, 3f)), 20f);
                        c.HomeBed = bed.Id;
                        s.World.RemoveStructure(old.Id);
                        yield return UntilThey(() => !view.Abed, 12f);
                        Check(!view.Abed && fastest < 6f, $"{c.Name} gets up from the ground when the bed is gone, at most {fastest:0.0} m/s");
                    }
                    lamp.transform.position = bed.Position.ToUnity() + new Vector3(1.2f, 2.2f, -1.4f);
                    if (i == 0)
                    {
                        yield return UntilThey(() => view.Abed, 40f);
                        yield return Seconds(1.6f);
                        LookAtBed(side, view, bed);
                        yield return Capture("condition_80_going_to_bed");
                    }
                    yield return UntilThey(() => view.LiesInBed, 40f);
                    yield return Seconds(0.6f);
                    Berth b = Berths.Of(s.Content.Building(def), item.Length > 0 ? s.Content.Items.Get(item) : null);
                    bool lies = LiesOn(view.Rig, bed, b, out string how);
                    Check(view.LiesInBed && lies && fastest < 6f, $"{c.Name} sleeps on the {name}: {how}, on the way at most {fastest:0.0} m/s");
                    LookAtBed(side, view, bed);
                    yield return Seconds(0.3f);
                    yield return Capture($"condition_8{i + 1}_asleep_{name}_by_night");
                    if (i != 0 && i != 3) continue;
                    // By day, the moment held: a colonist gets up with the sun.
                    Time.timeScale = 0f;
                    lamp.enabled = false;
                    SkipTo(gc, 14.0);
                    yield return Seconds(1f);
                    Check(LiesOn(view.Rig, bed, b, out how), $"The same by day: {how}");
                    yield return Capture($"condition_8{i + 1}_asleep_{name}_by_day");
                    SkipTo(gc, 21.5);
                    lamp.enabled = true;
                    Time.timeScale = 1f;
                    yield return Seconds(0.5f);
                }

                // An infected on the hunt.
                ZombieState z = s.Zombies.Spawn(Ground(gc, bed.Position.ToUnity() + forward * 9f).ToSim(), "wanderer", s.Rng);
                z.Mode = ZombieMode.Chase;
                z.LastKnownTarget = c.Position;
                z.TimeSinceSeen = 0f;
                s.Zombies.Hold(z.Id, 6f);
                float from = Time.realtimeSinceStartup;
                yield return UntilThey(() => !view.Abed, 6f);
                Check(!view.Abed && fastest < 9f, $"{c.Name} is out of bed {Time.realtimeSinceStartup - from:0.0} s after an infected comes near, at most {fastest:0.0} m/s: \"{c.Status}\"");
                yield return Capture("condition_89_out_of_bed");
            }
            finally
            {
                Time.timeScale = 1f;
                RemoveZombies(gc);
                Object.Destroy(side.gameObject);
                Object.Destroy(lamp.gameObject);
                if (bed != null) s.World.RemoveStructure(bed.Id);
                c.Recruited = false;
                c.HomeBed = before;
                c.Position = home;
                c.HasMoveTarget = false;
                ColonistView view = gc.Sync.ColonistViewOf(c.Id);
                if (view != null) view.PlaceAt(c);
            }
        }

        /// <summary>From beside the bed, a little above the mattress.</summary>
        private static void LookAtBed(Camera side, ColonistView view, Structure bed)
        {
            Vector3 middle = view.LiesInBed ? view.FocusPoint : bed.Position.ToUnity() + Vector3.up * 0.7f;
            Vector3 along = view.LiesInBed ? Vector3.ProjectOnPlane(view.Rig.HeadCentre - view.Rig.HipsPosition, Vector3.up).normalized : bed.Position.ToUnity() - middle;
            if (along.sqrMagnitude < 0.5f) along = Vector3.right;
            Vector3 from = middle + Vector3.Cross(Vector3.up, along) * 3.4f + Vector3.up * 0.45f;
            Look(side, from, middle);
            side.enabled = true;
        }
    }
}
