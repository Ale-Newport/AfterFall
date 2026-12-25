using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// A furnished building made in one piece (Millbrook's apartment houses): when furniture in it has been taken apart it is
    /// made again without it, worked out on a worker and swapped in once whole.
    /// </summary>
    public sealed class RefittablePlan : MonoBehaviour
    {
        private static readonly List<RefittablePlan> Standing = new List<RefittablePlan>();

        private BuildingPlan _plan;
        private readonly List<GameObject> _made = new List<GameObject>();
        private bool _checked, _stale, _busy;
        private GameObject _next;

        public static void Attach(GameObject building, BuildingPlan plan)
        {
            if (plan == null) return;
            var view = building.AddComponent<RefittablePlan>();
            view._plan = plan;
            foreach (Transform child in building.transform) view._made.Add(child.gameObject);
        }

        private PlacedPlan _placed;

        /// <summary>The buildings near a place, for the light in their rooms.</summary>
        internal static void Lit(List<RoomLighting.Candidate> near, Vector3 at, float reach)
        {
            foreach (RefittablePlan b in Standing)
            {
                float distance = Vector3.Distance(at, b.transform.position) - Mathf.Max(b._plan.Width, b._plan.Depth) * 0.5f;
                if (distance > reach) continue;
                if (b._placed == null) b._placed = new PlacedPlan { Plan = b._plan, Origin = b.transform.position.ToSim(), Yaw = b.transform.eulerAngles.y };
                near.Add(new RoomLighting.Candidate { Placed = b._placed, Lit = new LitStoreys(0, Mathf.Min(2, b._plan.Floors - 1)), Distance = distance });
            }
        }

        private void OnEnable() => Standing.Add(this);

        private void OnDisable()
        {
            Standing.Remove(this);
            if (!_busy) return;
            // Its coroutine ends here: start over when the building is back.
            _busy = _checked = false;
            if (_next != null) Destroy(_next);
        }

        /// <summary>A piece was taken apart in the building with this plan.</summary>
        public static void Refit(string planId)
        {
            foreach (RefittablePlan b in Standing)
                if (b._plan.Id == planId) b._stale = true;
        }

        /// <summary>Starts what needs making again, one building a call: those that just appeared with furniture missing, and those that lost some.</summary>
        public static void Work(GameController gc)
        {
            for (int i = 0; i < Standing.Count; i++)
            {
                RefittablePlan b = Standing[i];
                if (b._busy || (b._checked && !b._stale)) continue;
                HashSet<int> gone = gc.Session.World.RemovedIn(b._plan.Id);
                Dictionary<string, WindowState> windows = gc.Session.World.WindowsIn(b._plan.Id);
                b._checked = true;
                b._stale = false;
                if (gone == null && windows == null) continue;
                b._busy = true;
                b.StartCoroutine(b.Remake(gc, gone, windows));
                return;
            }
        }

        private IEnumerator Remake(GameController gc, HashSet<int> gone, Dictionary<string, WindowState> windows)
        {
            BuildingPlan plan = _plan;
            Task<PlanBuilder.FloorWork> work = gc.PrepareScenery(() => PlanBuilder.PrepareFloor(plan, -1, gone, windows));
            while (!work.IsCompleted) yield return null;
            if (work.IsFaulted)
            {
                Debug.LogException(work.Exception);
                _busy = false;
                yield break;
            }
            GameObject next = _next = new GameObject("Refitted");
            next.SetActive(false);
            next.transform.SetParent(transform, false);
            while (!PlanBuilder.Realize(next.transform, work.Result, CityBuildingViews.SliceBudgetMs)) yield return null;
            StreamedMeshes.TakeOwnership(next, work.Result.Glass, work.Result.Room);
            Shapes.SetLayerRecursive(next, gameObject.layer);
            foreach (GameObject old in _made)
                if (old != null) Destroy(old);
            _made.Clear();
            _made.Add(next);
            next.SetActive(true);
            if (gc.ShowWindows(work.Result)) _stale = true;
            _next = null;
            _busy = false;
        }
    }
}
