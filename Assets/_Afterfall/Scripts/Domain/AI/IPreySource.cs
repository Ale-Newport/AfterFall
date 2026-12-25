using Afterfall.Core;

namespace Afterfall.Domain.AI
{
    /// <summary>
    /// People the infected may hunt who are not entities of the world: the walkers of the living city.
    /// The infected see them by the same rules as anyone else; the source keeps who and where they are.
    /// </summary>
    public interface IPreySource
    {
        /// <summary>The nearest living person within <paramref name="range"/> metres; <paramref name="key"/> is never negative.</summary>
        bool TryNearest(Vec3 from, float range, out int key, out Vec3 position);

        /// <summary>Where that person is now; false once they are gone, sheltered or down.</summary>
        bool TryLocate(int key, out Vec3 position);

        /// <summary>An infected landed a blow on them.</summary>
        void Strike(int key, EntityId by, float damage);
    }
}
