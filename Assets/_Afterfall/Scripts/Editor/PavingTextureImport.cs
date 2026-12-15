using System;
using UnityEditor;

namespace Afterfall.EditorTools
{
    internal sealed class PavingTextureImport : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/_Afterfall/Resources/Materials/KesselPaving/", StringComparison.Ordinal)) return;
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
