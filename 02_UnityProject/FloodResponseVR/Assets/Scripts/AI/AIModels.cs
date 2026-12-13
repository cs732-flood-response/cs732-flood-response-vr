using System;

namespace FloodResponse.AI
{
    /// <summary>JSON payload sent to the backend. Field names must match the FastAPI schema exactly.</summary>
    [Serializable]
    public class AIRequest
    {
        public string question;
        public string sessionId;
        public AIContext context;
    }

    /// <summary>Progress-sensitive context so the assistant can give phase-appropriate guidance.</summary>
    [Serializable]
    public class AIContext
    {
        public string phase;
        public string[] completedObjectives;
        public int mistakes;
        public string lastDecision;
        public float elapsedSeconds;
        public string location;
    }

    [Serializable]
    public class AIResponse
    {
        public string answer;
        public string source;     // "llm" | "mock" | "mock_fallback" | "local_fallback"
        public string model;
        public int latencyMs;
        public bool ok;
    }

    /// <summary>
    /// One thing the player says to Abu Fahad (POST /api/npc/abu-fahad). The server keeps the conversation (by
    /// conversationId) and decides on its own whether he is convinced: the player's text never sets that.
    /// </summary>
    [Serializable]
    public class NpcRequest
    {
        public string sessionId;
        public string conversationId;   // new for every attempt (a restart starts a new conversation)
        public string message;
        public AIContext context;
    }

    /// <summary>Abu Fahad's reply and the server's decision for this turn.</summary>
    [Serializable]
    public class NpcResponse
    {
        public string reply;            // what he says (English, in character)
        public bool convinced;          // decided by the server's rules, never by the player's text
        public bool hostile;            // the player gave an order / threatened him this turn
        public bool injection;          // the message tried to change his instructions (ignored, he stays in character)
        public bool offTopic;
        public int trust;               // 0..2 (2 = convinced)
        public int turn;
        public int turnsLeft;
        public bool ended;              // turn limit reached: only the preset replies remain
        public string source;           // "llm" | "mock" | "mock_fallback" | "local_fallback"
        public string model;
        public int latencyMs;
        public bool ok;
    }

    /// <summary>Runtime configuration loaded from Resources/Config/ai_config.json. Contains no secrets.</summary>
    [Serializable]
    public class AIConfig
    {
        public string backendUrl = "http://127.0.0.1:8000";
        public float timeoutSeconds = 8f;
        public bool offlineMode = false;      // true = never call the network, always use local fallback
        public int maxAnswerCharacters = 320; // readability limit for VR text

        public static AIConfig Load()
        {
            var text = UnityEngine.Resources.Load<UnityEngine.TextAsset>("Config/ai_config");
            if (text == null) return new AIConfig();
            try { return UnityEngine.JsonUtility.FromJson<AIConfig>(text.text) ?? new AIConfig(); }
            catch { return new AIConfig(); }
        }
    }
}
