using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// A window of a building that stands: the solid pane from the building's plan, what is done at it, and, once it was changed,
    /// how it looks. A window nobody touched stays in the batch of its floor. One that is opened, broken, drawn or boarded up is
    /// drawn on its own from then on; its pane leaves the batch at once, the rest of it when the floor has been made again.
    /// </summary>
    public sealed class WindowPane : MonoBehaviour, IInteractable
    {
        private static readonly Dictionary<string, WindowPane> Standing = new Dictionary<string, WindowPane>(StringComparer.Ordinal);
        private static readonly List<Vector3> Points = new List<Vector3>();

        private BoxCollider _box;
        private Mesh _glass, _room;
        private PlanBuilder.PaneRange _range;
        private bool _batched, _cutOut, _shuttered, _shutterKnown;
        private int _drawnAs;
        private GameObject _own;
        private int _shown = -1;
        private string _prompt;

        /// <summary>Which window it is.</summary>
        public PlanWindow Window { get; private set; }

        public string Key => Window.Key;

        /// <summary>The floor's batch still draws it as it was built.</summary>
        internal bool InBatch => _batched;

        internal static WindowPane Attach(GameObject go, PlanWindow window)
        {
            var pane = go.AddComponent<WindowPane>();
            pane.Window = window;
            pane._box = go.GetComponent<BoxCollider>();
            pane.Register();
            return pane;
        }

        /// <summary>The window with this key, if its floor stands.</summary>
        public static WindowPane At(string key) => key != null && Standing.TryGetValue(key, out WindowPane pane) && pane != null ? pane : null;

        /// <summary>The shut window whose pane a point lies on (where a stone or a round landed), or null.</summary>
        internal static WindowPane On(Vector3 point)
        {
            foreach (WindowPane pane in Standing.Values)
            {
                if (pane == null || pane._box == null || pane._box.isTrigger || !pane.isActiveAndEnabled) continue;
                if ((pane.transform.position - point).sqrMagnitude > 9f) continue;
                if ((pane._box.ClosestPoint(point) - point).sqrMagnitude < 0.03f) return pane;
            }
            return null;
        }

        private void OnEnable() => Register();

        private void Register()
        {
            // While a floor is made again its new windows wait inactive beside the old ones.
            if (Window != null && isActiveAndEnabled) Standing[Window.Key] = this;
        }

        private void OnDisable()
        {
            if (Window != null && Standing.TryGetValue(Window.Key, out WindowPane pane) && pane == this) Standing.Remove(Window.Key);
        }

        /// <summary>Where its glass lies in the meshes of its floor.</summary>
        internal void Batched(Mesh glass, Mesh room, PlanBuilder.PaneRange range)
        {
            _batched = true;
            _glass = glass;
            _room = room;
            _range = range;
        }

        /// <summary>Whether it is drawn by itself, as it was left at some time, and not with its floor.</summary>
        internal bool Redrawn => _own != null;

        /// <summary>Shows the window as it is now. True when the floor has to be made again without it.</summary>
        internal bool Show(WindowState state)
        {
            bool changed = WindowRules.Redrawn(Window, state);
            _box.isTrigger = WindowRules.Passable(state);
            int look = WindowRules.Planks(state) | (WindowRules.Broken(state) ? 8 : 0) | (WindowRules.Splinters(state) ? 16 : 0) | (WindowRules.Open(state) ? 32 : 0) | (WindowRules.Drawn(Window, state) ? 64 : 0);
            if (_own != null && look == _drawnAs) return _batched;
            _drawnAs = look;
            if (_batched && !_cutOut && !changed) return false;
            if (_batched && !_cutOut)
            {
                _cutOut = true;
                Collapse(_glass, _range.Glass, _range.GlassCount);
                Collapse(_room, _range.Room, _range.RoomCount);
            }
            if (_own != null) Destroy(_own);
            // The colliders hang in the building's own frame, and so does what is drawn.
            _own = PlanBuilder.BuildWindow(transform.parent, Window, state);
            return _batched;
        }

        private static void Collapse(Mesh mesh, int from, int count)
        {
            if (mesh == null || !mesh.isReadable || count == 0 || from + count > mesh.vertexCount) return;
            mesh.GetVertices(Points);
            for (int i = 1; i < count; i++) Points[from + i] = Points[from];
            mesh.SetVertices(Points);
        }

        /// <summary>Whether a point is on the room's side of it.</summary>
        internal bool Inside(Vector3 point)
        {
            Vector3 at = transform.parent.InverseTransformPoint(point);
            return (at.x - Window.X) * Window.OutX + (at.z - Window.Z) * Window.OutZ < 0f;
        }

        private bool Shuttered(GameController gc)
        {
            if (_shutterKnown) return _shuttered;
            _shutterKnown = true;
            return _shuttered = gc.Session.Windows.ShutterDown(Window);
        }

        // ------------------------------------------------------------------ what is done at it

        /// <summary>What it is and what can be done, worked out again only when one of those changes.</summary>
        public string Prompt(GameController gc)
        {
            if (Shuttered(gc)) return null;
            float eased = gc.Easing(Key);
            if (eased >= 0f) return $"Easing the window open… {eased * 100f:0}%";
            WindowState s = gc.Session.World.WindowAt(Key);
            int planks = WindowRules.Planks(s);
            bool inside = Inside(gc.Player.transform.position), drawn = WindowRules.Drawn(Window, s);
            int look = planks | (WindowRules.Broken(s) ? 8 : 0) | (WindowRules.Splinters(s) ? 16 : 0) | (WindowRules.Open(s) ? 32 : 0) | (inside ? 64 : 0) | (drawn ? 128 : 0)
                | (gc.CanUnboard ? 256 : 0) | (gc.CanBoardUp ? 512 : 0);
            if (look == _shown) return _prompt;
            _shown = look;
            string text = planks > 0 ? $"Window, boarded up ({planks} plank{(planks == 1 ? "" : "s")})" : "";
            void Add(string more) => text += (text.Length > 0 ? " · " : "") + more;
            if (planks == 0)
                Add(WindowRules.Splinters(s) ? "[E] Climb through, over the splinters" : WindowRules.Passable(s) ? "[E] Climb through" : Window.Fixed ? "Window" : "[Hold E] Open the window");
            switch (Services.KeyRules.AtWindow(s, false))
            {
                case Services.HeldJob.UnboardWindow:
                    if (gc.CanUnboard) Add("[Hold X] Take the planks off");
                    break;
                case Services.HeldJob.ClearWindow: Add("[Hold X] Clear the glass out"); break;
                case Services.HeldJob.ShutWindow: Add("[Hold X] Shut the window"); break;
                case Services.HeldJob.SmashWindow: Add("[Hold X] Break the glass"); break;
            }
            if (inside && Window.Dress != WindowDress.None) Add(Window.Dress == WindowDress.Curtains ? (drawn ? "[R] Open the curtains" : "[R] Draw the curtains") : (drawn ? "[R] Raise the blind" : "[R] Lower the blind"));
            if (gc.CanBoardUp && planks < Domain.Construction.PlankRules.MaxPlanks && Services.KeyRules.AtWindow(s, true) == Services.HeldJob.BoardWindow) Add("[Hold F] Nail up a plank");
            return _prompt = text;
        }

        public Vector3 FocusPoint => transform.position;
        public bool HoldToInteract => true;
        public bool PrimaryHarvests => false;
        public void Interact(GameController gc) => gc.UseWindow(this);
        public void InteractHeld(GameController gc, float dt) => gc.EaseWindow(this, dt);
    }

    /// <summary>Sight past windows: a pane stops a body and a blow, not a look.</summary>
    internal static class GlassSight
    {
        private const int Panes = 6;

        /// <summary>Whether nothing solid but glass is between two points. (Curtains and planks: <see cref="WindowMap.Hidden"/>.)</summary>
        public static bool Clear(Vector3 from, Vector3 to)
        {
            Vector3 way = (to - from).normalized;
            for (int i = 0; i <= Panes; i++)
            {
                if (!Physics.Linecast(from, to, out RaycastHit hit, Layers.SolidMask, QueryTriggerInteraction.Ignore)) return true;
                if (!hit.collider.TryGetComponent(out WindowPane _)) return false;
                // On from within the pane: a ray does not meet the box it starts in.
                from = hit.point + way * 0.02f;
                if (Vector3.Dot(to - from, way) <= 0f) return true;
            }
            return false;
        }
    }
}
