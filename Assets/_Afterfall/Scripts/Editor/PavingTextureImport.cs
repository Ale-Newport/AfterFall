using System;
using UnityEditor;

namespace Afterfall.EditorTools
{
    internal sealed class PavingTextureImport : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            const string root = "Assets/_Afterfall/Resources/Materials/";
            bool architectural = assetPath.StartsWith(root + "ArcadeCeramic/", StringComparison.Ordinal) ||
                assetPath.StartsWith(root + "QuayBrick/", StringComparison.Ordinal);
            if (!architectural && !assetPath.StartsWith(root + "KesselPaving/", StringComparison.Ordinal) &&
                !assetPath.StartsWith(root + "HighwayAsphalt/", StringComparison.Ordinal) &&
                !assetPath.StartsWith(root + "BasinEarth/", StringComparison.Ordinal)) return;
            var texture = (TextureImporter)assetImporter;
            // AfterfallSurface reads uncompressed XY normal values from RG, unlike a TerrainLayer.
            texture.textureType = !architectural && assetPath.EndsWith("_normal.png", StringComparison.Ordinal)
                ? TextureImporterType.NormalMap : TextureImporterType.Default;
            texture.sRGBTexture = assetPath.EndsWith("_albedo.png", StringComparison.Ordinal);
            texture.mipmapEnabled = true;
            texture.streamingMipmaps = true;
            texture.anisoLevel = 4;
        }
    }
}
