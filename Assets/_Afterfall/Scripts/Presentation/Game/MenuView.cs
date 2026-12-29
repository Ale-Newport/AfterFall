using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>Where the menu's camera and the survivor stand, in metres from the middle of Northbridge's central junction.</summary>
    public struct MenuView
    {
        public Vector3 From, To, LookAt;
        public Vector2 Survivor;
        public float Yaw, FieldOfView, Hour, Rain;

        /// <summary>
        /// Dusk after rain: the survivor on a corner, looking up the avenue at the lit windows. The camera stands before the corner's
        /// signal mast, which would fill a third of the picture, and so close behind him that the crossing's other post is out of it.
        /// It looks up no higher than leaves his shoes in the picture to the end of the way.
        /// </summary>
        public static MenuView Dusk => new MenuView
        {
            From = new Vector3(9.65f, 1.7f, -8.3f), To = new Vector3(9.55f, 1.82f, -7.75f), LookAt = new Vector3(-11.6f, 4f, 41.5f),
            Survivor = new Vector2(8.9f, -3.1f), Yaw = -28f, FieldOfView = 50f, Hour = 19.5f, Rain = 0.7f
        };

        /// <summary>The camera's place at a share of its way, 0 to 1.</summary>
        public Vector3 Eye(float t) => Vector3.Lerp(From, To, t);
    }
}
