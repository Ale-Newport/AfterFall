using UnityEngine;
#if AFTERFALL_URP
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
#endif

namespace Afterfall.Presentation
{
    /// <summary>What the last step of the picture has to know of the air; <see cref="GroundMist"/> writes it every frame.</summary>
    internal static class AirNow
    {
        /// <summary>The camera that looks through the air of the world; null while there is none.</summary>
        public static Camera Eye;

        /// <summary>
        /// Dust per metre outside and in the room the eye is in, the share of its light it scatters evenly to all sides,
        /// and how far beams are followed, in metres.
        /// </summary>
        public static Vector4 Beams;
    }

#if AFTERFALL_URP
    /// <summary>
    /// The air between the eye and the world (AfterfallAirLight.shader): the sun's beams, followed through its shadow map
    /// at half size, then haze and mist, laid over the solid world before anything transparent is drawn. One full-screen
    /// pass, three while the sun or the moon shines. Part of PC_Renderer, which every quality above Low uses.
    /// </summary>
    public sealed class AirLight : ScriptableRendererFeature
    {
        [SerializeField] private Shader _shader;

        private static readonly int DrawnId = Shader.PropertyToID("_AfterfallBeamsDrawn");

        private Material _material;
        private Pass _pass;

        public override void Create()
        {
            _pass = new Pass { renderPassEvent = RenderPassEvent.BeforeRenderingTransparents };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            Shader.SetGlobalFloat(DrawnId, 0f);
            if (AirNow.Eye == null || renderingData.cameraData.camera != AirNow.Eye) return;
            if (_material == null)
            {
                if (_shader == null || !_shader.isSupported) return;
                _material = CoreUtils.CreateEngineMaterial(_shader);
            }
            _pass.Set(_material);
            renderer.EnqueuePass(_pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(_material);
            _material = null;
        }

        private sealed class Pass : ScriptableRenderPass
        {
            private static readonly int BeamsId = Shader.PropertyToID("_AirBeams"), HalfId = Shader.PropertyToID("_AirHalf"), TextureId = Shader.PropertyToID("_AfterfallBeams");
            private static readonly string[] Names = { "Air: beams", "Air: smooth", "Air: lay over" };

            private Material _material;

            private sealed class Data
            {
                public Material Material;
                public TextureHandle From;
                public int Index;
            }

            public Pass() => ConfigureInput(ScriptableRenderPassInput.Depth);

            public void Set(Material material) => _material = material;

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                var camera = frame.Get<UniversalCameraData>();
                TextureHandle depth = resources.cameraDepthTexture;
                if (!depth.IsValid() || camera.camera.orthographic) return;

                TextureHandle beams = depth;
                TextureHandle shadows = resources.mainShadowsTexture;
                bool shining = AirNow.Beams.x > 0f && frame.Get<UniversalLightData>().mainLightIndex >= 0 && shadows.IsValid();
                if (shining)
                {
                    RenderTextureDescriptor size = camera.cameraTargetDescriptor;
                    int width = (size.width + 1) / 2, height = (size.height + 1) / 2;
                    _material.SetVector(BeamsId, AirNow.Beams);
                    _material.SetVector(HalfId, new Vector4(width, height, 0f, 0f));
                    var half = new TextureDesc(width, height) { format = GraphicsFormat.R16G16_SFloat, name = "Air beams", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                    TextureHandle found = graph.CreateTexture(half);
                    beams = graph.CreateTexture(half);
                    Draw(graph, 0, depth, shadows, found);
                    Draw(graph, 1, depth, found, beams);
                }
                // The water, drawn after this, takes its beams from the same texture.
                Shader.SetGlobalFloat(DrawnId, shining ? 1f : 0f);
                Draw(graph, 2, depth, beams, resources.activeColorTexture);
            }

            private void Draw(RenderGraph graph, int index, TextureHandle depth, TextureHandle from, TextureHandle to)
            {
                using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass<Data>(Names[index], out Data data))
                {
                    data.Material = _material;
                    data.From = from;
                    data.Index = index;
                    if (index != 1) builder.UseTexture(depth);
                    if (index != 2 || !from.Equals(depth)) builder.UseTexture(from);
                    builder.SetRenderAttachment(to, 0, index == 2 ? AccessFlags.ReadWrite : AccessFlags.WriteAll);
                    if (index == 1) builder.SetGlobalTextureAfterPass(to, TextureId);
                    // The first pass reads the shadow map by its global name.
                    if (index == 0) builder.SetRenderFunc(static (Data d, RasterGraphContext context) => Blitter.BlitTexture(context.cmd, new Vector4(1f, 1f, 0f, 0f), d.Material, 0));
                    else builder.SetRenderFunc(static (Data d, RasterGraphContext context) => Blitter.BlitTexture(context.cmd, d.From, new Vector4(1f, 1f, 0f, 0f), d.Material, d.Index));
                }
            }
        }
    }
#endif
}
