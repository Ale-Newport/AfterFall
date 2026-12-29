using System.Collections;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    // Where the tour puts its cameras: outside walls, street trees and lamp posts, with the thing to be seen in the open. The
    // trees, posts and stalls of the streets have few or no colliders, so they are looked up in the street plan.
    public sealed partial class AutoTour
    {
        private struct Upright
        {
            public Vector3 Foot;

            /// <summary>How thick the post is and how high it goes; a tree has a crown from <see cref="Low"/> to <see cref="Top"/> as well.</summary>
            public float Post, Crown, Low, Top;
        }

        private static readonly List<Upright> Uprights = new List<Upright>();

        /// <summary>The sprays of the wood round what is filmed there (middle, reach in w), while <see cref="FilmAt"/> looks for a place.</summary>
        private static readonly List<Vector4> Leaves = new List<Vector4>();

        /// <summary>Where people stand: a camera keeps an arm's length from them.</summary>
        private static readonly List<Vector3> Bystander = new List<Vector3>();

        /// <summary>What a tour camera must not stand in or look through.</summary>
        private static int ViewMask => Layers.SolidMask | (1 << Layers.Vehicle);

        /// <summary>Looks up everything upright in the streets within <paramref name="radius"/>; the questions below are asked of it.</summary>
        private static void FindUprights(GameController gc, Vector3 around, float radius)
        {
            Uprights.Clear();
            Vec3 at = around.ToSim();
            WorldLayout layout = gc.Session.World.Layout;
            for (int z = WorldLayout.ChunkOf(at.Z - radius); z <= WorldLayout.ChunkOf(at.Z + radius); z++)
                for (int x = WorldLayout.ChunkOf(at.X - radius); x <= WorldLayout.ChunkOf(at.X + radius); x++)
                {
                    ChunkContent c = layout.IsChunked ? layout.GetChunk(x, z) : null;
                    if (c == null) continue;
                    foreach ((Vec3 point, float _) in c.TownLamps) Stand(point, ChunkContent.Kerb.Lamp);
                    foreach ((Vec3 point, float yaw, ChunkContent.Kerb detail) in c.StreetSides)
                    {
                        Stand(point, detail);
                        if (detail == ChunkContent.Kerb.Signal && Vec3.DistanceXZ(point, at) < radius + 14f) Mast(point.ToUnity(), Quaternion.Euler(0f, yaw, 0f) * Vector3.right);
                    }
                }
            if (layout.Chunks is BasinWorld basin)
                foreach (TransitStop stop in basin.Stops)
                    if (Vec3.DistanceXZ(stop.Position, at) < radius) Uprights.Add(new Upright { Foot = stop.Position.ToUnity(), Post = 2.4f, Top = 3f });
            Bystander.Clear();
            StreetTraffic traffic = gc.Session.Traffic;
            if (traffic != null)
                foreach (StreetTraffic.District area in traffic.Nearby)
                {
                    // The plan of a crossing is flat; its posts stand on the ground.
                    for (int i = 0; i < area.Posts.Length; i++)
                        Stand(layout.Ground(area.Posts[i].X, area.Posts[i].Z), i < area.Heads.Length ? ChunkContent.Kerb.Signal : ChunkContent.Kerb.Sign);
                    if (area.Shown) Bystander.Add((area.Panic?.At ?? area.Position).ToUnity());
                }
            foreach (Afterfall.Domain.Colony.ColonistState c in gc.Session.World.Colonists.Values)
                if (Vec3.DistanceXZ(c.Position, at) < radius && !gc.Session.Colony.IsHidden(c)) Bystander.Add(c.Position.ToUnity());

            // The lights of the great crossing hang from an arm over the lanes, right where a camera would look down from.
            void Mast(Vector3 foot, Vector3 over)
            {
                for (float share = 0.2f; share < 0.9f; share += 0.2f) Uprights.Add(new Upright { Foot = foot + over * (share * 4.95f), Crown = 0.5f, Low = 5f, Top = 5.7f });
                Uprights.Add(new Upright { Foot = foot + over * 4.95f, Crown = 0.55f, Low = 4.5f, Top = 6f });
                Uprights.Add(new Upright { Foot = foot + over * 13.24f, Post = 0.35f, Top = 2.5f });
            }

            void Stand(Vec3 point, ChunkContent.Kerb kind)
            {
                if (Vec3.DistanceXZ(point, at) > radius) return;
                var u = new Upright { Foot = point.ToUnity(), Post = 0.3f, Top = 7f };
                switch (kind)
                {
                    case ChunkContent.Kerb.Tree: u.Crown = 3.1f; u.Low = 1.9f; u.Top = 10.4f; break;
                    case ChunkContent.Kerb.Lamp: case ChunkContent.Kerb.Signal: break;
                    case ChunkContent.Kerb.Sign: case ChunkContent.Kerb.Telephone: u.Post = 0.6f; u.Top = 2.6f; break;
                    case ChunkContent.Kerb.Books: case ChunkContent.Kerb.Repairs: case ChunkContent.Kerb.Grocer: case ChunkContent.Kerb.Cloth: u.Post = 1.7f; u.Top = 2.8f; break;
                    default: u.Post = 0.7f; u.Top = 1.1f; break;
                }
                Uprights.Add(u);
            }
        }

        /// <summary>Whether something upright stands within <paramref name="room"/> of a point.</summary>
        private static bool AmongUprights(Vector3 p, float room)
        {
            foreach (Upright u in Uprights)
            {
                float away = Flat(p - u.Foot).magnitude, up = p.y - u.Foot.y;
                if ((away < u.Post + room && up < u.Top + room) || (away < u.Crown + room && up > u.Low - room && up < u.Top + room)) return true;
            }
            return false;
        }

        /// <summary>Whether a tree, a post, a stall or a spray of the wood covers the line between two points.</summary>
        private static bool BehindUpright(Vector3 from, Vector3 to)
        {
            Vector3 way = to - from;
            foreach (Upright u in Uprights)
            {
                if (Through(u.Post, 0f, u.Top) || (u.Crown > 0f && Through(u.Crown, u.Low, u.Top))) return true;

                bool Through(float radius, float low, float top)
                {
                    float a = way.x * way.x + way.z * way.z, dx = from.x - u.Foot.x, dz = from.z - u.Foot.z;
                    float c = dx * dx + dz * dz - radius * radius, enter = 0f, leave = 1f;
                    if (a > 1e-6f)
                    {
                        float b = dx * way.x + dz * way.z, root = b * b - a * c;
                        if (root <= 0f) return false;
                        root = Mathf.Sqrt(root);
                        enter = Mathf.Max(0f, (-b - root) / a);
                        leave = Mathf.Min(1f, (-b + root) / a);
                        if (enter >= leave) return false;
                    }
                    else if (c > 0f) return false;
                    float first = from.y + way.y * enter - u.Foot.y, last = from.y + way.y * leave - u.Foot.y;
                    return Mathf.Max(first, last) > low && Mathf.Min(first, last) < top;
                }
            }
            foreach (Vector4 leaf in Leaves)
            {
                Vector3 off = (Vector3)leaf - from;
                if ((off - way * Mathf.Clamp01(Vector3.Dot(off, way) / Mathf.Max(1e-6f, way.sqrMagnitude))).sqrMagnitude < leaf.w * leaf.w) return true;
            }
            return false;
        }

        /// <summary>Nothing between the lens and what it looks at, up to a hand's breadth before it.</summary>
        private static bool Sees(Vector3 eye, Vector3 point)
        {
            Vector3 way = point - eye;
            float far = way.magnitude;
            Vector3 end = eye + way * Mathf.Max(0f, 1f - 0.3f / Mathf.Max(0.3f, far));
            return !Physics.Linecast(eye, end, ViewMask, QueryTriggerInteraction.Ignore) && !BehindUpright(eye, end);
        }

        /// <summary>How much of the picture is open for the first few metres (0..1): no leaves, post or wall right in front of the lens.</summary>
        private static float Openness(Vector3 eye, Vector3 at, float fov)
        {
            Quaternion look = Quaternion.LookRotation(at - eye);
            float up = fov * 0.4f, aside = Mathf.Atan(Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * 1.6f) * Mathf.Rad2Deg;
            int open = 0;
            for (int i = 0; i < 15; i++)
            {
                Vector3 way = look * Quaternion.Euler(-up * (i / 5) * 0.5f, aside * (i % 5 - 2) * 0.5f, 0f) * Vector3.forward;
                Vector3 end = eye + way * 7f;
                if (!Physics.Linecast(eye, end, ViewMask, QueryTriggerInteraction.Ignore) && !BehindUpright(eye, end)) open++;
            }
            return open / 15f;
        }

        /// <summary>
        /// A place for the camera about <paramref name="distance"/> from a subject and <paramref name="height"/> above the ground,
        /// outside walls, trees and posts, from which it has as many of the points in the picture as it can. It stands towards
        /// <paramref name="bearing"/> from the subject, or as near to that as is any good; NaN if any side will do.
        /// </summary>
        private static Vector3 EyeFor(GameController gc, Vector3 subject, IReadOnlyList<Vector3> points, float distance, float height, float bearing, float fov, out int seen)
        {
            FindUprights(gc, subject, distance * 1.4f + 12f);
            Vector3 best = Ground(gc, subject + Quaternion.Euler(0f, float.IsNaN(bearing) ? 0f : bearing, 0f) * Vector3.forward * distance) + Vector3.up * height;
            float most = float.MinValue, half = Mathf.Atan(Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * 1.6f) * Mathf.Rad2Deg;
            seen = 0;
            for (int turn = 0; turn < 24; turn++)
                for (int ring = 0; ring < 4; ring++)
                {
                    float off = (turn + 1) / 2 * 15f * (turn % 2 == 0 ? 1f : -1f), far = distance * (ring == 0 ? 1f : ring == 1 ? 0.8f : ring == 2 ? 1.2f : 0.62f);
                    Vector3 eye = Ground(gc, subject + Quaternion.Euler(0f, (float.IsNaN(bearing) ? 0f : bearing) + off, 0f) * Vector3.forward * far) + Vector3.up * height;
                    if (Physics.CheckSphere(eye, 0.45f, ViewMask, QueryTriggerInteraction.Ignore) || AmongUprights(eye, 0.6f)) continue;
                    if (Bystander.Exists(b => Flat(b - eye).magnitude < 2.6f && Flat(b - subject).magnitude > 1f)) continue;
                    // Inside a house a camera touches nothing either: it must be under the open sky.
                    if (Physics.Raycast(eye, Vector3.up, 60f, ViewMask, QueryTriggerInteraction.Ignore)) continue;
                    int visible = 0;
                    Vector3 ahead = Flat(subject - eye);
                    foreach (Vector3 p in points)
                        if (Vector3.Angle(ahead, Flat(p - eye)) < half && Sees(eye, p)) visible++;
                    float worth = 4f * visible / Mathf.Max(1, points.Count) + 2f * Openness(eye, subject, fov) - ring * 0.15f - (float.IsNaN(bearing) ? 0f : Mathf.Abs(off) / 120f);
                    // A wall at the photographer's elbow, or a post before the middle of the picture, spoils more than it shows.
                    if (Physics.CheckSphere(eye, 2.2f, ViewMask & ~(1 << Layers.Terrain), QueryTriggerInteraction.Ignore)) worth -= 1f;
                    if (!Sees(eye, subject)) worth -= 1.5f;
                    if (worth <= most) continue;
                    most = worth;
                    best = eye;
                    seen = visible;
                }
            return best;
        }

        /// <summary>The same for one thing, seen from <paramref name="bearing"/> if possible.</summary>
        private static Vector3 EyeFor(GameController gc, Vector3 subject, float distance, float height, float bearing, float fov = 50f) =>
            EyeFor(gc, subject, new[] { subject }, distance, height, bearing, fov, out _);

        /// <summary>The places in a room where a person fits: on its floor, not on or in the furniture.</summary>
        private static List<Vector3> StandsIn(PlacedPlan house, PlanRoom room)
        {
            var free = new List<Vector3>();
            for (float x = Mathf.Min(room.X0, room.X1) + 0.45f; x <= Mathf.Max(room.X0, room.X1) - 0.45f; x += 0.25f)
                for (float z = Mathf.Min(room.Z0, room.Z1) + 0.45f; z <= Mathf.Max(room.Z0, room.Z1) - 0.45f; z += 0.25f)
                {
                    Vector3 p = house.ToWorld(x, z, room.Floor).ToUnity() + Vector3.up * 0.05f;
                    if (!Physics.CheckCapsule(p + Vector3.up * 0.45f, p + Vector3.up * 1.6f, 0.3f, ViewMask, QueryTriggerInteraction.Ignore)) free.Add(p);
                }
            return free;
        }

        /// <summary>
        /// A place for the camera inside the room its subject is in, where <see cref="EyeFor(GameController, Vector3, float, float, float, float)"/>
        /// finds none: about <paramref name="distance"/> away and <paramref name="height"/> above the floor, towards
        /// <paramref name="bearing"/> if it sees the points from there.
        /// </summary>
        private static Vector3 RoomEye(PlacedPlan house, PlanRoom room, Vector3 subject, IReadOnlyList<Vector3> points, float distance, float height, float bearing)
        {
            // No tree stands in a house.
            Uprights.Clear();
            Vector3 towards = Quaternion.Euler(0f, bearing, 0f) * Vector3.forward, best = subject + Vector3.up * height;
            float most = float.MinValue;
            for (float x = Mathf.Min(room.X0, room.X1) + 0.3f; x <= Mathf.Max(room.X0, room.X1) - 0.3f; x += 0.2f)
                for (float z = Mathf.Min(room.Z0, room.Z1) + 0.3f; z <= Mathf.Max(room.Z0, room.Z1) - 0.3f; z += 0.2f)
                {
                    Vector3 eye = house.ToWorld(x, z, room.Floor).ToUnity() + Vector3.up * height, from = Flat(eye - subject);
                    if (from.magnitude < 0.9f || Physics.CheckSphere(eye, 0.22f, ViewMask, QueryTriggerInteraction.Ignore)) continue;
                    int visible = 0;
                    foreach (Vector3 p in points)
                        if (Sees(eye, p)) visible++;
                    float worth = 4f * visible / Mathf.Max(1, points.Count) - Mathf.Abs(from.magnitude - distance) - Vector3.Angle(from, towards) / 60f;
                    if (worth <= most) continue;
                    most = worth;
                    best = eye;
                }
            return best;
        }

        /// <summary>
        /// Whether the shoulder camera of a survivor who stands at <paramref name="p"/> looking at <paramref name="target"/> hangs in
        /// the open, and no tree or post is between it and the target.
        /// </summary>
        private static bool ShoulderClear(Vector3 p, Vector3 target)
        {
            Vector3 ahead = Flat(target - p).normalized, neck = p + Vector3.up * 1.7f;
            if (ahead == Vector3.zero) return true;
            Vector3 eye = p + Vector3.up * 2.8f - ahead * 4.1f + Vector3.Cross(Vector3.up, ahead) * 0.55f;
            return !AmongUprights(p + Vector3.up, 0.4f) && !AmongUprights(eye, 0.3f) && !BehindUpright(eye, target) &&
                !Physics.CheckSphere(eye, 0.3f, ViewMask, QueryTriggerInteraction.Ignore) && !Physics.Linecast(neck, eye, ViewMask, QueryTriggerInteraction.Ignore);
        }

        /// <summary>
        /// The nearest spot to <paramref name="position"/>, at most <paramref name="room"/> metres away, where the survivor fits and the
        /// camera behind them has a clear view of the target; the position itself if there is none.
        /// </summary>
        private static Vector3 ClearStand(GameController gc, Vector3 position, Vector3 target, float room)
        {
            FindUprights(gc, position, room + Mathf.Min(80f, Vector3.Distance(position, target)) + 8f);
            for (float d = 0f; d <= room; d += 1f)
                for (int i = 0; i < (d == 0f ? 1 : 12); i++)
                {
                    Vector3 p = Ground(gc, position + Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * d);
                    if (Physics.CheckCapsule(p + Vector3.up * 0.45f, p + Vector3.up * 1.6f, 0.35f, ViewMask & ~(1 << Layers.Terrain), QueryTriggerInteraction.Ignore)) continue;
                    if (ShoulderClear(p, target) && Sees(p + Vector3.up * 2.2f, target + Vector3.up)) return p;
                }
            return position;
        }

        /// <summary>
        /// The largest group among some points: those within <paramref name="reach"/> of the one with the most neighbours, and
        /// their middle.
        /// </summary>
        private static List<Vector3> GroupIn(List<Vector3> points, float reach, out Vector3 middle)
        {
            var best = new List<Vector3>();
            foreach (Vector3 p in points)
            {
                List<Vector3> near = points.FindAll(o => Vector3.Distance(o, p) < reach);
                if (near.Count > best.Count) best = near;
            }
            middle = Vector3.zero;
            foreach (Vector3 p in best) middle += p / best.Count;
            return best;
        }

        /// <summary>
        /// Takes the camera off the survivor's shoulder, and the survivor and the instruments off the screen, for pictures of the
        /// world itself; and puts them back. At the wheel the survivor stays: a car that drives with nobody in it is no picture of it.
        /// </summary>
        private static void Film(GameController gc, bool on)
        {
            gc.Player.Rig.SetVisible(!on || gc.Player.Vehicle != null);
            gc.CameraRig.Camera.GetComponent<Unity.Cinemachine.CinemachineBrain>().enabled = !on;
            gc.Ui.Hud.Root.visible = gc.Ui.OverlayLayer.parent.visible = !on;
        }

        /// <summary>
        /// Films a thing in the world: takes the camera off the shoulder and hangs it where <see cref="EyeFor(GameController, Vector3, IReadOnlyList{Vector3}, float, float, float, float, out int)"/>
        /// sees most of the points that have to be in the picture. Ends with <see cref="Film"/> off. <paramref name="inTheWood"/>: trees
        /// stand round it, whose leaves do not give way to a camera off the shoulder; it looks for a gap between them.
        /// </summary>
        private void FilmAt(GameController gc, Vector3 subject, IReadOnlyList<Vector3> points, float distance, float height, float bearing, float fov, string what, bool inTheWood = false)
        {
            Film(gc, true);
            Leaves.Clear();
            if (inTheWood) gc.Woods?.AddSprays(Leaves, subject, distance * 1.2f + 7f, subject.y + 5f);
            PlaceCamera(gc, EyeFor(gc, subject, points, distance, height, bearing, fov, out int seen), subject, fov);
            Leaves.Clear();
            if (seen * 2 < points.Count) Line($"{what}: only {seen} of {points.Count} points of it are in clear view");
        }

        /// <summary>A little over a structure that stands in the world.</summary>
        private static Vector3 Over(GameController gc, Structure st, float by = 0.35f) => st.Position.ToUnity() + Vector3.up * (gc.Session.Content.Building(st.DefId).SizeY + by);

        /// <summary>
        /// A stroke of lightning that came down on a structure, in a picture that has the whole of it and the sky over it: the same
        /// stroke is shown once more when the camera hangs, and does nothing else.
        /// </summary>
        private IEnumerator FilmStroke(GameController gc, LightningStruck stroke, string capture)
        {
            Structure st = gc.Session.World.Structures[stroke.StructureId];
            Vector3 foot = st.Position.ToUnity(), top = Over(gc, st), middle = Vector3.Lerp(foot, top, 0.5f);
            float high = top.y - foot.y;
            // From far enough to have the tip well inside the picture, and as much again of the sky.
            FilmAt(gc, middle + Vector3.up * (high * 0.3f + 1f), new[] { top, middle + Vector3.up * high * 0.2f }, 6f + high * 1.6f, 1.7f, float.NaN, 62f, capture, inTheWood: true);
            yield return null;
            // Its light on the clouds and the ground follows in the next frame, while time all but stands still.
            Time.timeScale = 0.01f;
            gc.Session.Events.Publish(stroke);
            yield return null;
            yield return Still(capture);
            Film(gc, false);
        }

        /// <summary>Everybody who runs from the infected within <paramref name="reach"/> of a place: where they are and where they are going.</summary>
        private static List<(Vector3 At, Vector3 To)> Runners(GameController gc, Vec3 heart, float reach)
        {
            GameSession s = gc.Session;
            var found = new List<(Vector3, Vector3)>();
            foreach (StreetPerson p in s.Traffic.People)
                if (p.Mood == StreetMood.Flee && p.Path.Count > 0 && Vec3.DistanceXZ(p.At, heart) < reach) found.Add((s.World.Layout.Ground(p.At.X, p.At.Z).ToUnity(), p.Path[0].ToUnity()));
            foreach (Afterfall.Domain.Colony.ColonistState c in s.World.Colonists.Values)
                if (c.HasMoveTarget && s.World.Outbreak.Scared.ContainsKey(c.Id.Value) && Vec3.DistanceXZ(c.Position, heart) < reach) found.Add((c.Position.ToUnity(), c.MoveTarget.ToUnity()));
            return found;
        }

        /// <summary>Puts the camera in front of the largest group of people running, so that they come towards it.</summary>
        private static int FilmRunners(GameController gc, Vec3 heart)
        {
            List<(Vector3 At, Vector3 To)> all = Runners(gc, heart, 55f);
            List<Vector3> group = GroupIn(all.ConvertAll(r => r.At + Vector3.up * 1.2f), 13f, out Vector3 middle);
            if (group.Count == 0) return 0;
            Vector3 way = Vector3.zero;
            foreach ((Vector3 at, Vector3 to) in all)
                if (group.Contains(at + Vector3.up * 1.2f)) way += Flat(to - at).normalized;
            float bearing = way.sqrMagnitude < 0.01f ? float.NaN : Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
            PlaceCamera(gc, EyeFor(gc, middle, group, 8.5f, 1.6f, bearing, 55f, out int seen), middle, 55f);
            return seen;
        }

        /// <summary>
        /// Hangs the camera somewhere in the world while <see cref="Film"/> is on. The places are the world's own: the scene's
        /// origin moves with the survivor.
        /// </summary>
        private static void PlaceCamera(GameController gc, Vec3 eye, Vec3 at, float fov) => PlaceCamera(gc, eye.ToUnity(), at.ToUnity(), fov);

        private static void PlaceCamera(GameController gc, Vector3 eye, Vector3 at, float fov)
        {
            Camera camera = gc.CameraRig.Camera;
            camera.transform.position = eye;
            camera.transform.LookAt(at);
            camera.fieldOfView = fov;
        }
    }
}
