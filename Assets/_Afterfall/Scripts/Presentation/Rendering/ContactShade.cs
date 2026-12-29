#if AFTERFALL_URP
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The soft shadow where a wall meets the floor, a cupboard its wall or a foot the ground: ambient occlusion from
    /// the depth texture at half size (AfterfallContact.shader), laid over the solid world before anything transparent
    /// is drawn. It needs no depth pass of its own. Part of PC_Renderer, which every quality above Low uses.
    /// </summary>
    public sealed class ContactShade : ScriptableRendererFeature
    {
        [SerializeField] private Shader _shader;

        [Tooltip("How far around a point is searched for what shades it, in metres.")]
        [SerializeField, Range(0.1f, 3f)] private float _radius = 0.8f;

        [SerializeField, Range(0f, 1f)] private float _strength = 1f;

        [Tooltip("It fades out between these distances from the camera, in metres.")]
        [SerializeField] private Vector2 _fade = new Vector2(45f, 70f);

        /// <summary>Whether it is drawn: the tour looks at a wall with it and without.</summary>
        internal static bool Shown = true;

        private Material _material;
        private Pass _pass;

        public override void Create()
        {
            _pass = new Pass { renderPassEvent = RenderPassEvent.BeforeRenderingTransparents };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            CameraType kind = renderingData.cameraData.cameraType;
            if (!Shown || _strength <= 0f || (kind != CameraType.Game && kind != CameraType.SceneView)) return;
            if (_material == null)
            {
                if (_shader == null || !_shader.isSupported) return;
                _material = CoreUtils.CreateEngineMaterial(_shader);
            }
            _pass.Set(_material, _radius, _strength, _fade);
            renderer.EnqueuePass(_pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(_material);
            _material = null;
        }

        private sealed class Pass : ScriptableRenderPass
        {
            private static readonly int ViewId = Shader.PropertyToID("_ContactView"), ShapeId = Shader.PropertyToID("_ContactShape");
            private static readonly string[] Names = { "Contact shade: horizon", "Contact shade: smooth", "Contact shade: lay over" };

            private Material _material;
            private float _radius, _strength;
            private Vector2 _fade;

            private sealed class Data
            {
                public Material Material;
                public TextureHandle From;
                public int Index;
            }

            public Pass() => ConfigureInput(ScriptableRenderPassInput.Depth);

            public void Set(Material material, float radius, float strength, Vector2 fade)
            {
                _material = material;
                _radius = radius;
                _strength = strength;
                _fade = fade;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                var camera = frame.Get<UniversalCameraData>();
                TextureHandle depth = resources.cameraDepthTexture;
                if (!depth.IsValid() || camera.camera.orthographic) return;

                RenderTextureDescriptor size = camera.cameraTargetDescriptor;
                int width = (size.width + 1) / 2, height = (size.height + 1) / 2;
                Matrix4x4 projection = camera.GetProjectionMatrix();
                _material.SetVector(ViewId, new Vector4(1f / projection.m00, 1f / projection.m11, width, height));
                _material.SetVector(ShapeId, new Vector4(_radius, _strength, _fade.x, 1f / Mathf.Max(_fade.y - _fade.x, 0.01f)));

                var half = new TextureDesc(width, height) { format = GraphicsFormat.R16G16_SFloat, name = "Contact shade", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                TextureHandle found = graph.CreateTexture(half), smooth = graph.CreateTexture(half);
                Draw(graph, 0, depth, depth, found);
                Draw(graph, 1, depth, found, smooth);
                Draw(graph, 2, depth, smooth, resources.activeColorTexture);
            }

            private void Draw(RenderGraph graph, int index, TextureHandle depth, TextureHandle from, TextureHandle to)
            {
                using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass<Data>(Names[index], out Data data))
                {
                    data.Material = _material;
                    data.From = from;
                    data.Index = index;
                    if (index != 1) builder.UseTexture(depth);
                    if (index != 0) builder.UseTexture(from);
                    builder.SetRenderAttachment(to, 0, index == 2 ? AccessFlags.ReadWrite : AccessFlags.WriteAll);
                    builder.SetRenderFunc(static (Data d, RasterGraphContext context) => Blitter.BlitTexture(context.cmd, d.From, new Vector4(1f, 1f, 0f, 0f), d.Material, d.Index));
                }
            }
        }
    }
}
#endif
