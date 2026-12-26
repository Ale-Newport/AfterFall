using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    // One set per streamed intersection. Reuse the same lit inserts for all eight signal heads.
    internal sealed class JunctionLights
    {
        private readonly Material[] _lenses = new Material[3];
        private readonly Transform[] _poles = new Transform[4];
        private readonly Transform[] _heads = new Transform[4];
        private readonly GameObject[] _walk = new GameObject[4], _wait = new GameObject[4];
        private readonly Vector3[] _bases = new Vector3[4];
        private readonly GameObject _root;
        private readonly int[] _shown = { -1, -1, -1, -1 };
        private readonly MeshRenderer[,] _discs = new MeshRenderer[4, 2];
        private readonly Glint[] _glints = new Glint[8]; // the two heads of each arm on wet asphalt

        /// <summary>The light of a signal's red, amber and green as wet asphalt mirrors it (linear, candela): a match for a street lamp.</summary>
        internal static readonly Color[] Shine = { new Color(30f, .7f, .35f), new Color(26f, 11f, .5f), new Color(.6f, 24f, 8f) };

        internal JunctionLights(Transform parent, BasinWorld basin)
        {
            _root = new GameObject("Northbridge crossing");
            _root.transform.SetParent(parent, false);
            var colors = new[] { new Color(1f, .022f, .01f), new Color(1f, .48f, .015f), new Color(.02f, 1f, .34f) };
            for (int i = 0; i < 3; i++)
                _lenses[i] = MaterialLibrary.EmissiveInstance(colors[i], colors[i] * 2.8f);
            for (int i = 0; i < _glints.Length; i++) WetMirrors.Others.Add(_glints[i] = new Glint());
            for (int arm = 0; arm < 4; arm++)
            {
                var point = NorthbridgeJunction.Point(arm, 10, -6.62f);
                _bases[arm] = new Vector3(point.X, basin.CoarseHeight(point.X, point.Z), point.Z);
                Transform pole = _poles[arm] = Child(_root.transform, "Signal " + arm);
                pole.localRotation = Quaternion.Euler(0, NorthbridgeJunction.Heading(arm), 0);
                var heads = _heads[arm] = Child(pole, "Active lenses");
                for (int i = 0; i < 2; i++)
                {
                    var p = new Vector3(i == 0 ? 0 : 4.95f, i == 0 ? 3.13f : 5.25f, .412f);
                    _discs[arm, i] = Shapes.Part(heads, "Lens", MeshFactory.Cylinder(16), _lenses[0], p,
                        new Vector3(.273f, .018f, .273f), Quaternion.Euler(90, 0, 0), false).GetComponent<MeshRenderer>();
                }
                var walk = Child(pole, "Walk");
                var wait = Child(pole, "Wait");
                _walk[arm] = walk.gameObject;
                _wait[arm] = wait.gameObject;
                // The two boards face each other across the painted stripes.
                foreach (float side in new[] { 1f, -1f })
                {
                    float x = side > 0 ? .17f : 13.07f;
                    Shapes.Mesh(walk, "Walk", MeshFactory.Box(new Vector3(.04f, .21f, .21f)), _lenses[2],
                        new Vector3(x, 2.05f, 0), Quaternion.Euler(45, 0, 0), false);
                    Shapes.Mesh(wait, "Stop", MeshFactory.Box(new Vector3(.04f, .105f, .315f)), _lenses[0],
                        new Vector3(x, 2.05f, 0), null, false);
                }
            }
        }

        private static Transform Child(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        internal void Show(bool near, double now, StreetTraffic traffic)
        {
            if (_root.activeSelf != near) _root.SetActive(near);
            if (!near)
            {
                foreach (Glint g in _glints) g.Light = Color.clear;
                return;
            }
            bool power = CityLights.Power(_bases[0]) > 0.5f;
            for (int arm = 0; arm < 4; arm++)
            {
                _poles[arm].position = _bases[arm] - Conversions.Origin;
                if (_heads[arm].gameObject.activeSelf != power) _heads[arm].gameObject.SetActive(power);
                int phase = (int)NorthbridgeJunction.Signal(arm, now);
                if (_shown[arm] != phase)
                {
                    _shown[arm] = phase;
                    _heads[arm].localPosition = Vector3.up * ((1 - phase) * .39f);
                    _discs[arm, 0].sharedMaterial = _discs[arm, 1].sharedMaterial = _lenses[phase];
                }
                for (int i = 0; i < 2; i++)
                {
                    Glint glint = _glints[arm * 2 + i];
                    glint.World = _discs[arm, i].transform.position.ToWorld();
                    glint.Facing = _poles[arm].forward;
                    glint.Light = power ? Shine[phase] : Color.clear;
                }
                bool walk = power && NorthbridgeJunction.Walk(now) && traffic.CrossingClear(arm);
                bool wait = power && !walk && (!NorthbridgeJunction.Clearing(now) || now % 1 < .62);
                if (_walk[arm].activeSelf != walk) _walk[arm].SetActive(walk);
                if (_wait[arm].activeSelf != wait) _wait[arm].SetActive(wait);
            }
        }

        internal void Dispose()
        {
            foreach (Glint g in _glints) WetMirrors.Others.Remove(g);
            foreach (var m in _lenses) Object.Destroy(m);
            if (_root != null) Object.Destroy(_root);
        }
    }
}
