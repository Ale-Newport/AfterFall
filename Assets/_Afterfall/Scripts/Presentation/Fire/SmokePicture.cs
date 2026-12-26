using UnityEngine;
using UnityEngine.Rendering;
#if AFTERFALL_URP
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
#endif

namespace Afterfall.Presentation
{
    /// <summary>
    /// Draws the <see cref="SmokeClouds"/> for the camera of the game: at half size into a picture of their own before the
    /// transparent things, then as one sheet before the flames, puffs and haloes. Those are told by a second picture how far away
    /// the smoke is, and take off themselves what it hides of them. While no cloud is in view none of it happens.
    /// </summary>
    internal sealed class SmokePicture
    {
        private static readonly int CoverId = Shader.PropertyToID("_Cover"), PictureId = Shader.PropertyToID("_AfterfallClouds"), FarId = Shader.PropertyToID("_AfterfallCloudsFar"), ThereId = Shader.PropertyToID("_AfterfallCloudsThere");

        private readonly SmokeClouds _clouds;
        private Material _cloud, _over;
        private Mesh _box, _sheet;
        private MeshRenderer _renderer;
        private Camera _view;

        /// <summary>Frames in which clouds were drawn since the game began (the tour).</summary>
        internal int Drawn { get; private set; }

        private SmokePicture(SmokeClouds clouds) => _clouds = clouds;

        internal static SmokePicture Create(Transform parent, SmokeClouds clouds)
        {
            var p = new SmokePicture(clouds)
            {
                _cloud = FireMaterials.Load("SmokeCloud"),
                _over = FireMaterials.Load("SmokeOver"),
                _box = MeshFactory.Box(Vector3.one),
                _sheet = new Mesh { name = "Sheet before the eye" }
            };
            p._sheet.SetVertices(new[] { new Vector3(0f, 0f), new Vector3(1f, 0f), new Vector3(0f, 1f), new Vector3(1f, 1f) });
            p._sheet.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
            p._sheet.bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f);
            var go = new GameObject("Smoke over the world");
            go.transform.SetParent(parent, false);
            p._renderer = Puffs.Draw(go, p._sheet, p._over);
#if AFTERFALL_URP
            p._pass = new Pass(p);
            Shader.SetGlobalTexture(PictureId, Texture2D.blackTexture);
            Shader.SetGlobalTexture(FarId, Texture2D.blackTexture);
            Shader.SetGlobalFloat(ThereId, 0f);
            RenderPipelineManager.beginCameraRendering += p.OnCamera;
#endif
            return p;
        }

        internal void Dispose()
        {
#if AFTERFALL_URP
            RenderPipelineManager.beginCameraRendering -= OnCamera;
            Shader.SetGlobalFloat(ThereId, 0f);
#endif
            Object.Destroy(_cloud);
            Object.Destroy(_over);
            Object.Destroy(_sheet);
        }

        /// <summary>There are clouds for <paramref name="view"/> to look for (null: none at all).</summary>
        internal void Show(Camera view)
        {
            _view = view;
            bool on = view != null;
            if (_renderer.enabled != on) _renderer.enabled = on;
        }

        /// <summary>The part of the view they cover.</summary>
        private void Cover(Camera view)
        {
            var low = new Vector2(1f, 1f);
            var high = Vector2.zero;
            for (int i = 0; i < SmokeClouds.Most; i++)
            {
                SmokeClouds.Cloud c = _clouds[i];
                if (!c.Used || !c.Seen) continue;
                if (c.Within > 0f)
                {
                    low = Vector2.zero;
                    high = Vector2.one;
                    break;
                }
                Vector3 middle = c.At.position;
                for (int k = 0; k < 8; k++)
                {
                    Vector3 p = view.WorldToViewportPoint(middle + new Vector3((k & 1) == 0 ? c.Low.x : c.High.x, (k & 2) == 0 ? c.Low.y : c.High.y, (k & 4) == 0 ? c.Low.z : c.High.z));
                    if (p.z < view.nearClipPlane)
                    {
                        low = Vector2.zero;
                        high = Vector2.one;
                        break;
                    }
                    low = Vector2.Min(low, p);
                    high = Vector2.Max(high, p);
                }
            }
            _over.SetVector(CoverId, new Vector4(Mathf.Clamp01(low.x - 0.004f), Mathf.Clamp01(low.y - 0.004f), Mathf.Clamp01(high.x + 0.004f), Mathf.Clamp01(high.y + 0.004f)));
        }

#if AFTERFALL_URP
        private Pass _pass;
        private UniversalAdditionalCameraData _data;
        private bool _there = true;

        // Only this camera's picture holds the clouds: mirrors, portraits and the map must not get its sheet.
        private void OnCamera(ScriptableRenderContext context, Camera camera)
        {
            bool mine = _view != null && camera == _view && _clouds.Look(camera) && camera.TryGetComponent(out _data);
            if (_there != mine)
            {
                _there = mine;
                Shader.SetGlobalFloat(ThereId, mine ? 1f : 0f);
                _renderer.forceRenderingOff = !mine;
            }
            if (!mine) return;
            Cover(camera);
            _data.scriptableRenderer.EnqueuePass(_pass);
            Drawn++;
        }

        private sealed class Pass : ScriptableRenderPass
        {
            private readonly SmokePicture _of;

            private sealed class Data
            {
                public SmokePicture Of;
            }

            public Pass(SmokePicture of)
            {
                _of = of;
                // After the haze and the beams, which the clouds fade into as everything see-through does.
                renderPassEvent = RenderPassEvent.BeforeRenderingTransparents + 1;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                RenderTextureDescriptor size = frame.Get<UniversalCameraData>().cameraTargetDescriptor;
                TextureHandle depth = resources.cameraDepthTexture;
                if (!depth.IsValid()) return;
                var half = new TextureDesc((size.width + 1) / 2, (size.height + 1) / 2)
                {
                    format = GraphicsFormat.R16G16B16A16_SFloat, name = "Clouds", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, clearBuffer = true, clearColor = Color.clear
                };
                TextureHandle picture = graph.CreateTexture(half);
                half.name = "Clouds, how far";
                TextureHandle far = graph.CreateTexture(half);
                using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass<Data>("Clouds", out Data data))
                {
                    data.Of = _of;
                    builder.UseTexture(depth);
                    // The shadows of the sun and the beams in the air go by their global names.
                    builder.UseAllGlobalTextures(true);
                    builder.SetRenderAttachment(picture, 0, AccessFlags.Write);
                    builder.SetRenderAttachment(far, 1, AccessFlags.Write);
                    builder.SetGlobalTextureAfterPass(picture, PictureId);
                    builder.SetGlobalTextureAfterPass(far, FarId);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc(static (Data d, RasterGraphContext context) => d.Of.Draw(context.cmd));
                }
            }
        }

        private void Draw(RasterCommandBuffer cmd)
        {
            for (int i = 0; i < SmokeClouds.Most; i++)
            {
                SmokeClouds.Cloud c = _clouds[i];
                if (c.Used && c.Seen) cmd.DrawMesh(_box, Matrix4x4.identity, _cloud, 0, c.Blast ? 1 : 0, c.Look);
            }
        }
#endif
    }
}
