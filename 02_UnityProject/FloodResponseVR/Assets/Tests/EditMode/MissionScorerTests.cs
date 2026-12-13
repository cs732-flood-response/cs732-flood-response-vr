using NUnit.Framework;
using FloodResponse.Core;

namespace FloodResponse.Tests
{
    public class MissionScorerTests
    {
        static MissionState Perfect(float seconds)
        {
            var s = new MissionState { Phase = MissionPhase.Complete, ElapsedSeconds = seconds };
            foreach (ObjectiveId id in System.Enum.GetValues(typeof(ObjectiveId))) s.Completed.Add(id);
            s.Decisions.Add(new DecisionRecord("Assess", "Hazard priority: LiveElectricalPanel", true, 30));
            s.Decisions.Add(new DecisionRecord("IsolatePower", "Breaker C", true, 90));
            s.Decisions.Add(new DecisionRecord("IsolatePower", "Breaker B", true, 95));
            s.Decisions.Add(new DecisionRecord("IsolatePower", "Breaker A", true, 100));
            s.Decisions.Add(new DecisionRecord("BuildBarrier", "Sandbag: Filled", true, 140));
            s.Decisions.Add(new DecisionRecord("BuildBarrier", "Sandbag: Filled", true, 150));
            s.Decisions.Add(new DecisionRecord("BuildBarrier", "Sandbag: Filled", true, 160));
            s.Decisions.Add(new DecisionRecord("BuildBarrier", "Sandbag: Filled", true, 170));
            s.Decisions.Add(new DecisionRecord("ConvinceOwner", "Abu Fahad: respect and a real safety reason", true, 250));
            return s;
        }

        [Test] public void PerfectFastRun_ScoresMaximumWithBonus()
        {
            Assert.AreEqual(160, MissionScorer.Calculate(Perfect(300f)));   // 7*15 + 9*5 + 10 (7 tasks, 4 sandbags)
            Assert.AreEqual("S", MissionScorer.Rank(160));
            Assert.AreEqual(7, MissionState.ObjectiveCount);
            Assert.AreEqual(MissionState.ObjectiveCount, System.Enum.GetValues(typeof(ObjectiveId)).Length);
        }
        [Test] public void SlowRun_LosesTimeBonus() => Assert.AreEqual(150, MissionScorer.Calculate(Perfect(10 * 60f)));
        [Test] public void StrongWaterWithAbuFahad_IsAMistake()
        {
            var s = Perfect(300f);
            s.Decisions.Add(new DecisionRecord("EscortOwner", "Walked into the strong water with Abu Fahad", false, 260));
            Assert.AreEqual(155, MissionScorer.Calculate(s));
            Assert.AreEqual(1, s.Mistakes);
        }
        [Test] public void Mistakes_SubtractPoints()
        {
            var s = Perfect(300f);
            s.Decisions.Add(new DecisionRecord("Assess", "Hazard priority: ParkedCar", false, 20));
            s.Decisions.Add(new DecisionRecord("BuildBarrier", "Sandbag: Torn", false, 130));
            s.Decisions.Add(new DecisionRecord("ConvinceOwner", "Abu Fahad: gave him an order / threatened him", false, 240));
            Assert.AreEqual(145, MissionScorer.Calculate(s));
            Assert.AreEqual(3, s.Mistakes);
            Assert.AreEqual(9, s.CorrectDecisions);
        }
        [Test] public void RankBands()
        {
            Assert.AreEqual("S", MissionScorer.Rank(130));
            Assert.AreEqual("A", MissionScorer.Rank(129));
            Assert.AreEqual("A", MissionScorer.Rank(110));
            Assert.AreEqual("B", MissionScorer.Rank(85));
            Assert.AreEqual("C", MissionScorer.Rank(55));
            Assert.AreEqual("D", MissionScorer.Rank(54));
        }
        [Test] public void Score_NeverNegative()
        {
            var s = new MissionState { Phase = MissionPhase.Failed };
            for (int i = 0; i < 10; i++) s.Decisions.Add(new DecisionRecord("x", "wrong", false, i));
            Assert.AreEqual(0, MissionScorer.Calculate(s));
        }
        [Test] public void FailedRun_GetsNoTimeBonus() { var s = Perfect(100f); s.Phase = MissionPhase.Failed; Assert.AreEqual(150, MissionScorer.Calculate(s)); }
        [Test] public void FormatTime_IsMinutesSeconds() => Assert.AreEqual("04:05", MissionScorer.FormatTime(245f));
        [Test] public void Reset_ClearsEverything()
        {
            var s = Perfect(10f); s.AiInteractions = 3; s.Reset();
            Assert.AreEqual(MissionPhase.NotStarted, s.Phase);
            Assert.AreEqual(0, s.Completed.Count);
            Assert.AreEqual(0, s.Decisions.Count);
            Assert.AreEqual(0, s.AiInteractions);
        }
    }
}
