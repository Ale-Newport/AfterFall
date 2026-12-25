using System.Collections.Generic;
using Afterfall.Domain.Construction;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    // The doors and furniture of a city floor stay in the simulation long after the survivor walked past the building
    // (CityInteriors.KeepRadius), but its storeys are taken down 22 m away. Behind the closed facade nobody can see them, and
    // each costs a draw call per pass and shadow cascade: they are drawn only while their storey stands. Their colliders,
    // contents and NavMesh obstacles stay as they are.
    public sealed partial class WorldSync
    {
        private readonly Dictionary<string, List<StructureView>> _fittings = new Dictionary<string, List<StructureView>>(System.StringComparer.Ordinal);

        /// <summary>The storeys of a city building changed: draws the doors and furniture on those that stand and no others.</summary>
        internal void ShowFittings(string building)
        {
            if (!_fittings.TryGetValue(building, out List<StructureView> views)) return;
            views.RemoveAll(v => v == null);
            if (views.Count == 0) _fittings.Remove(building);
            foreach (StructureView v in views)
                if (_gc.Session.World.Structures.TryGetValue(v.Id, out Structure s)) Draw(v, _gc.CityBuildings.Stands(building, s.Position));
        }

        private void AddFitting(Structure s, StructureView view)
        {
            if (s.PlayerBuilt || _gc.CityBuildings == null || !CityInteriors.BuildingOf(s.SeedKey, out string building)) return;
            if (!_fittings.TryGetValue(building, out List<StructureView> views)) _fittings[building] = views = new List<StructureView>();
            views.Add(view);
            if (!_gc.CityBuildings.Stands(building, s.Position)) Draw(view, false);
        }

        private static void Draw(StructureView view, bool shown)
        {
            foreach (Renderer r in view.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = !shown;
        }
    }
}
