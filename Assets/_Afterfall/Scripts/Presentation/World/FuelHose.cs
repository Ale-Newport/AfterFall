using Afterfall.Presentation.Art;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The nozzle of a fuel pump in the hand of the survivor who fills a can, and its hose from there to the pump, whose own nozzle
    /// and hose are gone from its side meanwhile.
    /// </summary>
    public sealed class FuelHose : MonoBehaviour
    {
        /// <summary>The parts of a pump's model that go with the hand.</summary>
        internal const string Nozzle = "Nozzle", Hose = "Hose";

        private GameController _gc;
        private Transform _pump, _nozzle;
        private GameObject _hung, _coiled;
        private readonly SlackLine _line = new SlackLine(24, 8, MeshFactory.HoseRadius);
        private SlackLineView _view;

        /// <summary>Whether the nozzle is seen in the survivor's hand.</summary>
        internal bool InHand => _nozzle != null && _nozzle.gameObject.activeSelf;

        /// <summary>The hose of <paramref name="pump"/> goes to the hand as soon as that has the nozzle in the can, and back when the fuel stops.</summary>
        public static void Run(GameController gc, ResourceNodeView pump)
        {
            FuelHose hose = gc.Hose != null ? gc.Hose : gc.Hose = Create(gc);
            hose.Show(false);
            hose._pump = pump.transform;
            hose._hung = Part(pump.transform, Nozzle);
            hose._coiled = Part(pump.transform, Hose);
            hose.enabled = true;
        }

        private static GameObject Part(Transform pump, string name)
        {
            foreach (MeshRenderer r in pump.GetComponentsInChildren<MeshRenderer>(true))
                if (r.name == name) return r.gameObject;
            return null;
        }

        private static FuelHose Create(GameController gc)
        {
            var go = new GameObject("Fuel hose");
            go.transform.SetParent(gc.WorldRoot, false);
            var hose = go.AddComponent<FuelHose>();
            hose._gc = gc;
            hose._nozzle = new GameObject(Nozzle).transform;
            hose._nozzle.SetParent(go.transform, false);
            Mesh[] parts = MeshFactory.NozzleInHand();
            Shapes.Mesh(hose._nozzle, "Metal", parts[0], NodeVisuals.Trim, Vector3.zero);
            Shapes.Mesh(hose._nozzle, "Rubber", parts[1], NodeVisuals.Rubber, Vector3.zero);
            hose._view = SlackLineView.Create(go.transform, Hose, NodeVisuals.Rubber, hose._line, 0.6f, false);
            return hose;
        }

        // Once the arms are placed.
        private void LateUpdate()
        {
            FuelService fuel = _gc.Session?.Fuel;
            bool runs = _pump != null && fuel != null && fuel.Active && fuel.From.Point == FuelPoint.Pump && fuel.To.Point == FuelPoint.Jerrycan;
            Vector3 at = default;
            Quaternion turn = default;
            bool holds = runs && _gc.Player.Rig != null && _gc.Player.Rig.HoldsNozzle(out at, out turn);
            Show(holds);
            if (!runs) enabled = false;
            if (!holds) return;
            _nozzle.SetPositionAndRotation(at, turn);
            Vector3 end = at + turn * MeshFactory.NozzleEnd, outlet = _pump.TransformPoint(MeshFactory.HoseOutlet), out_ = _pump.right;
            // It hangs down from the hand and from the pump's side, and lies on the ground when it is long enough for that.
            _line.Bend((turn * MeshFactory.NozzleRuns * 0.3f + Vector3.down * 0.3f).ToNumerics(), (outlet - end).ToNumerics(), (out_ * 0.35f + Vector3.down * 0.75f).ToNumerics(), _pump.position.y + 0.14f - end.y);
            _view.Show(end);
        }

        private void Show(bool inHand)
        {
            if (_nozzle.gameObject.activeSelf != inHand) _nozzle.gameObject.SetActive(inHand);
            if (_view.gameObject.activeSelf != inHand) _view.gameObject.SetActive(inHand);
            if (_hung != null && _hung.activeSelf == inHand) _hung.SetActive(!inHand);
            if (_coiled != null && _coiled.activeSelf == inHand) _coiled.SetActive(!inHand);
        }

        private void OnDisable()
        {
            if (_hung != null) _hung.SetActive(true);
            if (_coiled != null) _coiled.SetActive(true);
        }
    }
}
