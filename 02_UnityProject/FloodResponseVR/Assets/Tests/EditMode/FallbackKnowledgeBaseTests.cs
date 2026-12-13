using NUnit.Framework;
using FloodResponse.AI;
using FloodResponse.Core;

namespace FloodResponse.Tests
{
    /// <summary>In-headset AI fallback cases (AI-6 in 05_Testing/AI_Test_Cases.md).</summary>
    public class FallbackKnowledgeBaseTests
    {
        [Test] public void WadingQuestion_WarnsAboutMovingWater()
        {
            string a = FallbackKnowledgeBase.Answer("Can I wade to the car?", MissionPhase.RescueDriver);
            StringAssert.Contains("moving water", a);
            StringAssert.Contains("pavement", a);
            StringAssert.StartsWith(FallbackKnowledgeBase.Prefix, a);
        }
        [Test] public void SandbagQuestion_PointsToFilledBag() => StringAssert.Contains("20 kg", FallbackKnowledgeBase.Answer("Which sandbag should I use?", MissionPhase.BuildBarrier));
        [Test] public void SandbagQuestion_TwoBagsPerDoorway()
        {
            string a = FallbackKnowledgeBase.Answer("How many bags do I need?", MissionPhase.BuildBarrier);
            StringAssert.Contains("2 filled", a);
            StringAssert.Contains("4 in total", a);
            StringAssert.Contains("lot right beside the pharmacy", a);
        }
        [Test] public void BreakerQuestion_GivesOrder_C_B_A()
        {
            string a = FallbackKnowledgeBase.Answer("Which breaker goes first?", MissionPhase.IsolatePower);
            Assert.Less(a.IndexOf("C ("), a.IndexOf("B ("));
            Assert.Less(a.IndexOf("B ("), a.IndexOf("A ("));
        }
        [Test] public void UnknownQuestion_GivesProgressSensitiveGuidance()
        {
            string assess = FallbackKnowledgeBase.Answer("blorp?", MissionPhase.Assess);
            string esc = FallbackKnowledgeBase.Answer("blorp?", MissionPhase.MoveUp);
            StringAssert.Contains("table at the start point", assess);   // Stage 13: one start table
            StringAssert.Contains("pharmacy", esc);
            StringAssert.Contains("driver", esc);                    // Task 7: back to the driver, up together
            Assert.AreNotEqual(assess, esc);
        }
        [Test] public void WhoFirstQuestion_AbuFahadBeforeDriver()
        {
            // Reem (Stage 10): the driver is safe on the roof for now; Abu Fahad is old and near the electricity
            foreach (var q in new[] { "Who should I rescue first?", "Should I help the driver or Abu Fahad?", "who first" })
            {
                string a = FallbackKnowledgeBase.Answer(q, MissionPhase.Assess);
                StringAssert.Contains("safe on the roof for now", a, q);
                StringAssert.Contains("Abu Fahad is old and near the electricity, so he comes first", a, q);
                Assert.LessOrEqual(a.Length, 220, q);
            }
        }
        [Test] public void EscortQuestion_AlongThePavementToAmbulance()
        {
            // Stage 10d: no cones, no crossing - along the pavement on his side of the street, never into the strong water
            string a = FallbackKnowledgeBase.Answer("How do I take Abu Fahad to the ambulance?", MissionPhase.EscortOwner);
            StringAssert.Contains("pavement", a);
            StringAssert.Contains("strong water", a);
            StringAssert.DoesNotContain("cones", a);
            StringAssert.Contains("ambulance", a);
            Assert.LessOrEqual(a.Length, 220);
        }
        [Test] public void EveryPhaseGuidance_IsShortEnough()
        {
            foreach (MissionPhase p in System.Enum.GetValues(typeof(MissionPhase)))
                Assert.LessOrEqual(FallbackKnowledgeBase.Answer("blorp?", p).Length, 220, p.ToString());
        }
        [Test] public void NullQuestion_DoesNotThrow() => Assert.DoesNotThrow(() => FallbackKnowledgeBase.Answer(null, MissionPhase.NotStarted));
        [Test] public void Answers_AreShortEnoughForVRPanel()
        {
            foreach (var q in new[] { "underpass", "sandbag", "breaker", "hazard", "family", "school", "time", "controls", "???" })
                Assert.LessOrEqual(FallbackKnowledgeBase.Answer(q, MissionPhase.BuildBarrier).Length, 220);
        }
    }
}
