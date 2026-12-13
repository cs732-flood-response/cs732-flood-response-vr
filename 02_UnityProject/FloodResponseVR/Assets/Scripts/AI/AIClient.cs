using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace FloodResponse.AI
{
    /// <summary>
    /// Thin HTTP client for the team's AI backend (03_AIBackend). The Unity build never holds an API key:
    /// the backend owns the Anthropic credential and exposes POST /api/ask.
    /// </summary>
    public class AIClient
    {
        readonly AIConfig _config;
        public AIClient(AIConfig config) { _config = config; }

        public IEnumerator Ask(AIRequest request, Action<AIResponse, string> onDone)
        {
            return Post<AIResponse>("/api/ask", JsonUtility.ToJson(request), r => r != null && !string.IsNullOrEmpty(r.answer), (r, ms) => r.latencyMs = ms, onDone);
        }

        /// <summary>One turn of the conversation with Abu Fahad (the server keeps the history and decides "convinced").</summary>
        public IEnumerator AskNpc(NpcRequest request, Action<NpcResponse, string> onDone)
        {
            return Post<NpcResponse>("/api/npc/abu-fahad", JsonUtility.ToJson(request), r => r != null && !string.IsNullOrEmpty(r.reply), (r, ms) => r.latencyMs = ms, onDone);
        }

        IEnumerator Post<T>(string path, string json, Func<T, bool> valid, Action<T, int> setLatency, Action<T, string> onDone) where T : class
        {
            string url = _config.backendUrl.TrimEnd('/') + path;
            using (var www = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
            {
                www.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                www.downloadHandler = new DownloadHandlerBuffer();
                www.SetRequestHeader("Content-Type", "application/json");
                www.timeout = Mathf.Max(1, Mathf.CeilToInt(_config.timeoutSeconds));

                float start = Time.realtimeSinceStartup;
                UnityWebRequestAsyncOperation op;
                try { op = www.SendWebRequest(); }
                catch (Exception e) { onDone?.Invoke(null, "request: " + e.Message); yield break; }
                yield return op;
                int latency = Mathf.RoundToInt((Time.realtimeSinceStartup - start) * 1000f);

#if UNITY_2020_2_OR_NEWER
                bool failed = www.result != UnityWebRequest.Result.Success;
#else
                bool failed = www.isNetworkError || www.isHttpError;
#endif
                if (failed)
                {
                    onDone?.Invoke(null, "network: " + www.error);
                    yield break;
                }

                T response = null;
                try { response = JsonUtility.FromJson<T>(www.downloadHandler.text); }
                catch (Exception e) { onDone?.Invoke(null, "parse: " + e.Message); yield break; }

                if (!valid(response))
                {
                    onDone?.Invoke(null, "empty answer");
                    yield break;
                }
                setLatency(response, latency);
                onDone?.Invoke(response, null);
            }
        }

        public IEnumerator Health(Action<bool> onDone)
        {
            using (var www = UnityWebRequest.Get(_config.backendUrl.TrimEnd('/') + "/health"))
            {
                www.timeout = 3;
                UnityWebRequestAsyncOperation op;
                try { op = www.SendWebRequest(); }
                catch (Exception e) { Debug.LogWarning("[SANAD] health check skipped: " + e.Message); onDone?.Invoke(false); yield break; }
                yield return op;
#if UNITY_2020_2_OR_NEWER
                onDone?.Invoke(www.result == UnityWebRequest.Result.Success);
#else
                onDone?.Invoke(!(www.isNetworkError || www.isHttpError));
#endif
            }
        }
    }
}
