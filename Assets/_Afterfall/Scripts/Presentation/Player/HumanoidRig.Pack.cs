using System.Collections.Generic;
using Afterfall.Domain.Items;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>The bag on the back of a skinned figure: the very model of the item worn, with straps over the clothes.</summary>
    public sealed partial class HumanoidRig
    {
        /// <summary>How a worn bag is held on.</summary>
        public enum PackStraps
        {
            Shoulders,
            Across
        }

        // How deep a bag sinks into the clothes on the back, and how far a pack leans with it at most (degrees).
        private const float PackPress = 0.008f, PackLean = 9f;

        private Transform _gear;
        private TorsoShape _torso;
        private string _pack;

        /// <summary>
        /// Shows <paramref name="bag"/> on the back, or a bare back for null. Packs and duffels are drawn with the item's own
        /// model against the back; a satchel, a sling bag or a fanny pack hangs at the hip in the item's colour. The straps lie on
        /// the clothes of the model. The sculpted stand-in for a missing model keeps the pack it was made with.
        /// </summary>
        public void WearPack(ItemDefinition bag)
        {
            string id = bag?.Id ?? "";
            if (_gear == null || id == _pack) return;
            _pack = id;
            for (int i = _gear.childCount - 1; i >= 0; i--)
            {
                GameObject old = _gear.GetChild(i).gameObject;
                _renderers.Remove(old.GetComponent<Renderer>());
                Destroy(old);
            }
            if (bag == null)
            {
                _backpack = false;
                return;
            }
            string shape = bag.Art?.Shape ?? "";
            ItemModelMeshes.Built kit = shape == "duffel" || (shape == "backpack" && bag.Wear != null && bag.Wear.Carry >= 4f) ? ItemModelMeshes.As(bag, shape + "_worn") : null;
            bool pack = kit != null && shape == "backpack";
            // Whoever carries one falls on their face (see FallTowards).
            _backpack = kit != null;
            if (_backpack && !_dead && !IsDown) _fallForward = true;
            if (pack) HangPack(kit, bag.Wear.Carry);
            else if (kit != null) SlingDuffel(kit);
            Color colour = ColorUtility.TryParseHtmlString(bag.Color, out Color c) ? c : Color.gray;
            Dress(_gear, MeshFactory.WornStraps(_torso, pack ? PackStraps.Shoulders : PackStraps.Across, colour, kit == null), "Chest");
            foreach (Transform t in _gear)
            {
                t.gameObject.layer = gameObject.layer;
                t.GetComponent<Renderer>().enabled = _visible;
            }
        }

        /// <summary>A pack from the shoulders down, leaning as the back does and touching it.</summary>
        private void HangPack(ItemModelMeshes.Built kit, float carry)
        {
            Bounds b = kit.Mesh.bounds;
            // Taller packs reach lower and higher: a school bag from the waist to the shoulders, a frame pack past both.
            float tall = Mathf.Lerp(0.42f, 0.66f, Mathf.InverseLerp(4f, 8f, carry)), scale = tall / Mathf.Max(0.1f, b.size.y);
            float top = _torso.ShoulderY + 0.03f + (tall - 0.42f) * 0.4f, high = Mathf.Min(top, _torso.ShoulderY) - 0.05f, low = top - tall + 0.04f;
            // The back behind it, in an upper and a lower half.
            var back = new List<Vector2>();
            float upper = 0f, lower = 0f;
            for (int row = 0; row < 8; row++)
            {
                float y = Mathf.Lerp(low, high, row / 7f), z = float.MaxValue;
                for (int col = -2; col <= 2; col++) z = Mathf.Min(z, _torso.BackAt(col * 0.05f, y) ?? float.MaxValue);
                if (z == float.MaxValue) continue;
                back.Add(new Vector2(y, z));
                if (row < 4) lower = Mathf.Min(lower, z);
                else upper = Mathf.Min(upper, z);
            }
            float lean = Mathf.Clamp(Mathf.Atan2(upper - lower, (high - low) * 0.5f) * Mathf.Rad2Deg, -PackLean, PackLean), slope = Mathf.Tan(lean * Mathf.Deg2Rad);
            float middle = (high + low) * 0.5f, touch = float.MaxValue;
            foreach (Vector2 p in back) touch = Mathf.Min(touch, p.y - slope * (p.x - middle));
            if (back.Count == 0) touch = -0.11f;
            Quaternion turn = Quaternion.Euler(lean, 0f, 0f) * Quaternion.Euler(0f, 180f, 0f);
            // The panel of the pack goes through the point where the back touches it.
            var panel = new Vector3(0f, b.min.y + b.size.y * (middle - (top - tall)) / tall, b.min.z) * scale;
            Bag(kit, new Vector3(0f, middle, touch + PackPress) - turn * panel, turn, scale);
        }

        /// <summary>A duffel slung low across the back, a little askew.</summary>
        private void SlingDuffel(ItemModelMeshes.Built kit)
        {
            Bounds b = kit.Mesh.bounds;
            float scale = 0.54f / Mathf.Max(0.1f, b.size.x), y = _torso.ShoulderY - 0.33f, touch = float.MaxValue;
            for (int col = -3; col <= 3; col++)
                for (int row = -1; row <= 1; row++) touch = Mathf.Min(touch, _torso.BackAt(col * 0.05f, y + row * 0.05f) ?? float.MaxValue);
            if (touch == float.MaxValue) touch = -0.11f;
            Quaternion turn = Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(0f, 0f, 10f);
            Bag(kit, new Vector3(0f, y, touch + PackPress) - turn * new Vector3(0f, b.size.y * 0.45f, b.min.z) * scale, turn, scale);
        }

        private void Bag(ItemModelMeshes.Built kit, Vector3 at, Quaternion turn, float scale)
        {
            GameObject go = Shapes.Mesh(_gear, "Bag", kit.Mesh, kit.Materials[0], at, turn);
            go.transform.localScale = Vector3.one * scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterials = MaterialLibrary.HoldsLamp(kit.Materials);
            _renderers.Add(r);
        }
    }
}
