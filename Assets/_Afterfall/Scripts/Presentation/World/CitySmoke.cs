using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// One column of smoke or one burning house, drawn with the Afterfall/CitySmoke shader. What lies beyond the camera's view
    /// is drawn nearer and smaller, but behind everything solid that can still be made out: a ridge or a row of houses on
    /// this side of it hides its foot.
    /// </summary>
    internal sealed class CitySmoke
    {
        /// <summary>Beyond this it is drawn at this distance (m): there the haze has swallowed nearly all of the hills and houses.</summary>
        private const float DrawnAt = 2400f;

        /// <summary>The share of a shorter view (the strategic camera's, the small worlds') within which it is drawn, with room for its height.</summary>
        private const float OfTheView = .75f;

        private static readonly int StateId = Shader.PropertyToID("_State");
        private static Material _material;

        private readonly Transform _root;
        private readonly MeshRenderer _renderer;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly Mesh _own;

        public Vector3 World;
        public float Yaw, Scale = 1f;

        /// <summary>How fast it thins out with distance: this much of the haze around everything else.</summary>
        public float Haze = .3f;

        /// <summary>Null when the shader is missing on this machine: then there is no smoke rather than pink squares.</summary>
        public static CitySmoke Create(Transform parent, Mesh mesh, bool owned)
        {
            if (_material == null)
            {
                Shader shader = Resources.Load<Shader>("CitySmoke");
                if (shader == null || !shader.isSupported) return null;
                FireMaterials.NeedNoise();
                _material = new Material(shader) { name = "city smoke" };
            }
            return new CitySmoke(parent, mesh, owned);
        }

        private CitySmoke(Transform parent, Mesh mesh, bool owned)
        {
            var go = new GameObject(mesh.name);
            _root = go.transform;
            _root.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            _renderer = go.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = _material;
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            if (owned) _own = mesh;
        }

        public bool Visible => _renderer != null && _renderer.enabled;

        /// <summary>
        /// Puts it where it is seen from <paramref name="eye"/> (Unity metres) by a camera that sees <paramref name="view"/> metres
        /// far, burning with <paramref name="strength"/> 0 to 1.
        /// </summary>
        public void Show(Vector3 eye, float view, float strength)
        {
            Vector3 at = Conversions.FromWorld(World);
            Vector3 way = at - eye;
            float flat = new Vector2(way.x, way.z).magnitude;
            // The haze thins it out more slowly than the houses in it: a column stands out against the sky.
            float clear = Mathf.Exp(-flat * RenderSettings.fogDensity * Haze);
            bool on = strength > 0.01f && clear > 0.03f;
            if (_renderer.enabled != on) _renderer.enabled = on;
            if (!on) return;
            float farthest = Mathf.Min(DrawnAt, view * OfTheView);
            float near = flat > farthest ? farthest / flat : 1f;
            _root.SetPositionAndRotation(eye + way * near, Quaternion.Euler(0f, Yaw, 0f));
            _root.localScale = Vector3.one * (Scale * near);
            _block.SetVector(StateId, new Vector4(strength, clear, CityLights.Night, 0f));
            _renderer.SetPropertyBlock(_block);
        }

        public void Hide()
        {
            if (_renderer.enabled) _renderer.enabled = false;
        }

        public void Remove()
        {
            if (_own != null) Object.Destroy(_own);
            if (_root != null) Object.Destroy(_root.gameObject);
        }
    }
}
