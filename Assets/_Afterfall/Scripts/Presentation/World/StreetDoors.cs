using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The street doors people go in at and come out of, as they are seen (<see cref="Doorway"/>). Where the ground floor of the
    /// house is built its own door swings; where a house is only drawn, a leaf like the painted one swings before the dark of the
    /// hall. It is display only: the door stays as shut, as locked and as much in the way of the infected as the world has it.
    /// Whoever was behind a door already when the picture begins, or got there while the clock was moved, is simply there.
    /// </summary>
    internal sealed class StreetDoors
    {
        /// <summary>Further off nobody can tell whether a door moved.</summary>
        private const float Far = 110f;

        // How far before the wall the dark of the hall is drawn over the painted door, and the leaf before that.
        private const float DarkAt = 0.078f, LeafAt = 0.106f, InWall = 0.15f, Threshold = 0.15f;

        /// <summary>A door somebody is at.</summary>
        private sealed class Front
        {
            public StreetMap.Door Door;
            public string Plan = "";
            public readonly Doorway Way = new Doorway();
            public StructureView Real;
            public Transform Flat, Leaf;
        }

        private readonly GameController _game;
        private readonly Transform _root;
        private readonly List<Front> _fronts = new List<Front>();
        private readonly List<Passage> _passages = new List<Passage>();
        private double _shownAt;
        private Material _dark;
        private Mesh _hall;

        internal StreetDoors(GameController game, Transform root)
        {
            _game = game;
            _root = root;
            _shownAt = game.Session.World.Clock.ElapsedSeconds;
        }

        /// <summary>The clock has been moved since the last picture: everybody is where the world has them now.</summary>
        private bool Jumped
        {
            get
            {
                double passed = _game.Session.World.Clock.ElapsedSeconds - _shownAt;
                return passed < 0 || passed > 2;
            }
        }

        /// <summary>How many people are in a doorway, and how far the widest open door stands, in degrees (for the tour).</summary>
        internal int Passing => _passages.Count;
        internal float Widest
        {
            get
            {
                float most = 0f;
                foreach (Front f in _fronts) most = Mathf.Max(most, f.Way.Angle);
                return most;
            }
        }

        /// <summary>How far one door stands open.</summary>
        internal float AngleOf(StreetMap.Door door)
        {
            foreach (Front f in _fronts)
                if (f.Door.Same(door)) return f.Way.Angle;
            return 0f;
        }

        /// <summary>A door that stands open for somebody now, for the tour to look at.</summary>
        internal bool TryOpenDoor(out StreetMap.Door door)
        {
            door = default;
            foreach (Front f in _fronts)
                if (f.Way.Angle > 30f)
                {
                    door = f.Door;
                    return true;
                }
            return false;
        }

        /// <summary>How high the doorstep lifts whoever stands on it, over the ground there.</summary>
        internal float StepAt(Vec3 at, float ground) => _game.Session.Traffic.DoorAt(at, out StreetMap.Door door) ? StepAt(door, door.Local(at), ground) : ground;

        private static float StepAt(StreetMap.Door door, Vec3 local, float ground)
        {
            if (!door.Real) return ground;
            float on = Mathf.Min(Mathf.InverseLerp(1.12f, 0.88f, local.Z), Mathf.InverseLerp(1.25f, 1.05f, Mathf.Abs(local.X)));
            return Mathf.Max(ground, Mathf.Lerp(ground, door.Middle.Y + Threshold, on));
        }

        /// <summary>Moves the doors and whoever is in them. Once a frame, after everybody has said where they are.</summary>
        internal void Show(float dt)
        {
            for (int i = _fronts.Count - 1; i >= 0; i--)
            {
                Front f = _fronts[i];
                Look(f);
                f.Way.Step(dt);
                Swing(f);
                if (!f.Way.Idle) continue;
                if (f.Flat != null) UnityEngine.Object.Destroy(f.Flat.gameObject);
                _fronts.RemoveAt(i);
            }
            for (int i = _passages.Count - 1; i >= 0; i--) _passages[i].Pose(dt);
            _shownAt = _game.Session.World.Clock.ElapsedSeconds;
        }

        internal void Release()
        {
            for (int i = _passages.Count - 1; i >= 0; i--) _passages[i].Drop();
            foreach (Front f in _fronts)
                if (f.Flat != null) UnityEngine.Object.Destroy(f.Flat.gameObject);
            _fronts.Clear();
            if (_hall != null) UnityEngine.Object.Destroy(_hall);
        }

        private Front At(StreetMap.Door door)
        {
            foreach (Front f in _fronts)
                if (f.Door.Same(door)) return f;
            var front = new Front { Door = door };
            if (door.Real) front.Plan = door.Key.Substring(0, door.Key.IndexOf(":f0:", StringComparison.Ordinal));
            _fronts.Add(front);
            Look(front);
            if (front.Real != null) front.Way.TakeAngle(front.Real.LeafAngle);
            return front;
        }

        // What there is of the door now: its house can be built, or taken down again, while somebody is in the doorway.
        private void Look(Front f)
        {
            Structure s = f.Door.Real ? _game.Session.World.StructureAtKey(f.Door.Key) : null;
            BuildingDefinition def = s != null ? _game.Session.Content.Building(s.DefId) : null;
            f.Way.StandsOpen = !f.Door.Real || (def != null && DoorRules.IsPassable(s, def));
            f.Real = s != null && _game.Sync != null && _game.CityBuildings != null && _game.CityBuildings.Stands(f.Plan, 0) ? _game.Sync.StructureViewOf(s.Id) : null;
            f.Way.Depth = f.Real != null ? 1.9f : 0.45f;
            // The survivor can shut it in front of somebody: it goes on from where it stands then.
            if (f.Way.StandsOpen && f.Real != null) f.Way.TakeAngle(f.Real.LeafAngle);
        }

        private void Swing(Front f)
        {
            bool drawn = f.Real == null && !f.Way.StandsOpen && f.Way.Angle > 0f;
            if (f.Real != null && !f.Way.StandsOpen) f.Real.SwingFor(f.Way.Angle, f.Way.Wanted);
            if (drawn && f.Flat == null) Draw(f);
            if (f.Flat != null)
            {
                if (f.Flat.gameObject.activeSelf != drawn) f.Flat.gameObject.SetActive(drawn);
                f.Flat.position = Hinges(f.Door);
                f.Leaf.localRotation = Quaternion.Euler(0f, -f.Way.Angle, 0f);
            }
            if (f.Real != null || _game.Audio == null || !(f.Way.Opened || f.Way.Shut)) return;
            _game.Audio.PlayAt(f.Way.Opened ? "door_metal_open" : "door_metal_close", f.Door.Middle.ToUnity() + Vector3.up, 0.7f, 0.05f);
        }

        private static Vector3 Hinges(StreetMap.Door door) => door.At(0f, -InWall).ToUnity() + Vector3.up * Threshold;

        // The leaf of the real door in the colour this one is painted in, and the dark behind it.
        private void Draw(Front f)
        {
            f.Flat = new GameObject("Door in use").transform;
            f.Flat.SetParent(_root, false);
            // Its colour goes by where it hangs.
            f.Flat.SetPositionAndRotation(Hinges(f.Door), Quaternion.Euler(0f, f.Door.Yaw, 0f));
            BuildingDefinition def = _game.Session.Content.Building(FrontDoors.DefId);
            StructureVisuals.Build(f.Flat, def, null, false);
            for (int i = f.Flat.childCount - 1; i >= 0; i--)
            {
                Transform part = f.Flat.GetChild(i);
                if (part.name == "Leaf") f.Leaf = part;
                else UnityEngine.Object.Destroy(part.gameObject);
            }
            f.Leaf.localPosition += new Vector3(0f, 0f, InWall + LeafAt);
            if (_hall == null)
            {
                var m = new MeshBuilder { Color = Color.white };
                // From the wall on and as wide as the frame, so that nothing of the painted door shows beside it.
                m.Box(new Vector3(0f, 1.15f, InWall + DarkAt * 0.5f), new Vector3(1.6f, 2.3f, DarkAt));
                _hall = m.Build("Dark of a hall");
                m.Recycle();
                _dark = MaterialLibrary.Surface(Surface.Plain, new Color(0.17f, 0.175f, 0.18f), 0.05f);
            }
            Shapes.Mesh(f.Flat, "Hall", _hall, _dark, Vector3.zero, null, false);
            Shapes.SetLayerRecursive(f.Flat.gameObject, Layers.Prop);
        }

        // The palm against the handle of the leaf as it swings, toward it; the fingers point to the hinge.
        private Func<HandHold> Handle(Front f, Vector3 from)
        {
            if (f.Real != null) return f.Real.DoorHandle(from);
            StreetMap.Door door = f.Door;
            Doorway way = f.Way;
            return () =>
            {
                Quaternion turned = Quaternion.Euler(0f, door.Yaw - way.Angle, 0f);
                Vector3 hinge = door.At(Doorway.Hinge, LeafAt).ToUnity() + Vector3.up * Threshold;
                return new HandHold(hinge + turned * new Vector3(Doorway.Leaf - 0.08f, 1f, 0.06f), turned * Vector3.back, turned * Vector3.left);
            };
        }

        /// <summary>One body of the street, and the door it is going through if it is.</summary>
        internal sealed class Passage
        {
            private readonly StreetDoors _doors;
            private readonly Transform _body;
            private readonly HumanoidRig _rig;
            private Front _front;
            private Doorway.Guest _guest;
            private bool _known, _there, _starts, _tries;

            internal Passage(StreetDoors doors, Transform body, HumanoidRig rig)
            {
                _doors = doors;
                _body = body;
                _rig = rig;
            }

            /// <summary>
            /// Takes note of where the street has somebody: <paramref name="there"/> outdoors at a point, or not to be seen any more.
            /// True as long as they are on their way through a door, which moves their body then. <paramref name="byDoor"/>: they
            /// went in at a door, or come out of one; <paramref name="justNow"/>: at this very moment, though they had no body before.
            /// </summary>
            internal bool Follow(bool there, Vec3 at, bool byDoor, float speed, bool hurries, bool justNow = false)
            {
                bool changed = _known ? there != _there : there && justNow;
                _known = true;
                _there = there;
                if (_guest != null)
                {
                    if (_guest.Done || _doors.Jumped)
                    {
                        Drop();
                        return false;
                    }
                    if (there != _guest.Out) _front.Way.Turn(_guest);
                    Lead(at, speed);
                    return true;
                }
                if (!changed || !byDoor || _doors.Jumped || !_doors._game.Session.Traffic.DoorAt(at, out StreetMap.Door door)) return false;
                if (!there && (!_doors._game.Session.Traffic.Opens(door) || Vec3.DistanceXZ(_body.position.ToSim(), at) > 3.5f)) return false;
                Transform eye = _doors._game.CameraRig != null ? _doors._game.CameraRig.Camera.transform : null;
                if (eye == null || (eye.position - door.Middle.ToUnity()).sqrMagnitude > Far * Far) return false;
                _front = _doors.At(door);
                Vec3 local = door.Local(there ? at : _body.position.ToSim());
                _guest = there ? _front.Way.ComeOut(local.X, local.Z) : _front.Way.GoIn(local.X, local.Z, hurries);
                Lead(at, speed);
                _doors._passages.Add(this);
                return true;
            }

            private void Lead(Vec3 at, float speed)
            {
                Vec3 goal = _front.Door.Local(at);
                _guest.GoalX = goal.X;
                _guest.GoalZ = goal.Z;
                _guest.GoalSpeed = speed;
            }

            /// <summary>
            /// The same for a walker or a driver on foot. Whoever has just begun to go back comes out of the house, and whoever is
            /// caught on the way lies where the street has them.
            /// </summary>
            internal bool Follow(StreetPerson p, bool there)
            {
                if (there && !p.Alive)
                {
                    Drop();
                    _known = _there = true;
                    return false;
                }
                TransitFleet.ShowFear(_rig, p);
                bool back = p.Mood == StreetMood.Return;
                return Follow(there, p.At, there ? back && p.Path.Count > 1 : p.ToDoor, back && p.Timer > 0f ? 0f : p.Speed, p.Mood == StreetMood.Shelter, back && p.Timer > StreetTraffic.OutSeconds * .6f);
            }

            /// <summary>They are where the street has them, and nowhere else.</summary>
            internal void Drop()
            {
                if (_guest == null) return;
                _front.Way.Leave(_guest);
                _guest = null;
                _front = null;
                _doors._passages.Remove(this);
            }

            internal void Pose(float dt)
            {
                if (_body == null)
                {
                    Drop();
                    return;
                }
                Vec3 at = _front.Door.At(_guest.X, _guest.Z);
                WorldLayout layout = _doors._game.Session.World.Layout;
                Vector3 place = new Vec3(at.X, StepAt(_front.Door, new Vec3(_guest.X, 0f, _guest.Z), layout.HeightAt(at.X, at.Z)), at.Z).ToUnity();
                _body.SetPositionAndRotation(place, Quaternion.RotateTowards(_body.rotation, Quaternion.Euler(0f, _front.Door.Yaw + _guest.Yaw, 0f), 540f * dt));
                if (dt <= 0f) return;
                if (_guest.Reaches)
                {
                    Func<HandHold> handle = _doors.Handle(_front, place);
                    _rig.PlayAction(BodyAction.OpenDoor, handle().Point, handle);
                }
                else if ((_guest.Z < 0.55f || _front.Way.Angle > Doorway.LetsGo) && _rig.Action == BodyAction.OpenDoor) _rig.StopAction();
                _rig.Animate(_guest.Speed, false, true, dt);
            }

            /// <summary>
            /// What somebody does who has just noticed something: a start, away from it. At a locked door it is a hand on the
            /// handle, and what that sounds like.
            /// </summary>
            internal void React(StreetPerson p)
            {
                bool starts = p.Mood == StreetMood.Alert && !p.ToDoor;
                if (starts && !_starts) _rig.Reel((p.At - p.Threat).ToOffset(), 0.55f);
                _starts = starts;
                bool tries = p.AtShutDoor;
                if (tries == _tries) return;
                _tries = tries;
                if (!tries || !_doors._game.Session.Traffic.DoorAt(p.At, out StreetMap.Door door)) return;
                Vector3 handle = door.At(Doorway.Hinge + Doorway.Leaf - 0.08f, 0.1f).ToUnity() + Vector3.up * (Threshold + 1f);
                _rig.PlayAction(BodyAction.Reach, handle);
                if (_doors._game.Audio == null) return;
                for (int i = 0; i < 3; i++) _doors._game.Audio.PlayLater("door", handle, 0.55f, 0.18f + 0.21f * i, 0.12f);
            }
        }
    }
}
