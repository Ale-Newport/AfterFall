using System;
using System.Numerics;
using Afterfall.Domain.Vehicles;
using Afterfall.Presentation.Art;

namespace Afterfall.Presentation
{
    /// <summary>Which part of a vehicle lies at a point of it, by the measures of its model: what the survivor does there follows from it.</summary>
    public static class CarZones
    {
        /// <summary>How far from the middle of the filler one still aims at it.</summary>
        private const float Filler = 0.26f, OpenFiller = 0.3f;

        /// <summary>The part at a point in the vehicle's frame; <paramref name="open"/> has a bit for every door that stands open, <paramref name="door"/> is -1 unless it is one.</summary>
        public static VehiclePart At(CarFigures f, bool atv, Vector3 p, int open, out int door)
        {
            door = -1;
            // An open door sticks out from the side: aiming at it means that door.
            for (int i = 0; i < f.Doors.Length; i++)
            {
                CarDoor d = f.Doors[i];
                if ((open & 1 << i) == 0 || p.X * d.Side < f.Side + 0.04f) continue;
                if (p.Z <= d.Back - 0.35f || p.Z >= d.Front + 0.1f || p.Y <= 0.2f) continue;
                door = i;
                return VehiclePart.Door;
            }
            if (Vector3.Distance(p, f.Filler) < (atv ? OpenFiller : Filler)) return VehiclePart.FuelFiller;
            if (atv) return p.Z < -0.55f || p.Z > 0.62f ? VehiclePart.Trunk : VehiclePart.Seat;
            if (p.Z > f.BonnetBack && p.Y > f.BonnetLow || p.Z > f.Nose - 0.25f) return VehiclePart.Hood;
            if (p.Z < f.LidFront && p.Y > f.LidLow || p.Z < f.Tail + 0.25f) return VehiclePart.Trunk;
            if (MathF.Abs(p.X) <= f.Side * 0.6f) return VehiclePart.Body;
            for (int i = 0; i < f.Doors.Length; i++)
            {
                CarDoor d = f.Doors[i];
                if (p.X * d.Side < 0f || p.Z < d.Back || p.Z > d.Front) continue;
                door = i;
                // High on a side whose front door is open: reaching into the cabin.
                if ((open & 1 << i) != 0 && p.Y > d.Belt - 0.04f && i < 2) return i == 0 ? VehiclePart.Seat : VehiclePart.Glovebox;
                return VehiclePart.Door;
            }
            return VehiclePart.Body;
        }
    }
}
