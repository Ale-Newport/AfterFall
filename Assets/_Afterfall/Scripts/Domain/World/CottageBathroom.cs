using System;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    /// <summary>The west bay of an 8 by 6 m cottage, in the local frame of the shell.</summary>
    public static class CottageBathroom
    {
        public const float WallX = -1.73f, DoorZ = .86f, Opening = 1.6f;
        public const float SinkX = -3.46f, SinkZ = 2.13f;
        public const float ToiletX = -3.38f, ToiletZ = 1.07f;
        public const float ShowerX = -3.23f, ShowerZ = -.05f, Tray = .96f;

        public static string Key(PropPlacement house) =>
            $"bath:{(int)Math.Round(house.Position.X)}_{(int)Math.Round(house.Position.Z)}";

        internal static void Fit(ChunkContent owner, PropPlacement house)
        {
            house.InteriorRevision = 3;
            string key = Key(house);
            void Fixture(string slot, string id, float x, float z, string loot)
            {
                owner.Fixtures.Add(new FixtureSeed
                {
                    Key = $"{key}:{slot}", DefId = id, PoiId = house.PoiId, LootTable = loot,
                    Position = house.Position + WorldGenerator.Rotate(new Vec3(x, .1f, z), house.Yaw),
                    Yaw = house.Yaw + 90f
                });
            }
            Fixture("door", "door_interior", WallX, DoorZ, "");
            Fixture("basin", "loot_sink", SinkX, SinkZ, "bathroom");
        }
    }
}
