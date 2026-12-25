using UnityEngine;

namespace Afterfall.Presentation
{
    public sealed partial class AppSettings
    {
        /// <summary>The sizes the world can be drawn at, of the window's own; anything below 1 is scaled up and sharpened.</summary>
        internal static readonly float[] SceneScales = { 1f, 0.85f, 0.75f, 0.67f };

        /// <summary>One of <see cref="SceneScales"/>. The interface is always drawn at full size.</summary>
        public float SceneScale = 1f;

        partial void LoadGraphics() => SceneScale = Mathf.Clamp(PlayerPrefs.GetFloat(Prefix + "sceneScale", 1f), 0.5f, 1f);

        partial void SaveGraphics() => PlayerPrefs.SetFloat(Prefix + "sceneScale", SceneScale);
    }
}
