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
            None,
            Shoulders,
            Across
        }

        // The back of the jacket, in the space of the chest.
        private const float BackZ = -0.11f;

        private Transform _gear;
        private Palette _gearLook;
        private string _pack;

        /// <summary>
        /// Shows <paramref name="bag"/> on the back, or a bare back for null. Packs and duffels are drawn with the item's own
        /// model; a satchel, a sling bag or a fanny pack hangs at the hip in the item's colour. The sculpted stand-in for a
        /// missing model keeps the pack it was made with.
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
            Palette look = _gearLook;
            look.Backpack = look.Satchel = false;
            string shape = bag.Art?.Shape ?? "";
            ItemModelMeshes.Built kit = ItemModelMeshes.For(bag);
            bool pack = kit != null && shape == "backpack" && bag.Wear != null && bag.Wear.Carry >= 4f, duffel = kit != null && shape == "duffel";
            // Whoever carries one falls on their face (see FallTowards).
            _backpack = pack || duffel;
            if (_backpack && !_dead && !IsDown) _fallForward = true;
            if (_backpack)
            {
                look.Straps = pack ? PackStraps.Shoulders : PackStraps.Across;
                Hang(kit, pack, bag.Wear?.Carry ?? 4f);
            }
            else
            {
                look.Satchel = true;
                if (ColorUtility.TryParseHtmlString(bag.Color, out Color c)) look.Accent = c;
            }
            Dress(_gear, MeshFactory.CharacterGear(look), "Chest");
            foreach (Transform t in _gear)
            {
                t.gameObject.layer = gameObject.layer;
                t.GetComponent<Renderer>().enabled = _visible;
            }
        }

        private void Hang(ItemModelMeshes.Built kit, bool pack, float carry)
        {
            Bounds b = kit.Mesh.bounds;
            float scale;
            Vector3 at;
            Quaternion turn = Quaternion.Euler(0f, 180f, 0f);
            if (pack)
            {
                // Taller packs reach lower and higher: a school bag from the waist to the shoulders, a frame pack past both.
                float tall = Mathf.Lerp(0.42f, 0.66f, Mathf.InverseLerp(4f, 8f, carry));
                scale = tall / Mathf.Max(0.1f, b.size.y);
                // The model's own straps lie on its near side and disappear in the jacket; the cloth starts a tenth of its height behind
                // the middle. The rods of a frame stay outside.
                at = new Vector3(0f, 0.47f + (tall - 0.42f) * 0.4f - tall - b.min.y * scale, BackZ - b.max.z * (carry >= 7f ? 0.98f : 0.72f) * scale);
            }
            else
            {
                // Slung low across the back, a little askew, with its strap up to the shoulder.
                scale = 0.54f / Mathf.Max(0.1f, b.size.x);
                turn *= Quaternion.Euler(0f, 0f, 10f);
                at = new Vector3(0f, -0.02f, BackZ + 0.01f - b.max.z * scale);
            }
            GameObject go = Shapes.Mesh(_gear, "Bag", kit.Mesh, kit.Materials[0], at, turn);
            go.transform.localScale = Vector3.one * scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterials = kit.Materials;
            _renderers.Add(r);
        }
    }
}
