using Afterfall.Services;

namespace Afterfall.Presentation
{
    // What is only named while the crosshair is on it.
    public sealed partial class GameController
    {
        /// <summary>Whether a key does anything at it (<see cref="OfferRules"/>).</summary>
        private bool Offers(IInteractable it)
        {
            switch (it)
            {
                case ResourceNodeView node: return OfferRules.Node(Session, node.Id);
                case StructureView thing: return OfferRules.Structure(Session, thing.Id);
                case GraveView grave: return OfferRules.Grave(grave.Grave.Kind);
                case CorpseView body: return OfferRules.Body(Session.World, body.Id);
                case ColonistView someone: return OfferRules.Colonist(Session.World, someone.Id);
                case StreetPedestrian walker: return !walker.Gone(this);
                default: return true;
            }
        }

        /// <summary>Whether X held at it takes it down, up or apart, and does not free a door or a lock.</summary>
        private bool TornDownAt(IInteractable it)
        {
            if (!(it is StructureView) && !(it is FittingView)) return false;
            HeldJob job = JobAt(it, false);
            return job == HeldJob.None || job == HeldJob.Furniture || job == HeldJob.Fitting;
        }
    }
}
