using System.Collections.Generic;
using System.Globalization;
using Afterfall.Core;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    // The bodies of people whose day the infected interrupted: walkers running from their crossing, drivers on foot.
    public sealed partial class TransitFleet
    {
        private sealed class Runner
        {
            public Transform Body;
            public HumanoidRig Rig;
        }

        private const float RunnerSeen = 150f, RunnerDropped = 175f;

        private readonly Dictionary<StreetPerson, Runner> _runners = new Dictionary<StreetPerson, Runner>();
        private readonly List<StreetPerson> _gone = new List<StreetPerson>();
        private readonly StreetTraffic.Car[] _slotCar = new StreetTraffic.Car[StreetTraffic.Capacity];

        /// <summary>The body of a driver on foot, or null (tests and the tour).</summary>
        internal Transform RunnerBody(StreetPerson p) => _runners.TryGetValue(p, out Runner r) ? r.Body : null;

        /// <summary>The time a service vehicle is drawn at: now, until its line has ended.</summary>
        private double ServiceTime(TransitLine line, double now)
        {
            OutbreakTimeline outbreak = _game.Session.Outbreak;
            return outbreak == null ? now : line.Until(outbreak.LineEndsAt(line.From.Position, line.To.Position), now);
        }

        private void OutbreakViews()
        {
            // A central car that has left the timetable (parked, abandoned, gone for the night) leaves its body behind.
            for (int i = 0; i < _slotCar.Length; i++)
                if (_slotCar[i] != null && !_slotCar[i].OnDuty && _local[i] != null && _local[i].Root != null && _local[i].Root.gameObject.activeSelf)
                    _local[i].Root.gameObject.SetActive(false);

            IReadOnlyList<StreetPerson> people = _game.Session.Traffic.People;
            if (people.Count == 0 && _runners.Count == 0) return;
            if (_game.Session.Player == null) return;
            Vec3 eye = _game.Session.Player.Position;
            WorldLayout layout = _game.Session.World.Layout;
            Vector3 origin = Vector3.zero;
            bool made = false;
            for (int i = 0; i < people.Count; i++)
            {
                StreetPerson p = people[i];
                if (!p.IsDriver || !p.InStreet) continue;
                float d = Vec3.DistanceXZ(p.At, eye);
                if (!_runners.TryGetValue(p, out Runner r))
                {
                    if (made || d > RunnerSeen) continue;
                    made = true;
                    r = new Runner { Body = new GameObject("Driver on foot").transform };
                    r.Body.SetParent(transform, false);
                    r.Body.SetPositionAndRotation(layout.Ground(p.At.X, p.At.Z).ToUnity(), Quaternion.Euler(0, p.Yaw, 0));
                    r.Rig = HumanoidRig.Create(r.Body, StreetLook(p.Look), false);
                    Shapes.SetLayerRecursive(r.Body.gameObject, Layers.Character);
                    _runners.Add(p, r);
                }
                Pose(r.Body, r.Rig, p, layout, origin);
            }
            _gone.Clear();
            foreach (KeyValuePair<StreetPerson, Runner> kv in _runners)
                if (!kv.Key.InStreet || Vec3.DistanceXZ(kv.Key.At, eye) > RunnerDropped || !Contains(people, kv.Key)) _gone.Add(kv.Key);
            foreach (StreetPerson p in _gone)
            {
                if (_runners[p].Body != null) Destroy(_runners[p].Body.gameObject);
                _runners.Remove(p);
            }
        }

        private static bool Contains(IReadOnlyList<StreetPerson> people, StreetPerson p)
        {
            for (int i = 0; i < people.Count; i++)
                if (people[i] == p) return true;
            return false;
        }

        /// <summary>The clothes and face of someone of the street: a crossing's walker by their key, a driver by their car's.</summary>
        internal static HumanoidRig.Palette StreetLook(string look)
        {
            const string driver = "driver:";
            // A named person: the number of the outfit they wore ends it.
            int outfit = look.LastIndexOf(StreetPerson.OutfitMark, System.StringComparison.Ordinal);
            if (outfit > 0)
                return ColonistView.PaletteFor(int.TryParse(look.Substring(outfit + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int variant) ? variant : 0);
            if (!look.StartsWith(driver, System.StringComparison.Ordinal)) return ColonistView.SurvivorPalette(look);
            int end = look.IndexOf(':', driver.Length);
            return ColonistView.PaletteFor(int.TryParse(look.Substring(driver.Length, (end < 0 ? look.Length : end) - driver.Length),
                NumberStyles.Integer, CultureInfo.InvariantCulture, out int paint) ? paint : 0);
        }

        /// <summary>Sets a body where its person is: standing, running, crouched, or lying in the street.</summary>
        private static void Pose(Transform body, HumanoidRig rig, StreetPerson p, WorldLayout layout, Vector3 origin)
        {
            Vector3 to = layout.Ground(p.At.X, p.At.Z).ToUnity() - origin;
            float dt = Time.deltaTime;
            if (p.Mood == StreetMood.Rising)
            {
                body.localPosition = to;
                // One that comes into view as it rises lay here before.
                if (rig.IsDead || (!rig.IsDown && p.Timer > StreetTraffic.RiseSeconds * .8f)) rig.GetUp(p.Timer);
                rig.Animate(0, false, true, dt);
                return;
            }
            bool lying = p.Mood == StreetMood.Down || p.Mood == StreetMood.Dead;
            if (lying && !rig.IsDead)
            {
                // Whether they lie on their face was told by the way they face: not by how far the body has turned.
                body.localRotation = Quaternion.Euler(0f, p.Yaw, 0f);
                rig.LieAs(CorpseRules.PoseSeed(p.Look), p.Fall, p.OnFace);
            }
            if (lying && Flung(body, rig, p, to, dt)) return;
            // Whoever goes down among others comes to lie beside them.
            if (lying && (to - body.localPosition).sqrMagnitude < 1.5f) to = Vector3.MoveTowards(body.localPosition, to, ZombieView.SettlePace * dt);
            if (body.localPosition != to) body.localPosition = to;
            rig.SetDead(lying);
            if (lying)
            {
                rig.Animate(0, false, true, dt);
                return;
            }
            body.localRotation = Quaternion.RotateTowards(body.localRotation, Quaternion.Euler(0, p.Yaw, 0), 540 * dt);
            rig.Animate(p.Path.Count > 0 ? p.Speed : 0, p.Mood == StreetMood.Cower, true, dt);
        }

        private sealed partial class Intersection
        {
            /// <summary>Draws the walker while something other than the lights decides where they go. True when it did.</summary>
            private bool ShowPanic(WorldLayout layout, Vector3 origin)
            {
                bool shown = _area.Shown;
                if (Walker.gameObject.activeSelf != shown) Walker.gameObject.SetActive(shown);
                if (shown && _area.Panic == null) return false;
                // Whatever happens next, their place at the crossing has to be set again.
                _progress = -1;
                if (shown) Pose(Walker, _rig, _area.Panic, layout, origin);
                return true;
            }
        }
    }
}
