using System.Collections.Generic;
using FloodResponse.Core;
using UnityEngine;

namespace FloodResponse.Interaction
{
    /// <summary>
    /// The sandbags across the two pharmacy doorways: several bag slots (BarrierGap, 2 per doorway), one shared status
    /// panel. Every filled bag lets less water in (Inflow); the objective completes when the last slot has its bag.
    /// </summary>
    public class SandbagBarrier : MonoBehaviour
    {
        public BarrierGap[] gaps;
        public UI.WorldTextPanel display;
        public const string Title = "PHARMACY SANDBAG BARRIER";

        public int OpenCount
        {
            get { int n = 0; if (gaps != null) foreach (var g in gaps) if (g != null && !g.Closed) n++; return n; }
        }

        public int Total => gaps != null ? gaps.Length : 0;

        /// <summary>1 = all slots open (full inflow), 0 = every doorway blocked (no water comes in).</summary>
        public float Inflow => Total == 0 ? 0f : OpenCount / (float)Total;

        void Awake()
        {
            if (gaps != null) foreach (var g in gaps) if (g != null) g.barrier = this;
        }

        void Start()
        {
            Show("");
            PointAtNextGap();
            if (MissionManager.Instance != null)
                MissionManager.Instance.MissionRestarted += () =>
                {
                    if (gaps != null) foreach (var g in gaps) if (g != null) g.ResetGap();
                    Show("");
                    PointAtNextGap();
                };
        }

        /// <summary>The objective marker always shows an open slot (the first one still open).</summary>
        void PointAtNextGap()
        {
            var target = GetComponent<ObjectiveTarget>();
            if (target == null || gaps == null) return;
            foreach (var g in gaps)
                if (g != null && !g.Closed) { target.pointAt = g.attachPoint != null ? g.attachPoint : g.transform; return; }
            target.pointAt = transform;
        }

        /// <summary>The open slot nearest to a point (horizontal distance), or null if none is within maxDistance.</summary>
        public BarrierGap NearestOpen(Vector3 p, float maxDistance)
        {
            BarrierGap best = null; float bestD = maxDistance;
            if (gaps != null)
                foreach (var g in gaps)
                {
                    if (g == null || g.Closed) continue;
                    float d = g.SnapDistance(p);
                    if (d <= bestD) { bestD = d; best = g; }
                }
            return best;
        }

        /// <summary>"West door 1/2   East door 0/2" (bags placed per doorway, in the order the slots are listed).</summary>
        public string PerDoorway()
        {
            var names = new List<string>(); var placed = new Dictionary<string, int>(); var total = new Dictionary<string, int>();
            if (gaps != null)
                foreach (var g in gaps)
                {
                    if (g == null) continue;
                    string n = string.IsNullOrEmpty(g.doorway) ? "Doorway" : g.doorway;
                    if (!names.Contains(n)) { names.Add(n); placed[n] = 0; total[n] = 0; }
                    total[n]++; if (g.Closed) placed[n]++;
                }
            var parts = new List<string>();
            foreach (var n in names) parts.Add(n + " " + placed[n] + "/" + total[n]);
            return string.Join("   ", parts);
        }

        public string Status()
        {
            int open = OpenCount, total = Total;
            if (open == 0) return Title + "\n\nALL " + total + " BAGS PLACED\nBoth doorways are blocked.\nThe water is held back.";
            return Title + "\n\nBAGS PLACED: " + (total - open) + " of " + total + "\n" + PerDoorway() +
                   (WaterAtDoors ? "\nWater is coming in." : "\nThe water is rising towards the doors.") + "\nPlace 2 FILLED bags at each door.";
        }

        // Stage 10h-2: the panel says "coming in" only once the flood has reached the doorways (EntranceInflow.Wetness)
        EntranceInflow[] _inflows;
        bool _wasWet;
        string _lastFeedback = "";

        public bool WaterAtDoors
        {
            get
            {
                if (_inflows == null || _inflows.Length == 0) _inflows = FindObjectsOfType<EntranceInflow>();
                foreach (var f in _inflows) if (f != null && f.Wetness >= 0.5f) return true;
                return false;
            }
        }

        void Update()
        {
            bool wet = WaterAtDoors;
            if (wet != _wasWet) { _wasWet = wet; Show(_lastFeedback); }
        }

        public void Show(string feedback)
        {
            _lastFeedback = feedback ?? "";
            display?.SetText(Status() + (string.IsNullOrEmpty(feedback) ? "" : "\n\n> " + feedback));
        }

        public void OnGapClosed(BarrierGap gap, string feedback)
        {
            Show(feedback);
            PointAtNextGap();
            if (OpenCount == 0) MissionManager.Instance?.CompleteObjective(ObjectiveId.BuildBarrier);
        }
    }
}
