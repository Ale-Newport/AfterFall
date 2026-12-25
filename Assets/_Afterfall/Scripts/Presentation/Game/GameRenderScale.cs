using UnityEngine;
#if AFTERFALL_URP && UNITY_STANDALONE_OSX
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#endif

namespace Afterfall.Presentation
{
    /// <summary>Separate persistent GPU pressure from a slow simulation or an isolated hitch.</summary>
    public struct GpuBudget
    {
        private int _level, _samples, _gpuMisses, _wallMisses, _coolWindows, _headroom, _unavailable;
        public float Scale => _level == 0 ? 1f : _level == 1 ? .85f : .75f;

        public void Sample(double gpuMs, double frameMs)
        {
            if (!(gpuMs > 0) || double.IsInfinity(gpuMs))
            {
                if (++_unavailable >= 90) this = default;
                return;
            }
            _unavailable = 0;
            if (gpuMs < 10.5) _headroom++;
            if (gpuMs > 16.0) _gpuMisses++;
            if (frameMs > 1000.0 / 60) _wallMisses++;
            if (++_samples < 45) return;

            // GPU measurements can arrive several frames late. Compare windows
            // instead of requiring both misses to land on the very same frame.
            if (_gpuMisses >= 12 && _wallMisses >= 8)
            {
                if (_level < 2) _level++;
                _coolWindows = 0;
            }
            else if (_level > 0 && _headroom >= 40 && _gpuMisses <= 1 && _wallMisses <= 2)
            {
                if (++_coolWindows >= 6)
                {
                    _level--;
                    _coolWindows = 0;
                }
            }
            else _coolWindows = 0;
            _samples = _gpuMisses = _wallMisses = _headroom = 0;
        }
    }

    /// <summary>Own a temporary render scale only during High gameplay in the Mac player.</summary>
    internal sealed class GameRenderScale
    {
        public float Factor => _budget.Scale;
        private GpuBudget _budget;
#if AFTERFALL_URP && UNITY_STANDALONE_OSX
        public bool Active => _pipeline != null;
        private UniversalRenderPipelineAsset _pipeline;
        private readonly FrameTiming[] _timing = new FrameTiming[1];
        private float _original;
#else
        public bool Active => false;
#endif

        public void Restore()
        {
#if AFTERFALL_URP && UNITY_STANDALONE_OSX
            if (_pipeline != null && Factor < 1f) SceneResolution.Set(_pipeline, _original);
            _pipeline = null;
#endif
            _budget = default;
        }

        public void Update(bool enabled)
        {
#if AFTERFALL_URP && UNITY_STANDALONE_OSX
            if (Application.isEditor) return;
            var active = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (active != _pipeline || !enabled) Restore();
            if (!enabled || active == null) return;
            if (_pipeline == null)
            {
                if (active.name != "PC_RPAsset") return;
                _pipeline = active;
                _original = active.renderScale;
            }
            FrameTimingManager.CaptureFrameTimings();
            double gpu = FrameTimingManager.GetLatestTimings(1, _timing) > 0 ? _timing[0].gpuFrameTime : 0;
            float previous = Factor;
            _budget.Sample(gpu, Time.unscaledDeltaTime * 1000.0);
            if (previous != Factor) SceneResolution.Set(_pipeline, _original * Factor);
#endif
        }
    }
}
