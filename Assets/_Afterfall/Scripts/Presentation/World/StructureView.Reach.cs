using Afterfall.Domain.Items;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>Where a hand takes something kept in a piece of furniture, and where one stands for it (<see cref="FurnitureReach"/>).</summary>
    public sealed partial class StructureView
    {
        // The piece from the backpack that stands here, if it is one.
        private ItemDefinition _setDown;

        private FurnitureFigures Figures => FurnitureFigures.Of(Def, _setDown);

        /// <summary>
        /// Where a hand takes something kept in this piece of furniture, from <paramref name="from"/>, worked out on its footprint
        /// (furniture is modelled about its base centre, the front toward +z): on its top, 14 cm in from the edge nearest the
        /// survivor, for a table, counter, desk, sink or crate; for a tall one at its front about a meter up, in between open
        /// shelves or at the doors before them.
        /// </summary>
        public Vector3 TakePoint(Vector3 from)
        {
            FurnitureFigures f = Figures;
            return Out(f.FromFront ? FurnitureReach.AtFront(f, In(from)) : FurnitureReach.OnTop(f, In(from)));
        }

        /// <summary>A tall piece, or one on a wall: a hand gets at what is in it only from before its front.</summary>
        internal bool FromFront => Figures.FromFront;

        /// <summary>Whether the arms of somebody at <paramref name="from"/> get to <paramref name="hand"/> and through no side of the piece.</summary>
        internal bool Gets(Vector3 from, Vector3 hand) => FurnitureReach.Gets(Figures, In(from), In(hand));

        /// <summary>The nearest place on the outside of the piece, for a hand that does not get to its front.</summary>
        internal Vector3 Outside(Vector3 from) => Out(FurnitureReach.Outside(Figures, In(from)));

        /// <summary>One of three places at the front, the spot to stand for it, and in <paramref name="into"/> the ways there round the piece.</summary>
        internal int WaysBefore(Vector3 from, int choice, FurnitureReach.Way[] into, out Vector3 hand, out Vector3 spot)
        {
            FurnitureFigures f = Figures;
            System.Numerics.Vector3 at = FurnitureReach.AtFront(f, In(from), choice), stand = FurnitureReach.Stand(f, at);
            hand = Out(at);
            spot = Out(stand);
            return FurnitureReach.Ways(f, In(from), stand, into);
        }

        /// <summary>A place given in the piece's own space, in the world.</summary>
        internal Vector3 Out(System.Numerics.Vector3 local) => transform.TransformPoint(local.Local());

        private System.Numerics.Vector3 In(Vector3 world) => transform.InverseTransformPoint(world).ToNumerics();
    }
}
