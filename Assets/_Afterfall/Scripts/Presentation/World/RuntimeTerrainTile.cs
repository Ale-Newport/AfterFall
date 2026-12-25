using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>Owns the TerrainData, the control textures and the painted ground created for one streamed tile.</summary>
    public sealed class RuntimeTerrainTile : MonoBehaviour
    {
        private TerrainData _data;
        private Texture2D[] _controlMaps;
        private GroundTile _ground;

        public void Initialize(TerrainData data) => Initialize(data, null);

        internal void Initialize(TerrainData data, GroundTile ground)
        {
            _data = data;
            _ground = ground;
            _controlMaps = data.alphamapTextures;
        }

        private void OnDestroy()
        {
            if (_data != null) Destroy(_data);
            _ground?.Release();
            if (_controlMaps == null) return;
            foreach (var texture in _controlMaps)
                if (texture != null) Destroy(texture);
        }
    }
}
