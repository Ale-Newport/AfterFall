#if AFTERFALL_URP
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
        /// <summary>Draws the world at a share of the window's size in the present graphics quality.</summary>
        public static void Apply(float scale)
        {
#if AFTERFALL_URP && !UNITY_EDITOR
            // The editor would write this into the pipeline's asset.
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline) Set(pipeline, scale);
#endif
        }

#if AFTERFALL_URP
        public static void Set(UniversalRenderPipelineAsset pipeline, float scale)
        {
            pipeline.renderScale = scale;
            // At full size the pass would only cost time.
            pipeline.upscalingFilter = scale < 1f ? UpscalingFilterSelection.FSR : UpscalingFilterSelection.Auto;
        }
#endif
    }
}
