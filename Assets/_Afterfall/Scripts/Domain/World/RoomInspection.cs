using System;
using System.Collections.Generic;

namespace Afterfall.Domain.World
{
    /// <summary>Reconstruct the furniture reservations from a finished room independently of fitting order.</summary>
    public static class RoomInspection
    {
        public static List<string> Check(BuildingPlan plan, PlanRoom room)
        {
            var issues = new List<string>();
            if (room.Function.Length == 0) return issues;
            var items = new List<(string Id, FurnitureBox Body, FurnitureBox Access, bool Use)>();
            bool Contains(int floor, float x, float z) =>
                floor == room.Floor && x >= room.X0 && x <= room.X1 && z >= room.Z0 && z <= room.Z1;
            void Inspect(string id, float x, float z, float yaw)
            {
                var (width, depth) = FurnitureBox.Dimensions(id);
                int side = (int)Math.Round(yaw / 90) & 3;
                var body = FurnitureBox.Body(x, z, width, depth, side);
                var access = body.Approach(side);
                bool use = id != "tv" && id != "nightstand" && id != "plant" && id != "planter" && id != "pillar";
                if (!body.Inside(room, .09f)) issues.Add(id + " outside");
                if (use && !access.Inside(room, .08f)) issues.Add(id + " no approach");
                foreach (var other in items)
                {
                    if (body.Hits(other.Body)) issues.Add(id + " overlaps " + other.Id);
                    if ((use && access.Hits(other.Body)) || (other.Use && other.Access.Hits(body)))
                        issues.Add(id + " approach blocked by " + other.Id);
                }
                items.Add((id, body, access, use));
            }
            foreach (var fx in plan.Fixtures)
                if (Contains(fx.Floor, fx.X, fx.Z) && !fx.DefId.StartsWith("door", StringComparison.Ordinal))
                    Inspect(fx.DefId, fx.X, fx.Z, fx.Yaw);
            foreach (var decor in plan.Decor)
                if (Contains(decor.Floor, decor.X, decor.Z) && decor.TryBody(out _))
                    Inspect(decor.Kind, decor.X, decor.Z, decor.Yaw);
            foreach (var wall in plan.Walls)
            {
                if (wall.Floor != room.Floor) continue;
                foreach (var opening in wall.Openings)
                {
                    if (opening.Kind != PlanOpeningKind.Door) continue;
                    var swing = FurnitureBox.Door(wall, opening);
                    foreach (var item in items)
                        if (swing.Hits(item.Body)) issues.Add(item.Id + " in door");
                }
            }
            bool Has(string id)
            {
                foreach (var piece in items)
                    if (piece.Id == id) return true;
                return false;
            }
            void Need(string first, string alternate = null)
            {
                if (!Has(first) && !Has(alternate)) issues.Add("missing " + first);
            }
            switch (room.Function)
            {
                case "suite":
                    if (items.Count == 0) issues.Add("empty suite");
                    break;
                case "warehouse": Need("loot_toolbox"); Need("loot_crate"); break;
                case "nave": Need("pew"); Need("altar"); break;
                case "lobby": Need("loot_counter"); Need("bench", "sofa"); break;
                case "office": Need("loot_desk"); Need("loot_locker"); Need("armchair"); break;
                case "shop": Need("loot_counter"); Need("loot_shelf"); Need("loot_crate"); break;
                case "café": Need("loot_counter"); Need("dining"); Need("stove"); Need("loot_sink"); Need("loot_fridge"); break;
                case "main bedroom":
                case "bedroom":
                case "hotel room":
                    Need("bed_double", "bed");
                    Need("loot_wardrobe", "loot_drawers");
                    break;
                case "cloakroom":
                    Need("toilet");
                    Need("loot_sink");
                    break;
                case "bathroom":
                    Need("toilet");
                    Need("loot_sink");
                    Need("bathtub", "shower");
                    break;
                case "dressing room":
                    Need("loot_wardrobe");
                    Need("loot_drawers");
                    break;
                case "dining room": Need("dining"); break;
                case "kitchen":
                case "kitchen-diner":
                case "living kitchen":
                case "studio":
                    if (room.Function == "studio") Need("bed", "bed_double");
                    Need("stove");
                    Need("loot_fridge");
                    Need("loot_sink");
                    Need("loot_cabinet");
                    if (room.Function == "living kitchen") Need("sofa", "armchair");
                    break;
                case "front room": Need("sofa", "armchair"); break;
                case "study": Need("loot_desk"); break;
                case "utility": Need("washer"); break;
            }
            return issues;
        }
    }
}
