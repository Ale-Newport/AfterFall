using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>Fire, smoke and blasts in the running game (<see cref="FireEffects"/>).</summary>
    public sealed partial class GameController
    {
        internal FireEffects Fires { get; private set; }

        partial void InitializeFire()
        {
            Fires = FireEffects.Create(this);
        }

        partial void UpdateFire() => Fires.Tick(Time.deltaTime);
    }
}
