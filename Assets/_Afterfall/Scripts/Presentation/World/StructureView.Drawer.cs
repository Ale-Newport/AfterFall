using System.Collections;
using UnityEngine;

namespace Afterfall.Presentation
{
    // Only the drawer the survivor is pulling needs moving parts. The shared carcass, hitbox,
    // inventory and navigation stay put. Its two knobs are at the same offsets as Drawers().
    public sealed partial class StructureView
    {
        private Transform _drawer;
        private Coroutine _pull;
        private float _travel;
        private float DrawerY => .1f + 3.5f * (Def.SizeY - .14f) / 4f - .0125f;
        private float FaceZ => Def.SizeZ * .5f;

        internal bool CanPull(Vector3 from)
        {
            if (Def?.Visual != "drawers" || _setDown != null) return false;
            Vector3 local = transform.InverseTransformPoint(from);
            return local.z > FaceZ && Mathf.Abs(local.x) < Def.SizeX * .5f + .3f;
        }

        internal HandHold DrawerKnob(float side)
        {
            Vector3 at = new Vector3(Def.SizeX * .25f * side, DrawerY, FaceZ + .039f + _travel);
            return new HandHold(transform.TransformPoint(at), -transform.forward, Vector3.up, drawer: true);
        }

        internal void PullDrawer(float delay)
        {
            if (_pull != null) StopCoroutine(_pull);
            _pull = StartCoroutine(Pull(delay));
        }

        internal static float DrawerTravel(float from, float time)
        {
            float open = Mathf.SmoothStep(from, .191f, time / .21f);
            return open * (1f - Mathf.SmoothStep(0f, 1f, (time - .49f) / .29f));
        }

        private IEnumerator Pull(float delay)
        {
            yield return new WaitForSeconds(delay);
            if (_drawer == null) MakeDrawer();
            _drawer.parent.gameObject.SetActive(true);
            float from = _travel;
            for (float time = 0f; time < .78f; time += Time.deltaTime)
            {
                _travel = DrawerTravel(from, time);
                // The moving face is thicker. Start its knobs at the closed knobs,
                // including when the player pulls again before the drawer settles.
                _drawer.localPosition = new Vector3(0f, DrawerY, FaceZ - .036f + _travel);
                yield return null;
            }
            _travel = 0f;
            _drawer.parent.gameObject.SetActive(false);
            _pull = null;
        }

        private void MakeDrawer()
        {
            Transform root = new GameObject("Drawer runners").transform;
            root.SetParent(transform, false);
            Material oak = MaterialLibrary.Surface(Art.Surface.Wood, Conversions.ParseColor(Def.Color, new Color(.53f, .4f, .3f)));
            Material shadow = MaterialLibrary.Surface(Art.Surface.Wood, new Color(.115f, .082f, .053f));
            Material brass = MaterialLibrary.Surface(Art.Surface.Metal, new Color(.68f, .54f, .28f), .37f, .66f);
            float wide = Def.SizeX - .06f, tall = (Def.SizeY - .14f) / 4f - .025f;
            Shapes.Box(root, "Inside", shadow, new Vector3(0f, DrawerY, FaceZ + .043f), new Vector3(wide, tall, .003f), false);
            _drawer = new GameObject("Top drawer").transform;
            _drawer.SetParent(root, false);
            Shapes.BevelBox(_drawer, "Face", oak, new Vector3(0, 0, .044f), new Vector3(wide, tall, .019f), .004f, false);
            Shapes.Box(_drawer, "Bottom", oak, new Vector3(0, -.4f * tall, -.075f), new Vector3(wide - .033f, .012f, .22f), false);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Shapes.Box(_drawer, "Side", oak, new Vector3(sign * (wide * .5f - .021f), 0f, -.075f), new Vector3(.012f, tall * .78f, .22f), false);
                Shapes.BevelBox(_drawer, "Knob", brass, new Vector3(sign * Def.SizeX * .25f, 0, .064f), Vector3.one * .032f, .011f, false);
            }
            Shapes.SetLayerRecursive(root.gameObject, Layers.Structure);
        }
    }
}
