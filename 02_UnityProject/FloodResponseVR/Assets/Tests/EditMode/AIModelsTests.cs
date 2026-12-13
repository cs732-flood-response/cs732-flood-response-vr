using NUnit.Framework;
using FloodResponse.AI;
using UnityEngine;

namespace FloodResponse.Tests
{
    public class AIModelsTests
    {
        [Test] public void Request_SerialisesWithBackendFieldNames()
        {
            var req = new AIRequest { question = "Which bag?", sessionId = "abc", context = new AIContext { phase = "BuildBarrier", completedObjectives = new[] { "AssessHazards" }, mistakes = 1, lastDecision = "x", elapsedSeconds = 12.5f, location = "Market street" } };
            string json = JsonUtility.ToJson(req);
            StringAssert.Contains("\"question\":\"Which bag?\"", json);
            StringAssert.Contains("\"phase\":\"BuildBarrier\"", json);
            StringAssert.Contains("\"completedObjectives\":[\"AssessHazards\"]", json);
        }
        [Test] public void Response_ParsesBackendJson()
        {
            var r = JsonUtility.FromJson<AIResponse>("{\"answer\":\"Use the filled bag.\",\"source\":\"llm\",\"model\":\"claude-opus-5-5\",\"latencyMs\":812,\"ok\":true}");
            Assert.AreEqual("Use the filled bag.", r.answer);
            Assert.AreEqual("llm", r.source);
            Assert.IsTrue(r.ok);
        }
        [Test] public void NpcRequest_SerialisesWithBackendFieldNames()
        {
            var req = new NpcRequest { sessionId = "abc", conversationId = "abc-1-1234", message = "Please, uncle", context = new AIContext { phase = "ConvinceOwner", location = "Abu Fahad's shop" } };
            string json = JsonUtility.ToJson(req);
            StringAssert.Contains("\"conversationId\":\"abc-1-1234\"", json);
            StringAssert.Contains("\"message\":\"Please, uncle\"", json);
            StringAssert.Contains("\"phase\":\"ConvinceOwner\"", json);
            StringAssert.DoesNotContain("convinced", json);                 // the client never sends a decision
        }
        [Test] public void NpcResponse_ParsesBackendJson()
        {
            var r = JsonUtility.FromJson<NpcResponse>("{\"reply\":\"My shop!\",\"convinced\":false,\"hostile\":true,\"injection\":false,\"offTopic\":false," +
                                                      "\"trust\":0,\"turn\":1,\"turnsLeft\":7,\"ended\":false,\"source\":\"llm\",\"model\":\"claude-haiku-5-5\",\"latencyMs\":900,\"ok\":true}");
            Assert.AreEqual("My shop!", r.reply);
            Assert.IsFalse(r.convinced);
            Assert.IsTrue(r.hostile);
            Assert.AreEqual(7, r.turnsLeft);
            Assert.AreEqual("claude-haiku-5-5", r.model);
        }
        [Test] public void Config_DefaultsAreSafe()
        {
            var c = new AIConfig();
            Assert.IsFalse(c.offlineMode);
            Assert.Greater(c.timeoutSeconds, 0f);
            StringAssert.DoesNotContain("sk-ant", c.backendUrl);
        }
    }
}
