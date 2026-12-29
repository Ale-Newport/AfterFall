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
            ("bed", ""), ("bed_double", ""), ("laid_sleeping_bag", ""), ("placed_bed", "folding_cot"), ("placed_bed", "single_mattress"), ("placed_bed", "hospital_gurney"), ("pitched_improvised_tent", ""),
            ("pitched_tent", "")
        };

        /// <summary>How high the hips and the head are over what is lain on, and whether that is a body lying on it.</summary>
        private static bool LiesOn(GameController gc, HumanoidRig rig, Structure bed, Berth b, out string how)
        {
            // A bed that slopes with the ground is measured along its own up. On the bare ground they lie on what is higher there.
            BedPlace place = bed != null ? BedPlace.On(gc.Session.World, gc.Session.Content, bed, b) : new BedPlace { At = gc.Session.Player.Position };
            Quaternion level = Quaternion.Inverse(place.Ground.Lean(place.Yaw));
            float Over(Vector3 p) =>
                bed != null ? (level * (p - place.At.ToUnity())).y - b.Height : p.y - Mathf.Max(place.At.ToUnity().y + b.Height, gc.GroundHeight(p) + Mathf.Min(b.Height, 0.02f));
            float hips = Over(rig.HipsPosition), head = Over(rig.HeadCentre), uneven = b.OnGround ? 0.04f : 0f;
            how = $"hips {hips * 100f:0} cm and head {head * 100f:0} cm over the mattress";
            // Against a back rest the head is up.
            return hips > 0.06f - uneven && hips < 0.15f + uneven && head > 0.08f - uneven && head < (b.Recline > 0f ? 0.55f : 0.23f + uneven);
        }

        /// <summary>Whether what is bumped into and run over is where the body lies, and not beside the bed.</summary>
        private static bool IsHitWhereTheyLie(ColonistView view)
        {
            Vector3 hips = view.Rig.HipsPosition, off = view.Underfoot - hips;
            foreach (Collider c in Physics.OverlapSphere(hips, 0.15f, Layers.Mask(Layers.Character), QueryTriggerInteraction.Ignore))
                if (c.GetComponentInParent<ColonistView>() == view) return off.x * off.x + off.z * off.z < 0.09f;
            return false;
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
                        bed = MakeBed(gc, def, item, i % 2 == 0 ? at : Ground(gc, at + new Vector3(0f, 0f, 3f)) - Vector3.up * 0.05f, 20f);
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
                        LookAtBed(side, view, bed, default);
                        yield return Capture("condition_80_going_to_bed");
                    }
                    yield return UntilThey(() => view.LiesInBed, 40f);
                    // Long enough for the next orders of the settlement: they stay where they are.
                    yield return Seconds(2f);
                    Berth b = Berths.Of(s.Content.Building(def), item.Length > 0 ? s.Content.Items.Get(item) : null);
                    bool lies = LiesOn(gc, view.Rig, bed, b, out string how);
                    Check(view.LiesInBed && lies && fastest < 6f, $"{c.Name} sleeps on the {name}: {how}, on the way at most {fastest:0.0} m/s");
                    Check(IsHitWhereTheyLie(view), "Whoever bumps into them there meets the body, not the place beside the bed");
                    LookAtBed(side, view, bed, b);
                    // Into a tent, with the lantern held before it.
                    if (b.ByTheFoot || b.Side != 0) lamp.transform.position = side.transform.position + Vector3.up * 0.3f;
                    yield return Seconds(0.3f);
                    yield return Capture($"condition_8{i + 1}_asleep_{name}_by_night");
                    if (i != 0 && i != 3) continue;
                    // By day, the moment held: a colonist gets up with the sun.
                    Time.timeScale = 0f;
                    lamp.enabled = false;
                    SkipTo(gc, 14.0);
                    yield return Seconds(1f);
                    Check(LiesOn(gc, view.Rig, bed, b, out how), $"The same by day: {how}");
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
                Vector3 local = Quaternion.Euler(0f, -bed.Yaw, 0f) * (view.Rig.HipsPosition - bed.Position.ToUnity());
                var tent = s.Content.Building(bed.DefId);
                float clear = Mathf.Max(Mathf.Abs(local.x) - tent.SizeX * 0.5f, Mathf.Abs(local.z) - tent.SizeZ * 0.5f);
                Check(clear > 0.1f, $"{c.Name} stands {clear * 100f:0} cm clear of the tent after getting up");
                ZombieView hunter = gc.Sync.ZombieViewOf(z.Id);
                Vector3 feet = hunter != null ? hunter.transform.position : z.Position.ToUnity();
                local = Quaternion.Euler(0f, -bed.Yaw, 0f) * (feet - bed.Position.ToUnity());
                float outside = Mathf.Max(Mathf.Abs(local.x) - tent.SizeX * 0.5f, Mathf.Abs(local.z) - tent.SizeZ * 0.5f);
                Check(hunter != null && outside >= 0f, $"The pursuing infected stands {outside * 100f:0} cm clear of the tent");
                LookAcross(side, bed.Position.ToUnity(), Ground(gc, view.Rig.HipsPosition), spot, z.Position.ToUnity());
                lamp.transform.position = Vector3.Lerp(side.transform.position, view.Rig.HipsPosition, 0.6f) + Vector3.up;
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

        /// <summary>The survivor on what nobody else sleeps on: a futon they have set down, and the bare ground.</summary>
        private IEnumerator SurvivorLies(GameController gc)
        {
            GameSession s = gc.Session;
            PlayerCharacter me = gc.Player;
            SkipTo(gc, 14.0);
            OpenGround(gc, me.transform.position, out Vector3 spot, out Vector3 forward);
            StandAndLook(gc, spot, spot + forward * 4f);
            yield return Seconds(1f);
            Camera side = SideCamera(gc);
            side.fieldOfView = 34f;
            Structure futon = MakeBed(gc, FurnitureRules.Placed, "futon", Ground(gc, spot + forward * 1.3f) - Vector3.up * 0.05f, Mathf.Atan2(-forward.x, -forward.z) * Mathf.Rad2Deg);
            try
            {
                yield return Seconds(0.5f);
                bool couch = GameSession.TrySpotOn(s.PlacedUse(futon) ?? "", futon.Position, out SleepSpot onIt);
                Check(couch, "A futon that was set down is slept on");
                foreach (bool ground in new[] { false, true })
                {
                    Berth b = ground ? Berths.Floor() : Berths.Fitted("sofa", 1.9f, 0.9f);
                    string where = ground ? "the_ground" : "a_futon";
                    me.LieDown(ground ? s.SpotHere() : onIt);
                    for (float end = Time.realtimeSinceStartup + P(12f); !me.LiesInBed && Time.realtimeSinceStartup < end;) yield return null;
                    yield return Seconds(0.6f);
                    bool lies = LiesOn(gc, me.Rig, ground ? null : futon, b, out string how);
                    Check(me.LiesInBed && lies, $"The survivor lies on {where.Replace('_', ' ')}: {how}");
                    LookAtLying(side, me.Rig, b);
                    yield return Seconds(0.3f);
                    yield return Capture("condition_8_survivor_on_" + where);
                    side.enabled = false;
                    me.GetUp(false);
                    for (float end = Time.realtimeSinceStartup + P(12f); me.Abed && Time.realtimeSinceStartup < end;) yield return null;
                    Check(!me.Abed, "On their feet again");
                }
            }
            finally
            {
                Object.Destroy(side.gameObject);
                s.World.RemoveStructure(futon.Id);
                me.LeaveBed();
            }
        }

        /// <summary>From beside the bed, a little above the mattress, or the bed itself while nobody lies on it.</summary>
        private static void LookAtBed(Camera side, ColonistView view, Structure bed, Berth b)
        {
            if (view.LiesInBed)
            {
                LookAtLying(side, view.Rig, b);
                return;
            }
            Vector3 middle = bed.Position.ToUnity() + Vector3.up * 0.7f;
            Look(side, middle + new Vector3(0f, 0.45f, -3.4f), middle);
            side.enabled = true;
        }

        /// <summary>From the side of somebody who has left a bed: the bed and the whole of them, and nobody of <paramref name="others"/> before the camera.</summary>
        private static void LookAcross(Camera side, Vector3 bed, Vector3 who, params Vector3[] others)
        {
            const float far = 7f;
            Vector3 middle = Vector3.Lerp(bed, who, 0.5f) + Vector3.up * 0.9f, along = Flat(who - bed), across = along.sqrMagnitude > 0.01f ? Vector3.Cross(Vector3.up, along.normalized) : Vector3.right;
            bool Open(Vector3 way) => !Physics.Raycast(middle, way, far, Layers.SolidMask, QueryTriggerInteraction.Ignore) && others.All(o =>
            {
                float ahead = Vector3.Dot(Flat(o - middle), way);
                return ahead < 0f || ahead > far + 1f || (Flat(o - middle) - way * ahead).magnitude > 2f;
            });
            Vector3 from = middle + (Open(across) ? across : -across) * far + Vector3.up * 0.7f;
            Look(side, from, middle);
            side.enabled = true;
        }

        /// <summary>From the side the bed is got into from: over the foot end, or where neither a back nor a tarp is in the way.</summary>
        private static void LookAtLying(Camera side, HumanoidRig rig, Berth b)
        {
            Vector3 middle = Vector3.Lerp(rig.HipsPosition, rig.HeadCentre, 0.3f), along = Vector3.ProjectOnPlane(rig.HeadCentre - rig.HipsPosition, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(along, Vector3.up), off = b.ByTheFoot && b.Height > 0f ? -along : b.Side > 0 ? right : -right;
            Look(side, middle + off * 3.4f + Vector3.up * 0.45f, middle);
            side.enabled = true;
        }
    }
}
