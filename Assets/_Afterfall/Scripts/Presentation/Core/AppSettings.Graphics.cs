using UnityEngine;

namespace Afterfall.Presentation
{
    public sealed partial class AppSettings
    {
        /// <summary>The sizes the world can be drawn at, of the window's own; anything below 1 is scaled up and sharpened.</summary>
        internal static readonly float[] SceneScales = { 1f, 0.85f, 0.75f, 0.67f };

        /// <summary>One of <see cref="SceneScales"/>. The interface is always drawn at full size.</summary>
        public float SceneScale = 1f;

        internal const float Darkest = 0.5f, Brightest = 1.5f;

        /// <summary>How bright the world is shown, <see cref="Darkest"/> to <see cref="Brightest"/>; the shadows change most, white stays white.</summary>
        public float Brightness = 1f;

        partial void LoadGraphics()
        {
            SceneScale = Mathf.Clamp(PlayerPrefs.GetFloat(Prefix + "sceneScale", 1f), 0.5f, 1f);
            Brightness = Mathf.Clamp(PlayerPrefs.GetFloat(Prefix + "brightness", 1f), Darkest, Brightest);
        }

        partial void SaveGraphics()
        {
            PlayerPrefs.SetFloat(Prefix + "sceneScale", SceneScale);
            PlayerPrefs.SetFloat(Prefix + "brightness", Brightness);
        }
    }
}
