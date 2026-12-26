using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    // What stands and lies along the streets: the edge of the pavements, lights and lanes, the oaks beside a road, and the
    // posts of a filling station (in the valley, where there is one with a canopy).
    public sealed partial class AutoTour
    {
        private IEnumerator StreetEdgesScene(GameController gc)
        {
            WorldLayout layout = gc.Session.World.Layout;
            Vector3 On(float x, float z, float up) => layout.Ground(x, z).ToUnity() + Vector3.up * up;
            gc.Session.Weather.Hold(WeatherKind.Clear);
            SkipTo(gc, 12.5);
            if (!gc.Session.World.Settings.HasHillside())
            {
                yield return PumpPosts(gc);
                yield break;
            }

            yield return Visit(gc, On(1003f, 3625f, 0f), "the streets around the start");
            yield return Until(() => gc.Streets.Settled, 60f);
            Aim(gc, On(1012f, 3611f, 1.7f), On(1025f, 3639f, 0f), 61f);
            yield return Seconds(2f);
            yield return Capture("edges_1_along_the_pavement");
            Aim(gc, On(998f, 3619f, 1.7f), On(998f, 3668f, 0.6f), 40f);
            yield return Seconds(1f);
            yield return Capture("edges_2_the_far_kerb");
            Aim(gc, On(1001f, 3606f, 34f), On(1028f, 3640f, 0f), 55f);
            yield return Seconds(1f);
            yield return Capture("edges_3_from_above");

            // The light for people on foot, waiting and walking.
            Vec3 here = new Vec3(1003f, 0f, 3625f);
            StreetTraffic.District area = gc.Session.Traffic.Nearby.Where(d => d.WalkPosted).OrderBy(d => Vec3.DistanceXZ(d.A, here)).FirstOrDefault();
            Check(area != null, "A crossing with lights near the start");
            if (area != null)
            {
                Vec3 over = (area.B - area.A).Normalized, lamp = area.Posts[area.Posts.Length - 2], eye = lamp + over * 3.4f;
                Aim(gc, On(eye.X, eye.Z, 1.8f), On(lamp.X, lamp.Z, 1.7f), 38f);
                yield return Until(() => area.WalkLit, 90f);
                yield return Seconds(1f);
                Check(area.WalkLit, "People on foot may walk");
                yield return Capture("edges_4_walk");
                yield return Until(() => !area.WalkLit && !NorthbridgeJunction.Clearing(gc.Session.Now + area.Offset), 90f);
                yield return Seconds(1f);
                Check(!area.WalkLit, "People on foot have to wait");
                yield return Capture("edges_5_wait");
            }

            // Where only lanes meet: no post and no stop line in the grass.
            StreetTraffic.District lanes = gc.Session.Traffic.Nearby.Where(d => !d.WalkPosted).OrderBy(d => Vec3.DistanceXZ(d.A, here)).FirstOrDefault();
            Check(lanes != null && lanes.Posts.Length == 0, "Lanes meet near the start, without any post");
            if (lanes != null)
            {
                Vec3 node = lanes.Nodes[0];
                Vector3 at = On(node.X, node.Z, 0f);
                Aim(gc, at + new Vector3(13f, 5f, -13f), at + Vector3.up * 0.6f, 60f);
                yield return Seconds(1f);
                yield return Capture("edges_6_where_lanes_meet");
            }
            PropPlacement home = layout.EnsureChunk(WorldLayout.ChunkOf(952), WorldLayout.ChunkOf(3657)).Blocks
                .OrderBy(b => (b.Position.X - 952f) * (b.Position.X - 952f) + (b.Position.Z - 3657f) * (b.Position.Z - 3657f)).First();
            PlacedPlan house = BuildingPlans.PlaceCityBlock(home);
            float hx = house.Plan.Width * 0.5f, hz = house.Plan.Depth * 0.5f;
            Vector3 Beside(float x, float z, float up)
            {
                Vec3 p = house.ToWorld(x, z, 0);
                return On(p.X, p.Z, up);
            }
            Aim(gc, Beside(hx + 8f, hz + 9f, 1.75f), Beside(-hx - 16f, hz + 1f, 3.2f), 61f);
            yield return Seconds(2f);
            yield return Capture("edges_7_residential_lane");

            yield return RoadsideOaks(gc);
        }

        /// <summary>The nearest and broadest oaks beside the country road, from the lane they stand at.</summary>
        private IEnumerator RoadsideOaks(GameController gc)
        {
            WorldState w = gc.Session.World;
            WorldLayout layout = w.Layout;
            Lane lane = CountryLane;
            yield return DrivingTo(gc, lane, "a country road");
            yield return Until(() => gc.Woods.Settled, 30f);
            Vec3 start = lane.At(gc, 4f).ToSim();
            var near = new List<int>();
            var oaks = new List<Plant>();
            Woodland.Tile tile = WoodlandRules.TileAt(w, start.X, start.Z);
            tile.Near(start.X, start.Z, 260f, near);
            foreach (int i in near)
                if (tile.Plants[i].Kind == Growth.Oak && layout.RoadWithin(tile.Plants[i].X, tile.Plants[i].Z, 8f)) oaks.Add(tile.Plants[i]);
            Check(oaks.Count > 0 && oaks.All(p => Woods.ModelAt(TreeKind.Oak, p.Position, layout) == WoodsKit.ModelOf(TreeKind.Oak, 1)), $"All {oaks.Count} oaks within 8 m of the road have their branches above it");
            int shot = 0;
            bool AtTheLane(Plant p)
            {
                Vector3 tree = p.Position.ToUnity();
                float along = lane.Along(tree);
                return along > 16f && along < lane.Length - 5f && Mathf.Abs(Vector3.Dot(tree - lane.At(gc, along), lane.Right)) < 12f;
            }
            foreach (Plant p in oaks.Where(AtTheLane).OrderByDescending(p => p.Scale).Take(2))
            {
                Vector3 tree = p.Position.ToUnity();
                float along = lane.Along(tree);
                Aim(gc, lane.At(gc, along - 15f) + Vector3.up * 1.7f, lane.At(gc, along) + Vector3.up * 2.6f, 60f);
                yield return Seconds(1.5f);
                yield return Capture("edges_8_oak_by_the_road_" + (++shot));
            }
        }

        /// <summary>The survivor walks into a post at the end of a pump island and stops there.</summary>
        private IEnumerator PumpPosts(GameController gc)
        {
            PropPlacement canopy = gc.Session.World.Layout.Props.FirstOrDefault(p => p.Kind == "canopy");
            Check(canopy != null, "The valley has a filling station with a canopy");
            if (canopy == null) yield break;
            Vector3 middle = canopy.Position.ToUnity();
            Quaternion turn = Quaternion.Euler(0f, canopy.Yaw, 0f);
            yield return Visit(gc, middle + turn * new Vector3(0f, 0f, 5f), "the filling station");
            var body = gc.Player.GetComponent<CharacterController>();
            for (int end = -1; end <= 1; end += 2)
            {
                Vector3 post = middle + turn * new Vector3(end * 4.35f, 0f, 0f), from = post + turn * new Vector3(end * 1.4f, 0f, 0f), way = (post - from).normalized;
                gc.Player.Teleport(Ground(gc, from));
                gc.Player.transform.rotation = Quaternion.LookRotation(way);
                yield return Seconds(0.6f);
                // Straight at it, a little further than it stands.
                for (int i = 0; i < 40; i++)
                {
                    body.Move(way * 0.05f + Vector3.down * 0.02f);
                    yield return null;
                }
                Vector3 apart = gc.Player.transform.position - post;
                apart.y = 0f;
                Check(apart.magnitude > 0.3f, $"The post at the end of the pump island stops the survivor {apart.magnitude:0.00} m from its middle");
                Aim(gc, post - way * 2.2f + Vector3.Cross(Vector3.up, way) * 2.4f + Vector3.up * 1.7f, post + Vector3.up * 0.8f, 55f);
                yield return Seconds(0.5f);
                yield return Capture("edges_9_pump_post_" + (end < 0 ? "a" : "b"));
            }
        }
    }
}
