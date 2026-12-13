using System;
using System.Collections;
using System.Collections.Generic;
using FloodResponse.Core;
using UnityEngine;

namespace FloodResponse.AI
{
    /// <summary>
    /// "SANAD" - the Civil Defense virtual assistant. Builds progress-sensitive context, asks the backend LLM, and falls
    /// back to the predefined knowledge base when the service is unavailable. Every interaction is logged
    /// (AITestLogger) so the team can paste real results into the test evidence.
    /// </summary>
    [DefaultExecutionOrder(-80)]
    public class AIAssistant : MonoBehaviour
    {
        public static AIAssistant Instance { get; private set; }

        public event Action<string> AnswerReady;      // final text shown to the player
        public event Action<bool> BusyChanged;

        public AIConfig Config { get; private set; }
        public bool Busy { get; private set; }
        public bool BackendReachable { get; private set; }

        AIClient _client;
        string _sessionId;
        public string LastSource { get; private set; } = "";

        void Awake()
        {
            Instance = this;
            Config = AIConfig.Load();
            _client = new AIClient(Config);
            _sessionId = Guid.NewGuid().ToString("N").Substring(0, 8);
        }

        void Start()
        {
            if (!Config.offlineMode) StartCoroutine(_client.Health(ok => BackendReachable = ok));
        }

        public void Ask(string question)
        {
            if (Busy || string.IsNullOrWhiteSpace(question)) return;
            StartCoroutine(AskRoutine(question.Trim()));
        }

        IEnumerator AskRoutine(string question)
        {
            SetBusy(true);
            var mm = MissionManager.Instance;
            MissionPhase phase = mm != null ? mm.State.Phase : MissionPhase.NotStarted;
            var request = new AIRequest { question = question, sessionId = _sessionId, context = BuildContext(mm) };

            AIResponse response = null; string error = null;
            if (Config.offlineMode) error = "offline mode";
            else yield return _client.Ask(request, (r, e) => { response = r; error = e; });

            string answer; bool usedFallback;
            if (response != null)
            {
                answer = Truncate(response.answer, Config.maxAnswerCharacters);
                usedFallback = response.source != "llm";
                LastSource = response.source;
            }
            else
            {
                answer = FallbackKnowledgeBase.Answer(question, phase);
                usedFallback = true;
                LastSource = "local_fallback";
                Debug.LogWarning("[SANAD] backend unavailable (" + error + "), using local fallback.");
            }

            mm?.RegisterAiInteraction(usedFallback);
            AITestLogger.Log(question, answer, LastSource, response != null ? response.latencyMs : -1, phase.ToString(), error);
            Audio.AudioManager.Play(Audio.AudioCue.UiClick, transform.position, 0.6f);
            AnswerReady?.Invoke(answer);
            SetBusy(false);
        }

        AIContext BuildContext(MissionManager mm)
        {
            var ctx = new AIContext { phase = "NotStarted", completedObjectives = new string[0], location = CurrentLocation() };
            if (mm == null) return ctx;
            ctx.phase = mm.State.Phase.ToString();
            var done = new List<string>();
            foreach (var o in mm.State.Completed) done.Add(o.ToString());
            ctx.completedObjectives = done.ToArray();
            ctx.mistakes = mm.State.Mistakes;
            ctx.lastDecision = mm.State.LastDecisionDescription;
            ctx.elapsedSeconds = mm.State.ElapsedSeconds;
            return ctx;
        }

        static string CurrentLocation()
        {
            Vector3 p = PlayerReference.FeetPosition;
            string zone = LocationZone.Nearest(p);
            if (!string.IsNullOrEmpty(zone)) return zone;
            return "Market street";
        }

        static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= max) return s;
            return s.Substring(0, max - 3).TrimEnd() + "...";
        }

        void SetBusy(bool busy) { Busy = busy; BusyChanged?.Invoke(busy); }
    }
}
