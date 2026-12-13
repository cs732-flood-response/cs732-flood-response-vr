using System;
using System.IO;
using UnityEngine;

namespace FloodResponse.AI
{
    /// <summary>
    /// Appends every AI interaction to a CSV in Application.persistentDataPath (on Quest:
    /// /sdcard/Android/data/com.kau.floodresponse/files/ai_log.csv). Used as test evidence.
    /// </summary>
    public static class AITestLogger
    {
        static string Path => System.IO.Path.Combine(Application.persistentDataPath, "ai_log.csv");

        public static void Log(string question, string answer, string source, int latencyMs, string phase, string error)
        {
            try
            {
                bool exists = File.Exists(Path);
                using (var w = new StreamWriter(Path, true))
                {
                    if (!exists) w.WriteLine("timestamp,phase,question,answer,source,latency_ms,error");
                    w.WriteLine(string.Join(",",
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), Csv(phase), Csv(question), Csv(answer), Csv(source),
                        latencyMs.ToString(), Csv(error ?? "")));
                }
            }
            catch (Exception e) { Debug.LogWarning("[AITestLogger] " + e.Message); }
        }

        static string Csv(string s) => "\"" + (s ?? "").Replace("\"", "\"\"").Replace("\n", " ") + "\"";
    }
}
