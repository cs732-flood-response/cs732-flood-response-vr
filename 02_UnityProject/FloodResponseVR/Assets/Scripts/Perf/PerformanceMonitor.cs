using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FloodResponse.Perf
{
    /// <summary>
    /// Lightweight frame-time sampler. Every second it records average FPS, worst frame time and
    /// allocated memory; the samples are written to perf_log.csv in persistentDataPath when the mission
    /// ends or the app quits. Used for the "basic performance measurements" requirement.
    /// </summary>
    public class PerformanceMonitor : MonoBehaviour
    {
        public static float CurrentFps { get; private set; }

        readonly List<string> _rows = new List<string>();
        int _frames; float _accum; float _worst;

        void Start()
        {
            _rows.Add("t_seconds,avg_fps,worst_frame_ms,allocated_mb,phase");
            var mm = Core.MissionManager.Instance;
            if (mm != null) mm.PhaseChanged += p => { if (p == Core.MissionPhase.Complete || p == Core.MissionPhase.Failed) Flush(); };
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _frames++; _accum += dt; if (dt > _worst) _worst = dt;
            if (_accum >= 1f)
            {
                CurrentFps = _frames / _accum;
                float mb = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024f * 1024f);
                string phase = Core.MissionManager.Instance != null ? Core.MissionManager.Instance.State.Phase.ToString() : "";
                _rows.Add(string.Format("{0:0},{1:0.0},{2:0.0},{3:0},{4}", Time.realtimeSinceStartup, CurrentFps, _worst * 1000f, mb, phase));
                _frames = 0; _accum = 0f; _worst = 0f;
            }
        }

        void OnApplicationQuit() => Flush();
        void OnApplicationPause(bool pause) { if (pause) Flush(); }

        public void Flush()
        {
            try { File.WriteAllLines(Path.Combine(Application.persistentDataPath, "perf_log.csv"), _rows); }
            catch (System.Exception e) { Debug.LogWarning("[Perf] " + e.Message); }
        }
    }
}
