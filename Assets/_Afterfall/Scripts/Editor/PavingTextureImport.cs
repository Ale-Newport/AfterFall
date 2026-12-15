using System;
using UnityEditor;

namespace Afterfall.EditorTools
{
    internal sealed class PavingTextureImport : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            const string root = "Assets/_Afterfall/Resources/Materials/";
            if (!assetPath.StartsWith(root + "KesselPaving/", StringComparison.Ordinal) &&
                !assetPath.StartsWith(root + "HighwayAsphalt/", StringComparison.Ordinal) &&
                !assetPath.StartsWith(root + "BasinEarth/", StringComparison.Ordinal)) return;
            var texture = (TextureImporter)assetImporter;
            texture.textureType = assetPath.EndsWith("_normal.png", StringComparison.Ordinal)
                ? TextureImporterType.NormalMap : TextureImporterType.Default;
            texture.sRGBTexture = assetPath.EndsWith("_albedo.png", StringComparison.Ordinal);
            texture.mipmapEnabled = true;
            texture.streamingMipmaps = true;
            texture.anisoLevel = 4;
        }
    }
}
