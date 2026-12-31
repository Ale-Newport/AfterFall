using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    internal static partial class PlanBuilder
    {
        // A person facing the sign sees the wall ahead at the top and the space
        // behind them at the bottom. Never rotate or mirror the cached building plan.
        internal static Vector2 GuidePosition(Vector3 point, Vector3 face)
        {
            return new Vector2(Vector3.Dot(point, Vector3.Cross(face, Vector3.up)), -Vector3.Dot(point, face));
        }

        internal static void FloorGuide(PlanKit kit, BuildingPlan p, int floor, Vector3 at, Vector3 face)
        {
            Vector3 right = Vector3.Cross(face, Vector3.up);
            Vector3 Point(float x, float y, float depth) => at + right * x + Vector3.up * y + face * depth;
            MeshBuilder map = kit[Mat(Art.Surface.Plain, Color.white)];
            Vector2 size = GuidePosition(new Vector3(p.Width, 0, p.Depth), face);
            float scale = Mathf.Min(.965f / Mathf.Abs(size.x), .773f / Mathf.Abs(size.y));
            Vector2 Project(Vector3 point) => new Vector2(.175f, 1.91f) + GuidePosition(point, face) * scale;
            void Bar(Color c, float x, float y, float w, float h, float depth)
            {
                map.Color = c;
                Vector3 a = right * (w * .5f), b = Vector3.up * (h * .5f), m = Point(x, y, depth);
                map.Quad(m + a - b, m - a - b, m - a + b, m + a + b);
            }

            map.Color = Ink;
            map.Box(Point(0, 1.91f, .022f), new Vector3(1.472f, 1.012f, .044f), Quaternion.LookRotation(face));
            Bar(Paper, 0, 1.91f, 1.428f, .965f, .047f);
            Bar(Ink, -.533f, 1.91f, .343f, .948f, .049f);
            Lettering(map, "FLOOR", Point(-.533f, 2.273f, .052f), face, .068f);
            Lettering(map, AddressWords.Floor(floor), Point(-.533f, 2.085f, .052f), face, .148f, Sun);
            Color green = new Color(.123f, .451f, .362f);
            Bar(Rust, -.632f, 1.871f, .072f, .072f, .051f);
            Lettering(map, "HERE", Point(-.49f, 1.87f, .052f), face, .047f);

            foreach (PlanWall wall in p.Walls)
            {
                if (wall.Floor != floor) continue;
                Vector2 a = Project(new Vector3(wall.X0, 0, wall.Z0)), b = Project(new Vector3(wall.X1, 0, wall.Z1));
                bool along = Mathf.Abs(a.x - b.x) > Mathf.Abs(a.y - b.y);
                float pen = wall.Exterior ? .014f : .008f;
                void Stroke(Color color, Vector2 center, float length, float thickness, float depth)
                {
                    Bar(color, center.x, center.y, along ? length : thickness, along ? thickness : length, depth);
                }
                Stroke(Ink, (a + b) * .5f, wall.Length * scale + pen, pen, .051f);
                foreach (PlanOpening opening in wall.Openings)
                {
                    // Door centers are measured from the smaller world coordinate,
                    // including the two faces on which the diagram reads in reverse.
                    if (opening.Kind != PlanOpeningKind.Door) continue;
                    float x = Mathf.Min(wall.X0, wall.X1), z = Mathf.Min(wall.Z0, wall.Z1);
                    if (wall.AlongX) x += opening.Center;
                    else z += opening.Center;
                    Stroke(Paper, Project(new Vector3(x, 0, z)), opening.Width * scale, pen + .002f, .054f);
                }
            }

            bool stairs = false;
            foreach (PlanStair stair in p.Stairs)
            {
                if (stair.FromFloor != floor && stair.FromFloor + 1 != floor) continue;
                Vector2 a = Project(new Vector3(stair.X0, 0, stair.ZStart)), b = Project(new Vector3(stair.X1, 0, stair.ZEnd));
                Bar(green, (a.x + b.x) * .5f, (a.y + b.y) * .5f, Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y), .056f);
                stairs = true;
            }
            if (stairs)
            {
                Bar(green, -.632f, 1.672f, .072f, .072f, .051f);
                Lettering(map, "STAIRS", Point(-.49f, 1.672f, .052f), face, .039f);
            }
            Vector2 here = Project(at + face * .42f);
            Bar(Paper, here.x, here.y, .057f, .057f, .058f);
            Bar(Rust, here.x, here.y, .044f, .044f, .06f);
            map.Color = Color.white;
        }
    }
}
