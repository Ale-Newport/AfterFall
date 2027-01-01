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
            _pass?.Forget();
            _pass = new Pass { renderPassEvent = RenderPassEvent.BeforeRenderingTransparents + 1 };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            Shader.SetGlobalFloat(DrawnId, 0f);
            if (AirNow.Eye == null) _pass.Blind();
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
            _pass?.Forget();
            CoreUtils.Destroy(_material);
            _material = null;
        }

        private sealed class Pass : ScriptableRenderPass
        {
            private static readonly int BeamsId = Shader.PropertyToID("_AirBeams"), HalfId = Shader.PropertyToID("_AirHalf"), TextureId = Shader.PropertyToID("_AfterfallBeams");
            private static readonly int SeenId = Shader.PropertyToID("_AfterfallSeen"), SeenFromId = Shader.PropertyToID("_AfterfallSeenFrom"), SeenSizeId = Shader.PropertyToID("_AfterfallSeenSize");
            private static readonly string[] Names = { "Air: beams", "Air: smooth", "Air: lay over" };

            private Material _material;
            private RTHandle _seen;
            private int _seenFrame = -10;
            private Vector3 _seenFrom;

            private sealed class Kept
            {
                public Material Material;
                public TextureHandle Picture;
                public Matrix4x4 From;
                public Vector4 Size;
            }

            private sealed class Data
            {
                public Material Material;
                public TextureHandle From;
                public int Index;
            }

            public Pass() => ConfigureInput(ScriptableRenderPassInput.Depth);

            public void Set(Material material) => _material = material;

            /// <summary>No picture of the frame before: mirrors show the sky.</summary>
            public void Blind() => Shader.SetGlobalVector(SeenSizeId, Vector4.zero);

            public void Forget()
            {
                Blind();
                _seen?.Release();
                _seen = null;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                var camera = frame.Get<UniversalCameraData>();
                TextureHandle depth = resources.cameraDepthTexture;
                if (!depth.IsValid() || camera.camera.orthographic) return;

                TextureHandle beams = depth;
                TextureHandle shadows = resources.mainShadowsTexture;
                TextureHandle contact = frame.GetOrCreate<ContactShade.Pending>().Take();
                RenderTextureDescriptor size = camera.cameraTargetDescriptor;
                int width = (size.width + 1) / 2, height = (size.height + 1) / 2;
                _material.SetVector(HalfId, new Vector4(width, height, contact.IsValid() ? 1f : 0f, 0f));
                bool shining = AirNow.Beams.x > 0f && frame.Get<UniversalLightData>().mainLightIndex >= 0 && shadows.IsValid();
                if (shining)
                {
                    _material.SetVector(BeamsId, AirNow.Beams);
                    var half = new TextureDesc(width, height) { format = GraphicsFormat.R16G16_SFloat, name = "Air beams", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                    TextureHandle found = graph.CreateTexture(half);
                    beams = graph.CreateTexture(half);
                    Draw(graph, 0, depth, shadows, found);
                    Draw(graph, 1, depth, found, beams);
                }
                // The water, drawn after this, takes its beams from the same texture.
                Shader.SetGlobalFloat(DrawnId, shining ? 1f : 0f);
                Draw(graph, 2, depth, beams, resources.activeColorTexture, contact);
                Keep(graph, camera, depth, resources.cameraOpaqueTexture);
            }

            // Puddles, panes and water mirror the picture of the frame before: they are drawn while this one is still being made.
            private void Keep(RenderGraph graph, UniversalCameraData camera, TextureHandle depth, TextureHandle picture)
            {
                Vector3 eye = camera.worldSpaceCameraPos;
                // After a cut, a teleport or a shift of the floating origin it shows another place.
                // On a fast screen the main menu draws only every second frame or fewer.
                if (Time.frameCount - _seenFrame > Mathf.Max(1, OnDemandRendering.renderFrameInterval) || (eye - _seenFrom).sqrMagnitude > 9f) Blind();
                if (!picture.IsValid()) return;
                _seenFrame = Time.frameCount;
                _seenFrom = eye;
                var size = new RenderTextureDescriptor((camera.cameraTargetDescriptor.width + 1) / 2, (camera.cameraTargetDescriptor.height + 1) / 2, GraphicsFormat.R16G16B16A16_SFloat, 0);
                if (RenderingUtils.ReAllocateHandleIfNeeded(ref _seen, size, FilterMode.Bilinear, TextureWrapMode.Clamp, name: "Seen last frame"))
                {
                    Blind();
                    Shader.SetGlobalTexture(SeenId, _seen.rt);
                }
                using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass<Kept>("Air: keep", out Kept data))
                {
                    data.Material = _material;
                    data.Picture = picture;
                    data.From = camera.GetProjectionMatrix() * camera.GetViewMatrix();
                    data.Size = new Vector4(size.width, size.height, 1f, 0f);
                    builder.UseTexture(depth);
                    builder.UseTexture(picture);
                    builder.SetRenderAttachment(graph.ImportTexture(_seen), 0, AccessFlags.WriteAll);
                    // From here on, not while this frame's own ground is drawn.
                    builder.AllowGlobalStateModification(true);
                    builder.SetRenderFunc(static (Kept d, RasterGraphContext context) =>
                    {
                        Blitter.BlitTexture(context.cmd, d.Picture, new Vector4(1f, 1f, 0f, 0f), d.Material, 3);
                        context.cmd.SetGlobalMatrix(SeenFromId, d.From);
                        context.cmd.SetGlobalVector(SeenSizeId, d.Size);
                    });
                }
            }

            private void Draw(RenderGraph graph, int index, TextureHandle depth, TextureHandle from, TextureHandle to, TextureHandle contact = default)
            {
                using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass<Data>(Names[index], out Data data))
                {
                    data.Material = _material;
                    data.From = contact.IsValid() ? contact : from;
                    data.Index = index;
                    if (index != 1) builder.UseTexture(depth);
                    if (index != 2 || !from.Equals(depth)) builder.UseTexture(from);
                    if (contact.IsValid()) builder.UseTexture(contact);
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
