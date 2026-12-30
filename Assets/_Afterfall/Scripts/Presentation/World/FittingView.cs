using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>Reuses the solid collider from the plan. Never inserts another navigation obstacle.</summary>
    public sealed class FittingView : MonoBehaviour, IInteractable
    {
        public string Kind { get; private set; }

        /// <summary>What it is saved by (null for furniture that neither holds anything nor comes apart).</summary>
        public string Key { get; private set; }

        /// <summary>Whether it can be taken apart for its wood.</summary>
        public bool ComesApart { get; private set; }

        /// <summary>Whether things are kept in it.</summary>
        public bool Stores { get; private set; }

        private string _use, _prompt;
        private int _shown = -1;

        public static void Attach(GameObject go, string kind, string key = null)
        {
            var view = go.AddComponent<FittingView>();
            view.Kind = kind;
            view.Key = key;
            view.ComesApart = key != null && DismantleRules.ComesApart(kind);
            view.Stores = key != null && GameSession.ActionFor(kind) == FittingAction.Store;
            view._use = $"[E] {Verb(kind)} · {Label(kind)}";
        }

        public static string Label(string kind) => FittingNames.Of(kind);

        public static void Seat(Transform parent, Vector3 center, Quaternion rotation, Vector3 size)
        {
            var go = new GameObject("Seat") { layer = Layers.Interactable };
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(center, rotation);
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            box.isTrigger = true;
            Attach(go, "bench");
        }

        internal static string Verb(string kind)
        {
            switch (GameSession.ActionFor(kind))
            {
                case FittingAction.Examine: return "Examine wounds";
                case FittingAction.Exercise: return "Exercise";
                case FittingAction.Play: return kind == "screen" ? "Watch" : "Play";
                case FittingAction.Dry: return "Dry clothes";
                case FittingAction.Dishes: return "Clean a vessel";
                case FittingAction.Appliance: return kind == "water_cooler" ? "Drink" : "Prepare food or drink";
                case FittingAction.Store: return "Search";
                case FittingAction.Toilet: return "Use toilet";
                case FittingAction.Laundry: return "Wash clothes";
                case FittingAction.Wash: return kind == "sink" ? "Wash hands" : "Wash";
                case FittingAction.Workbench: case FittingAction.Craft: return "Craft";
                default: return kind == "altar" || kind == "plant" ? "Pause and reflect" : kind == "bed" || kind == "sofa" ? "Rest or sleep" : "Rest";
            }
        }

        /// <summary>What it is for, whether it has been searched or is empty, and that it comes apart when a tool for it is carried.</summary>
        public string Prompt(GameController gc)
        {
            if (Kind == "sink") return SinkPrompt(gc);
            FittedStore store = Stores ? gc.Session.World.StoreAt(Key) : null;
            int state = (store == null || store.Unsearched ? 0 : store.Contents.IsEmpty ? 1 : 2) + (ComesApart && gc.CanTakeApart ? 3 : 0);
            if (state == _shown) return _prompt;
            _shown = state;
            _prompt = _use + (state % 3 == 1 ? " (empty)" : state % 3 == 2 ? " (searched)" : "") + (state >= 3 ? "  · [Hold X] Take apart" : "");
            return _prompt;
        }

        // What a tap gives changes with every sip, so its words are looked up each time and only joined when they differ.
        private string _tap;

        private string SinkPrompt(GameController gc)
        {
            string now = gc.TapText(FocusPoint);
            if (now == _tap) return _prompt;
            _tap = now;
            return _prompt = $"[E] {now} · {Label(Kind)}";
        }

        /// <summary>Taken apart: nothing is left to use or bump into, and the floor is drawn again without it.</summary>
        public void Remove()
        {
            foreach (Collider c in GetComponents<Collider>()) c.enabled = false;
            enabled = false;
        }

        public Vector3 FocusPoint => transform.position;

        /// <summary>
        /// Where a hand takes something kept in it, from <paramref name="from"/>: on the top of a low piece, near the edge; at the
        /// nearest place on the outside of a tall one, whose doors stay shut.
        /// </summary>
        public Vector3 TakePoint(Vector3 from)
        {
            if (!TryGetComponent(out BoxCollider box)) return FocusPoint;
            var f = new Art.FurnitureFigures(box.size.x, box.size.z, box.size.y, false, false);
            System.Numerics.Vector3 foot = (box.center - Vector3.up * box.size.y * 0.5f).ToNumerics(), here = transform.InverseTransformPoint(from).ToNumerics() - foot;
            var at = f.FromFront ? Art.FurnitureReach.Outside(f, here) : Art.FurnitureReach.OnTop(f, here);
            // The navigation box can include a high back, tools or a rail above the surface.
            // From the front keep the hand in the clear strip nearest the survivor.
            if (here.Z >= f.HalfZ)
            {
                switch (Kind)
                {
                    case "armchair": at = new System.Numerics.Vector3(Mathf.Clamp(at.X, -.19f, .19f), .47f, .27f); break;
                    case "pew": at.Y = .51f; break;
                    case "toilet": at = new System.Numerics.Vector3(0, .49f, .219f); break;
                    case "workbench": case "trolley": at = new System.Numerics.Vector3(0, .8875f, f.HalfZ - .071f); break;
                    case "bathtub": at = new System.Numerics.Vector3(Mathf.Clamp(at.X, -.28f, .15f), .63f, .327f); break;
                    case "bench": at.X = Mathf.Clamp(at.X, -.69f, .30f); break;
                    case "desk": at.X = Mathf.Clamp(at.X, -.25f, .39f); at.Z = .266f; break;
                    case "sideboard": at.X = Mathf.Clamp(at.X, -.245f, .245f); at.Z = .136f; break;
                    case "kitchen": case "prep": at.X = 0; at.Y = .944f; break;
                }
            }
            return transform.TransformPoint((at + foot).Local());
        }
        public bool HoldToInteract => false;
        public bool PrimaryHarvests => false;
        public void InteractHeld(GameController gc, float dt) { }

        public void Interact(GameController gc)
        {
            if (!isActiveAndEnabled || !gc.InSight(this, FocusPoint)) return;
            Use(gc, Kind, Key, FocusPoint, this);
        }

        internal static void Use(GameController gc, string kind, string key, Vector3 point, FittingView piece = null)
        {
            // A bed or a sofa: a moment's rest or a night's sleep, as the player chooses.
            if (GameSession.TrySpotOn(kind, point.ToSim(), out SleepSpot spot))
            {
                gc.OpenSleep(spot);
                return;
            }
            if (kind == "sink" && gc.Session.CityWater(point.ToSim()))
            {
                gc.UseTap(point);
                return;
            }
            OpResult result = gc.Session.UseFitting(kind, key, point.ToSim(), out var store);
            if (result.Message.Length > 0) gc.Toast(result.Message, result.Ok ? Severity.Success : Severity.Warning);
            if (!result.Ok) return;
            if (store != null)
            {
                var origin = point.ToSim();
                gc.Player.TakeFrom(At(), true);
                gc.Ui.OpenContainer(store.Id, FittingNames.Title(kind), () => gc.Player.TakeFrom(At(), true));

                Vector3 At() => piece != null ? piece.TakePoint(gc.Player.transform.position) : origin.ToUnity();
                return;
            }
            if (piece != null && (kind == "bench" || kind == "armchair" || kind == "pew" || kind == "toilet" ||
                kind == "bathtub" || kind == "workbench" || kind == "washer"))
                gc.Player.TakeFrom(piece.TakePoint(gc.Player.transform.position), false);
            else gc.Player.Act(BodyAction.Reach, point);
            FittingAction action = GameSession.ActionFor(kind);
            if (action == FittingAction.Workbench || action == FittingAction.Craft) gc.Ui.OpenInventory();
        }
    }
}
