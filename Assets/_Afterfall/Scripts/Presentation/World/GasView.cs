using Afterfall.Domain.AI;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>The gas over a burst body: soft yellow-green puffs that roll out, hang there and thin away.</summary>
    internal sealed class GasView : MonoBehaviour
    {
        private const int Puffs = 11;
        private const float RollOut = 0.7f, ThinOut = 2.5f;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Depth = Shader.PropertyToID("_Depth"), Feet = Shader.PropertyToID("_Feet"), Head = Shader.PropertyToID("_Head");
        private static Material _material;
        private static Mesh _card;
        private static MaterialPropertyBlock _tint;

        private readonly Transform[] _puffs = new Transform[Puffs];
        private readonly Renderer[] _drawn = new Renderer[Puffs];
        private GasCloud _cloud;
        private GameController _gc;

        public static GasView Create(Transform parent, GameController gc)
        {
            var go = new GameObject("Gas");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<GasView>();
            view._gc = gc;
            for (int i = 0; i < Puffs; i++)
            {
                GameObject puff = Shapes.Mesh(go.transform, "Puff", Card(), Material(), Vector3.zero, null, false);
                view._puffs[i] = puff.transform;
                view._drawn[i] = puff.GetComponent<Renderer>();
                view._drawn[i].receiveShadows = false;
            }
            return view;
        }

        /// <summary>Shows a cloud, or nothing (null).</summary>
        public void Show(GasCloud cloud)
        {
            if (_cloud == cloud && gameObject.activeSelf == (cloud != null)) return;
            _cloud = cloud;
            gameObject.SetActive(cloud != null);
            LateUpdate();
        }

        private void LateUpdate()
        {
            if (_cloud == null) return;
            transform.position = _cloud.Position.ToUnity();
            float age = GasCloud.HangSeconds - _cloud.Left, grown = 1f - Mathf.Pow(1f - Mathf.Clamp01(age / RollOut), 3f), thin = Mathf.SmoothStep(0f, 1f, _cloud.Left / ThinOut);
            Quaternion face = _gc.CameraRig.ViewTransform.rotation;
            if (_tint == null) _tint = new MaterialPropertyBlock();
            // Whoever stands in it is not cut in two where a puff meets them: the shader fades it there, by the depth of the
            // scene, or where none is kept by the place of the survivor.
            Material().SetFloat(Depth, FireMaterials.HasDepth ? 1f : 0f);
            if (_gc.Player != null && _gc.Player.Rig != null)
            {
                Vector3 feet = _gc.Player.transform.position;
                _tint.SetVector(Feet, new Vector4(feet.x, feet.y, feet.z, transform.position.y));
                _tint.SetVector(Head, _gc.Player.Rig.HeadPosition);
            }
            for (int i = 0; i < Puffs; i++)
            {
                float a = i * 2.399f + age * 0.09f * ((i & 1) == 0 ? 1f : -1f), out01 = i == 0 ? 0f : Mathf.Sqrt(i / (float)Puffs), size = (1.25f + 0.55f * Mathf.Repeat(i * 0.37f, 1f)) * (0.35f + 0.65f * grown) + age * 0.05f;
                float high = 0.38f * size + 0.7f * Mathf.Repeat(i * 0.618f, 1f) * grown + 0.08f * Mathf.Sin(age * 0.8f + i);
                _puffs[i].localPosition = new Vector3(Mathf.Cos(a) * out01 * GasCloud.Radius * 0.72f * grown, high, Mathf.Sin(a) * out01 * GasCloud.Radius * 0.72f * grown);
                _puffs[i].rotation = face * Quaternion.Euler(0f, 0f, i * 47f + age * (i % 3 - 1) * 9f);
                _puffs[i].localScale = Vector3.one * size;
                float shade = 0.82f + 0.18f * Mathf.Repeat(i * 0.73f, 1f);
                _tint.SetColor(BaseColor, new Color(0.6f * shade, 0.63f * shade, 0.27f * shade, (0.42f - 0.12f * out01) * thin * grown));
                _drawn[i].SetPropertyBlock(_tint);
            }
        }

        private static Mesh Card()
        {
            if (_card != null) return _card;
            _card = new Mesh { name = "Gas puff" };
            _card.SetVertices(new[] { new Vector3(-0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f), new Vector3(0.5f, -0.5f) });
            _card.SetUVs(0, new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) });
            _card.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            _card.RecalculateNormals();
            _card.RecalculateBounds();
            return _card;
        }

        private static Material Material()
        {
            if (_material != null) return _material;
            const int size = 64;
            var soft = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Gas", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                    float billow = 0.6f * Mathf.PerlinNoise(x * 0.09f + 3f, y * 0.09f + 7f) + 0.4f * Mathf.PerlinNoise(x * 0.21f, y * 0.21f + 19f);
                    float edge = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v) - (billow - 0.5f) * 0.35f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, edge * 1.7f) * (0.55f + 0.45f * billow) * (edge > 0f ? 1f : 0f));
                }
            soft.SetPixels32(pixels);
            soft.Apply(true, true);
            _material = new Material(Resources.Load<Shader>("Gas")) { name = "Gas" };
            _material.SetTexture("_BaseMap", soft);
            return _material;
        }
    }
}
