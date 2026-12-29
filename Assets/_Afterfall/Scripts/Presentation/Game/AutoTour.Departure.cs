using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Domain.Items;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation
{
    // The end of a run that ends well: the two at the table, what is in the survivor's hand, and the bus that drives off.
    public sealed partial class AutoTour
    {
        /// <summary>The soldier and the volunteer from before the table, by day or by night.</summary>
        private IEnumerator StaffPictures(GameController gc, EvacuationPost post, string picture)
        {
            Transform Of(string name) => gc.Evacuation.Root != null ? gc.Evacuation.Root.Find(name) : null;
            yield return Until(() => Of("Soldier") != null && Of("Volunteer") != null, 10f);
            Transform soldier = Of("Soldier"), volunteer = Of("Volunteer");
            Check(soldier != null && volunteer != null, "A soldier and a volunteer stand at the table");
            if (soldier == null || volunteer == null) yield break;
            string Model(Transform t) => t.GetComponentInChildren<SkinnedMeshRenderer>()?.sharedMesh?.name ?? "";
            string mine = gc.Player.Rig.GetComponentInChildren<SkinnedMeshRenderer>()?.sharedMesh?.name ?? "";
            Check(Model(soldier) != mine && Model(volunteer) != mine && Model(soldier) != Model(volunteer), $"Nobody's double: {Model(soldier)} and {Model(volunteer)}, the survivor is {mine}");
            Vector3 middle = (soldier.position + volunteer.position) * .5f, ahead = Quaternion.Euler(0f, post.Yaw, 0f) * Vector3.forward;
            Film(gc, true);
            PlaceCamera(gc, Ground(gc, middle + ahead * 2.9f + Vector3.Cross(Vector3.up, ahead) * .5f) + Vector3.up * 1.6f, middle + Vector3.up * 1.25f, 42f);
            yield return Seconds(.8f);
            yield return Capture(picture);
            // From the end of the table: the boots under it.
            Vector3 aside = (soldier.position - volunteer.position).normalized;
            PlaceCamera(gc, Ground(gc, soldier.position + aside * 1.7f - ahead * .3f) + Vector3.up * .8f, soldier.position + Vector3.up * .35f, 42f);
            yield return Seconds(.4f);
            yield return Capture(picture + "_boots");
            Film(gc, false);
        }

        /// <summary>The ration pack of the post in the survivor's hand: its can looks like its picture.</summary>
        private IEnumerator HeldCanPicture(GameController gc, string picture)
        {
            Inventory bag = gc.Session.Player.Inventory;
            int slot = Enumerable.Range(0, bag.SlotCount).FirstOrDefault(i => bag.GetSlot(i).ItemId == "canned_food"), before = gc.Session.Player.SelectedHotbar;
            if (slot >= PlayerState.HotbarSize && bag.MoveSlot(slot, before)) slot = before;
            gc.Session.SelectHotbar(slot);
            yield return Seconds(.8f);
            Check(gc.Player.Rig.HeldItem == "canned_food", $"A can in the hand ({gc.Player.Rig.HeldItem})");
            Transform body = gc.Player.transform;
            gc.CameraRig.Camera.GetComponent<Unity.Cinemachine.CinemachineBrain>().enabled = false;
            PlaceCamera(gc, body.position + body.forward * 1.5f + body.right * .75f + Vector3.up * 1.35f, body.position + body.right * .2f + Vector3.up * 1.1f, 40f);
            yield return Seconds(.4f);
            yield return Capture(picture);
            gc.CameraRig.Camera.GetComponent<Unity.Cinemachine.CinemachineBrain>().enabled = true;
            gc.Session.SelectHotbar(before);
        }

        /// <summary>
        /// Goes to a post, has it opened at an hour in some weather, and watches a bus leave as at the end of a run, which goes on.
        /// With <paramref name="blocked"/> something the plan of the city knows nothing of stands on the way it would take.
        /// </summary>
        private IEnumerator LeaveFrom(GameController gc, string name, double hour, WeatherKind weather, string picture, bool blocked = false)
        {
            GameSession game = gc.Session;
            EvacuationPost post = game.EvacuationPosts.FirstOrDefault(p => p.Name == name);
            Check(post != null, "There is a post at " + name);
            if (post == null) yield break;
            Vector3 Front(float far) => Ground(gc, post.At.ToUnity() + Quaternion.Euler(0f, post.Yaw, 0f) * new Vector3(0f, 0f, far));
            if (Vector3.Distance(gc.Player.transform.position, post.At.ToUnity()) > 60f)
            {
                yield return gc.TeleportTo(Front(24f), "the post at " + name, false, P(90));
                yield return Until(() => gc.NavReady, 30);
            }
            StandAndLook(gc, Front(24f), Front(60f));
            game.Creative.EvacuationHere(false);
            yield return Watch(gc, () => game.World.StructureAtKey(post.Key + EvacuationRules.Table) != null && gc.Evacuation.Root != null, 40);
            SkipTo(gc, hour);
            game.Creative.EvacuationHere(false);
            game.Creative.HoldWeather(weather);
            StandAndLook(gc, Front(6f), post.At.ToUnity());
            RemoveZombies(gc);
            // The street gets wet, and the lamps come on.
            yield return Watch(gc, () => false, weather == WeatherKind.Rain ? 14 : 5);
            GameObject block = null;
            List<DepartureWay> ways = blocked ? DepartureWay.Find(game.World, game.Streets, game.Traffic, post.At) : null;
            if (ways != null && ways.Count > 0)
            {
                block = new GameObject("Unknown to the plan") { layer = Layers.Prop };
                block.transform.SetParent(gc.WorldRoot, false);
                block.transform.position = ways[0].At(6f, out _, out _).ToUnity() + Vector3.up * 1.5f;
                block.AddComponent<BoxCollider>().size = Vector3.one * 2f;
            }
            game.World.Evacuation.Left = post;
            gc.BeginDeparture(post);
            DepartureScene scene = gc.Departure;
            yield return LastPicture(gc, picture);
            if (block != null)
            {
                // It is not even looked for where something moved on that street just then: the bus takes a quiet one before.
                DepartureWay taken = scene?.Way;
                Afterfall.Core.Vec3 there = ways[0].At(6f, out _, out _);
                bool past = taken == null || Enumerable.Range(0, (int)taken.Length + 1).All(m => Afterfall.Core.Vec3.DistanceXZ(taken.At(m, out _, out _), there) > 3f);
                Check(scene != null && (scene.Blocked > 0 || past), $"What stands in a street and in no plan is found there ({scene?.Blocked} times) or never met");
                Destroy(block);
            }
            game.World.Evacuation.Left = null;
            game.Creative.ResumeWeather();
            yield return Seconds(.5f);
            Check(Time.timeScale > 0f && gc.CameraRig.enabled, "The game goes on after it");
        }

        /// <summary>Watches the bus leave: at the kerb, on its way past, and driving off; and that it touches nothing and nobody.</summary>
        private IEnumerator LastPicture(GameController gc, string picture)
        {
            DepartureScene scene = gc.Departure;
            Check(scene != null, "The last picture begins");
            if (scene == null) yield break;
            float began = Time.realtimeSinceStartup;
            int taken = 0, touched = 0;
            string first = "";
            var hits = new Collider[16];
            int solid = (Layers.SolidMask | Layers.Mask(Layers.Vehicle, Layers.Character)) & ~(1 << Layers.Terrain);
            bool page = false;
            while (gc.Departing && Time.realtimeSinceStartup - began < P(40f))
            {
                page |= gc.Ui.DeathPage.resolvedStyle.display != DisplayStyle.None;
                DepartureRun run = scene.Run;
                if (run.Now == DepartureRun.Part.Street && scene.Bus != null)
                {
                    int n = Physics.OverlapBoxNonAlloc(scene.Bus.TransformPoint(new Vector3(0f, 1.75f, 0f)), new Vector3(1.1f, 1.1f, 3.6f), hits, scene.Bus.rotation, solid, QueryTriggerInteraction.Ignore);
                    if (n > 0 && touched++ == 0) first = $"{hits[0].name} at {run.Metres:0.0} m";
                    string part = taken == 0 && run.Black < .02f ? "_1_kerb" : taken == 1 && run.Metres > 6f ? "_2_past" : taken == 2 && run.Metres > Mathf.Min(17f, scene.Way.Length * .6f) ? "_3_off" : null;
                    if (part != null)
                    {
                        taken++;
                        ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(_dir, picture + part + ".png"));
                        Line("Captured " + picture + part);
                    }
                }
                yield return null;
            }
            Line($"{picture}: {scene.Chosen}; {scene.Run.Elapsed:0.0} s, the bus came {scene.Run.Metres:0.0} m");
            Check(!gc.Departing && scene.Run.Now == DepartureRun.Part.Over, "It comes to its end");
            Check(!page, "The page waits until it is dark");
            Check(scene.Run.Seen && taken == 3, $"The bus is seen at the kerb, on its way past and driving off ({taken} of 3)");
            Check(touched == 0, touched == 0 ? "It touches nothing and nobody" : $"It touches something in {touched} frames, first {first}");
            Check(scene.Run.Elapsed > 5f && scene.Run.Elapsed < 9.5f, $"It takes {scene.Run.Elapsed:0.0} s");
        }
    }
}
