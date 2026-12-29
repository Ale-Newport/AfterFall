using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>A grave, with or without a marker, or the ashes of a pyre.</summary>
    internal sealed class GraveView : MonoBehaviour, IInteractable
    {
        internal GraveState Grave;
        internal GraveKind Shown;

        public bool HoldToInteract => false;
        public bool PrimaryHarvests => false;
        public Vector3 FocusPoint => transform.position + Vector3.up * 0.2f;

        /// <summary>Which way a heap of ash lies (0 to 3: as it is, mirrored across, along, or both): beside a pyre each lies another way.</summary>
        internal static int AshTurn(GraveState g, IReadOnlyList<GraveState> graves)
        {
            int before = 0;
            for (int i = 0; i < graves.Count && graves[i] != g; i++)
                if (graves[i].Kind == GraveKind.Ashes && Vec3.DistanceXZ(graves[i].Position, g.Position) < 6f) before++;
            return before & 3;
        }

        internal static GraveView Create(Transform parent, GraveState g, IReadOnlyList<GraveState> graves)
        {
            var go = new GameObject(g.Kind == GraveKind.Ashes ? "Ashes" : "Grave") { layer = Layers.Prop };
            go.transform.SetParent(parent, false);
            Vector3 at = g.Position.ToUnity(), up = Vector3.up;
            // It was made at the height of a body's feet; the ground under its middle may be another.
            if (Physics.Raycast(at + Vector3.up * 1.2f, Vector3.down, out RaycastHit hit, 3f, Layers.SolidMask, QueryTriggerInteraction.Ignore))
            {
                at = hit.point;
                up = hit.normal;
            }
            go.transform.SetPositionAndRotation(at, Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, g.Yaw, 0f));
            var view = go.AddComponent<GraveView>();
            view.Grave = g;
            view.Shown = g.Kind;
            if (g.Kind == GraveKind.Ashes)
            {
                // Several lie side by side after a pyre: turned or mirrored, and each of its own size, always the same at the same place.
                int turn = AshTurn(g, graves), x = Mathf.RoundToInt(g.Position.X * 50f), z = Mathf.RoundToInt(g.Position.Z * 50f);
                float side = (turn & 1) != 0 ? -1f : 1f, end = (turn & 2) != 0 ? -1f : 1f;
                Shapes.Mesh(go.transform, "Soot", view._soot = Scorched(go.transform, side, end), SootMaterial(), Vector3.zero, null, false);
                Transform ash = Shapes.Mesh(go.transform, "Ash", MeshFactory.Ashes(), MaterialLibrary.Surface(Art.Surface.Soil, Color.white, null, null, true, 0.12f), new Vector3(0f, Art.AshHeap.Lies, 0f), null, false).transform;
                ash.localScale = new Vector3(side * Mathf.Lerp(0.85f, 1.15f, Noise.Hash01(413, x, z)), Mathf.Lerp(0.85f, 1.1f, Noise.Hash01(414, x, z)), end * Mathf.Lerp(0.85f, 1.1f, Noise.Hash01(415, x, z)));
                ash.localRotation = Quaternion.Euler(0f, (Noise.Hash01(416, x, z) - 0.5f) * 24f, 0f);
                return view;
            }
            Shapes.Mesh(go.transform, "Mound", MeshFactory.GraveMound(), MaterialLibrary.Surface(Art.Surface.Soil, Color.white, null, null, true, 0.22f), Vector3.zero);
            if (g.Kind == GraveKind.Marked) Shapes.Mesh(go.transform, "Marker", MeshFactory.GraveMarker(), MaterialLibrary.Surface(Art.Surface.Wood, Color.white, null, null, true), Vector3.zero);
            var reach = new GameObject("Reach") { layer = Layers.Interactable };
            reach.transform.SetParent(go.transform, false);
            var box = reach.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, 0.25f, 0f);
            box.size = new Vector3(1.1f, 0.6f, 2.2f);
            return view;
        }

        private const int SootCells = 10;

        private static Material _sootMaterial;
        private Mesh _soot;

        /// <summary>The ground a fire has blackened: a sheet that lies on it, cell by cell. Its picture is mirrored across or along with -1.</summary>
        private static Mesh Scorched(Transform at, float side, float end)
        {
            const float halfWidth = 1.05f, halfLength = 1.6f;
            int n = SootCells + 1;
            var points = new Vector3[n * n];
            var uv = new Vector2[n * n];
            var normals = new Vector3[n * n];
            var tris = new int[SootCells * SootCells * 6];
            for (int i = 0, k = 0; i < n * n; i++)
            {
                int x = i % n, z = i / n;
                uv[i] = new Vector2(x / (float)SootCells, z / (float)SootCells);
                Vector3 p = at.TransformPoint(new Vector3((uv[i].x * 2f - 1f) * halfWidth, 0f, (uv[i].y * 2f - 1f) * halfLength));
                if (Physics.Raycast(p + Vector3.up * 0.8f, Vector3.down, out RaycastHit hit, 1.6f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) p = hit.point;
                points[i] = at.InverseTransformPoint(p + Vector3.up * Art.AshHeap.Soot);
                uv[i] = new Vector2(side < 0f ? 1f - uv[i].x : uv[i].x, end < 0f ? 1f - uv[i].y : uv[i].y);
                normals[i] = Vector3.up;
                if (x == SootCells || z == SootCells) continue;
                tris[k++] = i;
                tris[k++] = i + n;
                tris[k++] = i + n + 1;
                tris[k++] = i;
                tris[k++] = i + n + 1;
                tris[k++] = i + 1;
            }
            var mesh = new Mesh { name = "Scorched ground", vertices = points, uv = uv, normals = normals, triangles = tris };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Material SootMaterial()
        {
            if (_sootMaterial != null) return _sootMaterial;
            const int size = 128;
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                float x = (i % size + 0.5f) / size * 2f - 1f, y = (i / size + 0.5f) / size * 2f - 1f;
                float n = Sculpt.Noise3(new Vector3(x * 3.1f, y * 4.3f, 0.5f), 401) * 0.6f + Sculpt.Noise3(new Vector3(x * 11f, y * 15f, 2.5f), 402) * 0.4f;
                float a = Mathf.SmoothStep(0f, 1f, (0.98f - Mathf.Sqrt(x * x + y * y) - (n - 0.5f) * 0.7f) * 1.7f) * Mathf.Clamp01((1f - Mathf.Max(Mathf.Abs(x), Mathf.Abs(y))) * 9f);
                byte v = (byte)(14f + 16f * n);
                pixels[i] = new Color32(v, (byte)(v * 0.95f), (byte)(v * 0.9f), (byte)(a * 215f));
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Soot", wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return _sootMaterial = MaterialLibrary.UnlitTransparentTextured(texture);
        }

        private void OnDestroy()
        {
            if (_soot != null) Destroy(_soot);
        }

        public string Prompt(GameController gc) => Grave.Kind == GraveKind.Marked ? "A grave" :
            $"A grave · [E] Put up a marker ({CorpseRules.MarkerPlanks} plank, {CorpseRules.MarkerNails} nails)";

        public void Interact(GameController gc)
        {
            if (Grave.Kind != GraveKind.Mound) return;
            // The hammering only starts when there is something to put up.
            Inventory bag = gc.Session.Player.Inventory;
            if (bag.Available(DismantleRules.PlankItem) >= CorpseRules.MarkerPlanks && bag.Available(DismantleRules.NailItem) >= CorpseRules.MarkerNails)
                gc.Player.ActWith(gc.Session.InHandToHammer(), BodyAction.Hammer, transform.TransformPoint(new Vector3(0f, 0.6f, 1.1f)));
            OpResult r = gc.Session.MarkGrave(Grave.Position);
            gc.Toast(r.Message, r.Ok ? Severity.Success : Severity.Warning);
            if (r.Ok) gc.Audio.PlayAt("build", transform.position, 0.8f, 0.2f);
        }

        public void InteractHeld(GameController gc, float dt) { }
    }
}
