using Afterfall.Domain.Items;
using Afterfall.Domain.Vehicles;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Fitted parts a vehicle shows: a light bar on the roof (its own item model; switched on, a lamp flashes red and blue
    /// in turn over it) and a hood ornament standing at the front of the hood, lifting with it.
    /// </summary>
    public sealed partial class VehicleView
    {
        private Transform _model, _lightbar, _ornament;
        private Vector3 _roofTop, _hoodTip;
        private bool _hasHoodTip;
        private string _lightbarId = "", _ornamentId = "";
        private Light _flash;
        private float _flashClock;

        private static readonly Color FlashRed = new Color(1f, 0.12f, 0.08f), FlashBlue = new Color(0.15f, 0.35f, 1f);

        /// <summary>Finds the top of the roof (on the body) and the front of the hood (on its panel, in the hinge's frame).</summary>
        private void MeasureMounts(VehicleMeshes m)
        {
            Mesh body = m.Body[0];
            Bounds b = body.bounds;
            float sumZ = 0f;
            int n = 0;
            foreach (Vector3 p in body.vertices)
            {
                if (p.y < b.max.y - 0.04f || Mathf.Abs(p.x) > 0.3f) continue;
                sumZ += p.z;
                n++;
            }
            _roofTop = new Vector3(0f, b.max.y, n > 0 ? sumZ / n : b.center.z);
            _hasHoodTip = m.Hood != null && m.Hood.vertexCount > 0;
            if (!_hasHoodTip) return;
            // The hood's top on the centre line a little back from its front edge (+z, away from the hinge): the panel has
            // only a few rows of vertices, so the height there is interpolated between the front row and the row behind it.
            float frontZ = float.MinValue, frontY = 0f;
            foreach (Vector3 p in m.Hood.vertices)
                if (Mathf.Abs(p.x) < 0.3f && (p.z > frontZ + 1e-4f || (Mathf.Abs(p.z - frontZ) <= 1e-4f && p.y > frontY)))
                {
                    frontZ = p.z;
                    frontY = p.y;
                }
            float backZ = float.MinValue, backY = frontY;
            foreach (Vector3 p in m.Hood.vertices)
                if (Mathf.Abs(p.x) < 0.3f && p.z < frontZ - 0.05f && (p.z > backZ + 1e-4f || (Mathf.Abs(p.z - backZ) <= 1e-4f && p.y > backY)))
                {
                    backZ = p.z;
                    backY = p.y;
                }
            float z = backZ > float.MinValue ? Mathf.Max(backZ, frontZ - 0.16f) : frontZ;
            float y = backZ > float.MinValue && frontZ - backZ > 1e-3f ? Mathf.Lerp(backY, frontY, (z - backZ) / (frontZ - backZ)) : frontY;
            _hoodTip = new Vector3(0f, y, z);
        }

        /// <summary>Puts the fitted light bar and ornament on (or takes them off) and flashes the bar while it is on.</summary>
        private void UpdateFitted(VehicleState v, float dt)
        {
            string bar = FittedId(v, VehicleFitRules.Lightbar), orn = FittedId(v, VehicleFitRules.Ornament);
            if (bar != _lightbarId)
            {
                _lightbarId = bar;
                _lightbar = Mount(_lightbar, bar, _model, _roofTop - new Vector3(0f, 0.01f, 0f), "Lightbar");
                _flash = null;
                if (_lightbar != null)
                {
                    var lamp = new GameObject("Flash");
                    lamp.transform.SetParent(_lightbar, false);
                    lamp.transform.localPosition = new Vector3(0f, 0.25f, 0f);
                    _flash = lamp.AddComponent<Light>();
                    _flash.type = LightType.Point;
                    _flash.range = 16f;
                    _flash.intensity = 3.5f;
                    _flash.shadows = LightShadows.None;
                    _flash.enabled = false;
                }
            }
            if (orn != _ornamentId)
            {
                _ornamentId = orn;
                _ornament = _hasHoodTip ? Mount(_ornament, orn, _hood != null ? _hood : _model, _hoodTip, "Ornament") : null;
            }
            if (_flash == null) return;
            _flash.enabled = v.LightbarOn;
            if (!v.LightbarOn) return;
            _flashClock += dt;
            bool red = Mathf.Repeat(_flashClock, 0.7f) < 0.35f;
            _flash.color = red ? FlashRed : FlashBlue;
            _flash.transform.localPosition = new Vector3(red ? -0.3f : 0.3f, 0.25f, 0f);
        }

        private static string FittedId(VehicleState v, string slot) => v.Fitted != null && v.Fitted.TryGetValue(slot, out string id) ? id : "";

        /// <summary>The part's own item model at <paramref name="at"/> under <paramref name="parent"/>: decoration, so no collider.</summary>
        private Transform Mount(Transform old, string itemId, Transform parent, Vector3 at, string name)
        {
            if (old != null) Destroy(old.gameObject);
            if (string.IsNullOrEmpty(itemId) || parent == null || !_gc.Session.Content.Items.TryGet(itemId, out ItemDefinition item)) return null;
            ItemModelMeshes.Built built = ItemModelMeshes.For(item);
            if (built == null) return null;
            var go = new GameObject(name);
            go.layer = Layers.Vehicle;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.AddComponent<MeshFilter>().sharedMesh = built.Mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = built.Materials;
            return go.transform;
        }
    }
}
