using System;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The height of whatever stands over each square metre around a point, so the shaders can keep rain off
    /// everything below a roof (AfterfallWet.hlsl). Rays cast down through the buildings on worker threads;
    /// the map lies on whole metres of the world and is only cast again when it no longer fits.
    /// </summary>
    internal sealed class RoofMap : IDisposable
    {
        public const int Size = 128;
        private const int Count = Size * Size;
        private const float Top = 600f, Open = -10000f;
        private static readonly int MapId = Shader.PropertyToID("_AfterfallRoofMap"), RectId = Shader.PropertyToID("_AfterfallRoofRect");

        private readonly Texture2D _map;
        private readonly int _mask;
        private NativeArray<RaycastCommand> _rays;
        private NativeArray<RaycastHit> _hits;
        private NativeArray<float> _heights;
        private JobHandle _cast;
        private Vector2 _corner; // world metres
        private bool _casting;

        public RoofMap()
        {
            _mask = Layers.Mask(Layers.Structure, Layers.Prop);
            _map = new Texture2D(Size, Size, TextureFormat.RFloat, false, true)
            {
                name = "Roof heights", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            _rays = new NativeArray<RaycastCommand>(Count, Allocator.Persistent);
            _hits = new NativeArray<RaycastHit>(Count, Allocator.Persistent);
            _heights = new NativeArray<float>(Count, Allocator.Persistent);
        }

        /// <summary>World metres at the middle of the published map (NaN before the first).</summary>
        public Vector2 Centre { get; private set; } = new Vector2(float.NaN, float.NaN);

        public bool Busy => _casting;

        /// <summary>The height of what covers a world point's square metre on the published map; NaN off the map.</summary>
        public float Over(Vector3 world)
        {
            // NaN before the first map makes both comparisons false.
            float x = world.x - Centre.x + Size / 2, z = world.z - Centre.y + Size / 2;
            return x >= 0f && x < Size && z >= 0f && z < Size ? _map.GetPixelData<float>(0)[(int)z * Size + (int)x] : float.NaN;
        }

        /// <summary>Starts casting a map around a world point; <see cref="Publish"/> finishes it on a later frame.</summary>
        public void Cast(Vector3 world)
        {
            if (_casting) return;
            _corner = new Vector2(Mathf.Floor(world.x) - Size / 2, Mathf.Floor(world.z) - Size / 2);
            Vector3 origin = Conversions.Origin;
            var rays = new Rays
            {
                Commands = _rays, X = _corner.x - origin.x + 0.5f, Z = _corner.y - origin.z + 0.5f,
                Query = new QueryParameters(_mask, false, QueryTriggerInteraction.Ignore, false)
            }.Schedule(Count, 1024);
            JobHandle hits = RaycastCommand.ScheduleBatch(_rays, _hits, 256, 1, rays);
            _cast = new Heights { Hits = _hits, Out = _heights }.Schedule(hits);
            JobHandle.ScheduleBatchedJobs();
            _casting = true;
        }

        /// <summary>Uploads a finished cast. True when a new map was published.</summary>
        public bool Publish()
        {
            if (!_casting || !_cast.IsCompleted) return false;
            Complete();
            _map.SetPixelData(_heights, 0);
            _map.Apply(false, false);
            Centre = _corner + new Vector2(Size * 0.5f, Size * 0.5f);
            Shader.SetGlobalTexture(MapId, _map);
            Shader.SetGlobalVector(RectId, new Vector4(_corner.x, _corner.y, 1f, Size));
            return true;
        }

        private void Complete()
        {
            _cast.Complete();
            _casting = false;
        }

        public void Dispose()
        {
            if (_casting) Complete();
            _rays.Dispose();
            _hits.Dispose();
            _heights.Dispose();
            Shader.SetGlobalVector(RectId, Vector4.zero);
            Shader.SetGlobalTexture(MapId, Texture2D.blackTexture);
            UnityEngine.Object.Destroy(_map);
        }

        private struct Rays : IJobParallelFor
        {
            [WriteOnly] public NativeArray<RaycastCommand> Commands;
            public QueryParameters Query;
            public float X, Z;

            public void Execute(int i) => Commands[i] = new RaycastCommand(new Vector3(X + i % Size, Top, Z + i / Size), Vector3.down, Query, Top * 2f);
        }

        // A lamp post or a sign is no roof: a cell needs a neighbour about as high.
        private struct Heights : IJob
        {
            [ReadOnly] public NativeArray<RaycastHit> Hits;
            [WriteOnly] public NativeArray<float> Out;

            public void Execute()
            {
                for (int z = 0; z < Size; z++)
                    for (int x = 0; x < Size; x++)
                    {
                        float h = At(x, z), first = Open, second = Open;
                        Widen(At(x - 1, z), ref first, ref second);
                        Widen(At(x + 1, z), ref first, ref second);
                        Widen(At(x, z - 1), ref first, ref second);
                        Widen(At(x, z + 1), ref first, ref second);
                        Out[z * Size + x] = Mathf.Min(h, second);
                    }
            }

            private float At(int x, int z)
            {
                RaycastHit hit = Hits[Mathf.Clamp(z, 0, Size - 1) * Size + Mathf.Clamp(x, 0, Size - 1)];
                return hit.distance > 0f ? hit.point.y : Open;
            }

            private static void Widen(float h, ref float first, ref float second)
            {
                if (h > first)
                {
                    second = first;
                    first = h;
                }
                else if (h > second) second = h;
            }
        }
    }
}
