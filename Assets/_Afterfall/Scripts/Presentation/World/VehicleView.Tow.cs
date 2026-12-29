using Afterfall.Domain.Vehicles;
using UnityEngine;

namespace Afterfall.Presentation
{
    // Towing (TowRules): a towed vehicle is pulled where the domain puts it, on the ground, and draws the chain to its tower.
    public sealed partial class VehicleView
    {
        /// <summary>Links drawn between the hitches: the chain's length over the pitch of the drawn link (a heavy link at 2.2 times its size).</summary>
        private const int ChainLinks = 40;

        /// <summary>From how far above a hitch or a link the road is looked for (metres).</summary>
        private const float OverHitch = 0.3f;

        private Transform[] _chain;
        private readonly Art.CarChain _chainLies = new Art.CarChain(ChainLinks);
        private float _towLift;
        private float _wheelTurn;

        /// <summary>True while this vehicle is hitched behind another and pulled along (kinematic, not driven by its wheels).</summary>
        public bool Towed { get; private set; }

        /// <summary>Speed limit of this vehicle's engine while it is driven (km/h): lower while it tows.</summary>
        private float TopKmh(VehicleState v) => v.Towing.IsValid ? _gc.Session.Vehicles.TopKmh(v) : Def.MaxSpeedKmh;

        /// <summary>Starts or ends being towed: kinematic while pulled, with its height above the ground kept.</summary>
        private void UpdateTowState(VehicleState v)
        {
            bool towed = v.TowedBy.IsValid;
            if (towed == Towed) return;
            Towed = towed;
            if (towed) _towLift = Mathf.Clamp(transform.position.y - GroundAt(transform.position), -0.2f, 0.4f);
            if (_chain != null)
                foreach (Transform link in _chain)
                    link.gameObject.SetActive(towed);
        }

        /// <summary>Puts the towed body where the domain pulled it: on the ground under its axles, pitched with the slope.</summary>
        private void PullAlong(VehicleState v)
        {
            Quaternion yaw = Quaternion.Euler(0f, v.Yaw, 0f);
            Vector3 centre = v.Position.ToUnity();
            Vector3 front = centre + yaw * new Vector3(0f, 0f, Def.WheelFrontZ), back = centre + yaw * new Vector3(0f, 0f, Def.WheelRearZ);
            float yf = GroundAt(front), yb = GroundAt(back);
            float pitch = -Mathf.Atan2(yf - yb, Def.WheelFrontZ - Def.WheelRearZ) * Mathf.Rad2Deg;
            centre.y = (yf + yb) * 0.5f + _towLift;
            float moved = Vector3.Distance(new Vector3(_rb.position.x, 0f, _rb.position.z), new Vector3(centre.x, 0f, centre.z));
            _rb.MovePosition(centre);
            _rb.MoveRotation(Quaternion.Euler(pitch, v.Yaw, 0f));
            // The wheels roll with the ground going by.
            _wheelTurn = (_wheelTurn + moved / Mathf.Max(0.1f, Def.WheelRadius) * Mathf.Rad2Deg) % 360f;
            for (int i = 0; i < 4; i++)
                _body.Wheels[i].localRotation = Quaternion.Euler(_wheelTurn, 0f, 0f);
        }

        /// <summary>The ground's height under <paramref name="p"/>: the first surface below a point so far <paramref name="over"/> it (vehicles left out), else the terrain.</summary>
        private float GroundAt(Vector3 p, float over = 2.5f)
        {
            if (Physics.Raycast(new Vector3(p.x, p.y + over, p.z), Vector3.down, out RaycastHit hit, 8f, Layers.PlacementSurfaceMask, QueryTriggerInteraction.Ignore))
                return hit.point.y;
            return _gc.GroundHeight(p);
        }

        /// <summary>Draws the chain from this vehicle's front to its tower's back, sagging when it is slack, and on the road where it would sag into it.</summary>
        private void UpdateChain(VehicleState v)
        {
            if (!Towed) return;
            VehicleView tower = _gc.Sync.VehicleViewOf(v.TowedBy);
            if (tower == null) return;
            if (_chain == null) BuildChain();
            Vector3 a = transform.TransformPoint(Figures.HitchFront.Local());
            Vector3 b = tower.transform.TransformPoint(tower.Figures.HitchRear.Local());
            // The hitches are above the road, and what is above them may be a low ceiling.
            _chainLies.Lay(a.ToNumerics(), b.ToNumerics(), TowRules.ChainLength, GroundAt(a, OverHitch), GroundAt(b, OverHitch));
            // Every other link is turned a quarter about the way of the chain, and all of them half as much again: so none stands on its edge.
            for (int i = 0; i < _chain.Length; i++)
                _chain[i].SetPositionAndRotation(_chainLies.At[i].Local(), Quaternion.LookRotation(_chainLies.Along[i].Local(), Vector3.up) * Quaternion.Euler(0f, 0f, i % 2 == 0 ? 45f : 135f));
        }

        /// <summary>How far the lowest link of the chain is above the road, and how many links lie on it (the tour checks them).</summary>
        public float ChainAboveRoad(out int lying)
        {
            lying = 0;
            if (_chain == null) return 0f;
            float lowest = float.MaxValue;
            foreach (Transform link in _chain)
            {
                float above = link.position.y - GroundAt(link.position, OverHitch);
                lowest = Mathf.Min(lowest, above);
                if (above < 0.06f) lying++;
            }
            return lowest;
        }

        private void BuildChain()
        {
            ItemModelMeshes.Built link = ItemModelMeshes.For(new Afterfall.Domain.Items.ItemArt { Shape = "tow_link" }, "tow link");
            _chain = new Transform[ChainLinks];
            var root = new GameObject("TowChain").transform;
            root.SetParent(transform.parent, false);
            for (int i = 0; i < ChainLinks; i++)
            {
                var go = new GameObject("Link" + i);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = link.Mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = link.Materials;
                _chain[i] = go.transform;
            }
        }

        private void OnDestroy()
        {
            CloseSound();
            _body?.Dispose();
            if (_chain != null && _chain.Length > 0 && _chain[0] != null) Destroy(_chain[0].parent.gameObject);
        }
    }
}
