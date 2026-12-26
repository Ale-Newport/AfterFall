using Afterfall.Core;
using Afterfall.Domain.Items;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>The walls, floors and ceilings that hold smoke in, asked of the colliders of the world as it stands around the survivor.</summary>
    internal sealed class SmokeSpace : ISmokeSpace
    {
        /// <summary>How far below it is looked for a floor (m): from over a wall it has just climbed as well.</summary>
        private const float Down = 4.5f;

        private readonly GameController _gc;

        internal SmokeSpace(GameController gc) => _gc = gc;

        /// <summary>Rays cast since the game began (the tour asks what a cloud costs).</summary>
        internal int Rays { get; private set; }

        public float Way(Vec3 a, Vec3 b)
        {
            Vector3 from = a.ToUnity(), way = b.ToUnity() - from;
            float length = way.magnitude;
            Rays++;
            return length > 1e-4f && Physics.Raycast(from, way / length, out RaycastHit hit, length, Layers.SolidMask, QueryTriggerInteraction.Ignore) ? Mathf.Min(hit.distance / length, 0.999f) : 1f;
        }

        public void Column(Vec3 at, float up, out float floor, out float ceiling)
        {
            Vector3 from = at.ToUnity();
            Rays += 2;
            // The simulation counts in metres of the world, the colliders lie round Unity's origin.
            floor = Physics.Raycast(from, Vector3.down, out RaycastHit below, Down, Layers.SolidMask, QueryTriggerInteraction.Ignore) ? at.Y - below.distance : at.Y - Down;
            ceiling = Physics.Raycast(from, Vector3.up, out RaycastHit above, up, Layers.SolidMask, QueryTriggerInteraction.Ignore) ? at.Y + above.distance : at.Y + up;
        }

        public float Top(Vec3 from)
        {
            const float deep = 80f;
            Rays++;
            return Physics.Raycast(from.ToUnity(), Vector3.down, out RaycastHit hit, deep, Layers.SolidMask, QueryTriggerInteraction.Ignore) ? from.Y - hit.distance : from.Y - deep;
        }

        public bool Stands(Vec3 at) => _gc.IsWorldReadyAt(at.ToUnity())
            && (_gc.Chunks == null || _gc.Chunks.StandsAt(at)) && (_gc.CityBuildings == null || _gc.CityBuildings.StandsAt(at));
    }
}
