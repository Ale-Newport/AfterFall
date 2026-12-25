using Afterfall.Core;

namespace Afterfall.Domain.World
{
    // A run is one survivor's game: every save of it shares its id, so several games live side by side.
    public sealed partial class WorldState
    {
        /// <summary>Which run this world belongs to, eight hexadecimal digits; "" in saves made before runs existed.</summary>
        public string RunId { get; set; } = "";

        /// <summary>What the player calls the run.</summary>
        public string RunName { get; set; } = "";

        /// <summary>Where the survivor is, by the names they have discovered: "Millbrook", "near Millbrook", or "" in the unknown.</summary>
        public string PlaceName()
        {
            if (Layout == null || Player == null) return "";
            Vec3 at = Player.Position;
            PoiInfo inside = null, near = null;
            float best = NearbyMetres;
            foreach (PoiInfo p in Layout.Pois)
            {
                if (!Exploration.DiscoveredPois.Contains(p.Id)) continue;
                float outside = Vec3.DistanceXZ(p.Center, at) - p.Radius;
                // The village rather than the forest around it.
                if (outside <= 0f && (inside == null || p.Radius < inside.Radius)) inside = p;
                if (outside >= best) continue;
                best = outside;
                near = p;
            }
            return inside != null ? inside.Name : near == null ? "" : "near " + near.Name;
        }

        private const float NearbyMetres = 1500f;
    }

    public sealed partial class GameSettings
    {
        /// <summary>The name of the map being played.</summary>
        public string WorldLabel() => IsCoast() ? "Kessel Coast" : WorldVersion >= 3 ? "Kessel Basin" : WorldVersion == 2 ? "Greater Millbrook" : "Millbrook Valley";
    }
}
