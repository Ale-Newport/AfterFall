using Afterfall.Core;
using Afterfall.Domain.Events;

namespace Afterfall.Presentation
{
    // Everything heard: the radio at the wheel, and the marks of the tyres that squeal.
    public sealed partial class GameController
    {
        /// <summary>What the tyres of the survivor's car leave on the ground.</summary>
        public TyreMarks Tyres { get; private set; }

        partial void InitializeSound()
        {
            Tyres = TyreMarks.Create(this);
        }

        /// <summary>The next station on the radio the survivor carries.</summary>
        public OpResult TuneCarriedRadio()
        {
            OpResult r = Session.TurnCarriedRadio();
            if (r.Ok) Audio.Radio.Tune();
            return r;
        }

        partial void SoundKeys()
        {
            if (GameplayInputActive && Player.Vehicle != null && Input.Radio.WasPressedThisFrame()) TuneCarRadio();
        }

        /// <summary>The knob of the radio in the car the survivor sits in: off, then every station.</summary>
        public void TuneCarRadio()
        {
            OpResult r = Session.TurnCarRadio();
            if (r.Ok) Audio.Radio.Tune();
            Toast(r.Message, r.Ok ? Severity.Info : Severity.Warning);
        }
    }
}
