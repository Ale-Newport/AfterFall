#if AFTERFALL_URP
using System.Collections.Generic;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#endif

namespace Afterfall.Presentation
{
    /// <summary>
    /// The size the world is drawn at. Below full size the picture is scaled up along its edges and sharpened (FSR 1), which
    /// looks at one frame only: unlike a temporal method it cannot smear what moves.
    /// </summary>
    internal static class SceneResolution
    {
#if AFTERFALL_URP && !UNITY_EDITOR
        // What each quality was made to be drawn at (Low at 80 %), from before anything changed it.
        private static readonly Dictionary<UniversalRenderPipelineAsset, float> Authored = new Dictionary<UniversalRenderPipelineAsset, float>();
#endif

        /// <summary>
        /// Draws the world at a share of the size that the present graphics quality is made for: Low has fewer pixels than the
        /// window by itself, and the setting takes its share of those.
        /// </summary>
        public static void Apply(float scale)
        {
#if AFTERFALL_URP && !UNITY_EDITOR
            // The editor would write this into the pipeline's asset.
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline)) return;
            if (!Authored.TryGetValue(pipeline, out float whole)) Authored[pipeline] = whole = pipeline.renderScale;
            Set(pipeline, whole * scale);
#endif
        }

#if AFTERFALL_URP
        /// <summary>The scale itself (the adaptive scale works from what <see cref="Apply"/> left there).</summary>
        public static void Set(UniversalRenderPipelineAsset pipeline, float scale)
        {
            pipeline.renderScale = scale;
            // At full size the pass would only cost time.
            pipeline.upscalingFilter = scale < 1f ? UpscalingFilterSelection.FSR : UpscalingFilterSelection.Auto;
        }
#endif
    }
}
