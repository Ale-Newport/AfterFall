using Afterfall.Domain.Colony;
using UnityEngine;

namespace Afterfall.Presentation
{
    // People with a name go in at a door and come out of one like everybody else in the street (StreetDoors). They themselves stay
    // where the world has them, on the step; for the moment it takes, only their body walks.
    public sealed partial class ColonistView
    {
        private StreetDoors.Passage _way;
        private Transform _doorstep;

        /// <summary>True as long as they are on their way through a door.</summary>
        private bool AtDoor(ColonistState c, bool hidden)
        {
            StreetDoors doors = _gc.Fleet != null ? _gc.Fleet.Doors : null;
            if (doors == null || c.Recruited)
            {
                LeaveDoor();
                return false;
            }
            if (_pivot == null)
            {
                _pivot = new GameObject("At a door").transform;
                _pivot.SetParent(transform.parent, false);
                _way = new StreetDoors.Passage(doors, _pivot, Rig);
            }
            if (_doorstep == null) _pivot.SetPositionAndRotation(transform.position, transform.rotation);
            bool passing = _way.Follow(!hidden, c.Position, true, c.HasMoveTarget ? ColonySystem.WalkSpeed * .6f : 0f, false);
            if (passing == (_doorstep != null)) return passing;
            if (!passing)
            {
                LeaveDoor();
                return false;
            }
            _doorstep = _pivot;
            Rig.transform.SetParent(_pivot, false);
            Rig.gameObject.SetActive(true);
            return true;
        }

        private Transform _pivot;

        private void LeaveDoor()
        {
            _way?.Drop();
            if (_doorstep == null) return;
            // From here on they walk as they are, from where the picture had them.
            transform.rotation = _doorstep.rotation;
            _doorstep = null;
            Rig.transform.SetParent(transform, false);
            Rig.gameObject.SetActive(!_hidden);
        }

        private void OnDestroy()
        {
            _way?.Drop();
            if (_pivot != null) Destroy(_pivot.gameObject);
        }
    }
}
