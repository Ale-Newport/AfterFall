using Afterfall.Domain.Items;
using Afterfall.Domain.Vehicles;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Fitted parts a vehicle shows: a light bar on the roof (the vehicle's own where it was built with one, else the item's
    /// model; switched on, a lamp flashes red and blue in turn over it) and a hood ornament standing at the front of the hood,
    /// lifting with it.
    /// </summary>
    public sealed partial class VehicleView
    {
        private Transform _lightbar, _ornament;
        private Renderer _foundBar;
        private string _lightbarId = "", _ornamentId = "";
        private Light _flash;
        private float _flashClock;
        private uint _barBits;

        private static readonly Color FlashRed = new Color(1f, 0.12f, 0.08f), FlashBlue = new Color(0.15f, 0.35f, 1f);

        /// <summary>Puts the fitted light bar and ornament on (or takes them off) and flashes the bar while it is on.</summary>
        private void UpdateFitted(VehicleState v, float dt)
        {
            string bar = FittedId(v, VehicleFitRules.Lightbar), orn = FittedId(v, VehicleFitRules.Ornament);
            if (bar != _lightbarId)
            {
                _lightbarId = bar;
                bool own = _body.Bar(bar != "");
                Vector3 roof = Figures.RoofMount.Local();
                _lightbar = Mount(_lightbar, own ? "" : bar, _body.Root, roof - new Vector3(0f, 0.01f, 0f), "Lightbar");
                _foundBar = _lightbar != null ? _lightbar.GetComponent<Renderer>() : null;
                if (_flash != null) Destroy(_flash.gameObject);
                _flash = null;
                _barBits = 0;
                if (own ? bar != "" : _lightbar != null)
                {
                    _flash = new GameObject("Flash").AddComponent<Light>();
                    _flash.transform.SetParent(_body.Root, false);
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
                _ornament = _body.Bonnet != null ? Mount(_ornament, orn, _body.Bonnet.Pivot, _body.Bonnet.On(Figures.BonnetTip.Local()), "Ornament") : null;
            }
            if (_foundBar != null) Bodywork.ShadeBar(_foundBar);
            if (_flash == null) return;
            _flash.enabled = v.LightbarOn;
            _barBits = 0;
            if (!v.LightbarOn) return;
            _flashClock += dt;
            bool red = Mathf.Repeat(_flashClock, 0.7f) < 0.35f;
            _flash.color = BarColour(Def, red);
            _barBits = red ? CarBits.BarLeft : CarBits.BarRight;
            _flash.transform.localPosition = Figures.RoofMount.Local() + new Vector3(red ? -0.3f : 0.3f, 0.25f, 0f);
        }

        /// <summary>The colour one half of a light bar throws: both are red on an ambulance, the right one is blue on every other.</summary>
        internal static Color BarColour(VehicleDefinition def, bool left) => left || def.Visual == "ambulance" ? FlashRed : FlashBlue;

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
