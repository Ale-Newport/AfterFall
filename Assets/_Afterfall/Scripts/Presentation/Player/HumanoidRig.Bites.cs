using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>What an infected leaves on somebody it had: blood on their own clothes from the neck down, and under them.</summary>
    public sealed partial class HumanoidRig
    {
        /// <summary>A body lies this long before blood has come through under it (seconds).</summary>
        private const float SeepSeconds = 1.1f;

        /// <summary>The tint of the clothes and the skin (<see cref="CharacterModels.TintOf"/>).</summary>
        private int _tint;

        private float _seeps;
        private bool _bitten, _pooled;

        /// <summary>The infected had them; the blood is on their clothes (<see cref="CharacterModels.ShowsBites"/>).</summary>
        public bool Bitten => _bitten;

        /// <summary>Stains the clothes with the blood of a bite in the neck, once and for good.</summary>
        public void Bite()
        {
            if (_bitten) return;
            _bitten = true;
            int stained = CharacterModels.Stained(_tint);
            if (stained == _tint) return;
            _tint = stained;
            CharacterModels.Retint(_renderers, ModelName, _shambling, _tint);
        }

        /// <summary>
        /// Somebody the infected had, for as long as they lie there: their clothes are stained, and in a while blood spreads under
        /// them. It does so as well under one who lay there already when they came into view.
        /// </summary>
        internal void BleedOut(BloodEffects blood, float dt)
        {
            Bite();
            _seeps += dt;
            if (_pooled || _seeps < SeepSeconds || blood == null) return;
            _pooled = blood.Pool(ChestPosition);
        }
    }
}
