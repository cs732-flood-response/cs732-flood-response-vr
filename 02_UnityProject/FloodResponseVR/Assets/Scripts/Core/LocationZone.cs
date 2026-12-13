using System.Collections.Generic;
using UnityEngine;

namespace FloodResponse.Core
{
    /// <summary>Named area used to tell SANAD where the volunteer is (staging area, Family house, school...).</summary>
    public class LocationZone : MonoBehaviour
    {
        public string locationName = "Street";
        static readonly List<LocationZone> All = new List<LocationZone>();

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        /// <summary>Name of the nearest zone, or null when the scene defines none.</summary>
        public static string Nearest(Vector3 p)
        {
            LocationZone best = null; float bestD = float.MaxValue;
            foreach (var z in All)
            {
                if (z == null) continue;
                Vector3 d = z.transform.position - p; d.y = 0;
                float m = d.sqrMagnitude;
                if (m < bestD) { bestD = m; best = z; }
            }
            return best != null ? best.locationName : null;
        }
    }
}
