using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>Owns the TerrainData and control textures created for one streamed tile.</summary>
    public sealed class RuntimeTerrainTile : MonoBehaviour
    {
        private TerrainData _data;
        private Texture2D[] _controlMaps;

        public void Initialize(TerrainData data)
        {
            _data = data;
            _controlMaps = data.alphamapTextures;
        }

        private void OnDestroy()
        {
            if (_data != null) Destroy(_data);
            if (_controlMaps == null) return;
            foreach (var texture in _controlMaps)
                if (texture != null) Destroy(texture);
        }
    }
}
