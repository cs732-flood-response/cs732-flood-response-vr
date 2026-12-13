using System;
using System.Collections.Generic;

namespace FloodResponse.Core
{
    /// <summary>Linear mission phases: the volunteer always has exactly one clear goal. Stage 13 (Reem): no separate
    /// alert-board task any more - the alert and briefing are on the start table's screen, read before START.</summary>
    public enum MissionPhase
    {
        NotStarted,     // the start table: alert, briefing and controls on its screen; START
        Assess,         // Task 1: choose the hazard to handle first on the start table (scene safety: electricity)
        IsolatePower,   // Task 2: switch the breakers on the shop wall off in the correct order
        ConvinceOwner,  // Task 3: convince Abu Fahad to leave his shop
        EscortOwner,    // Task 4: take Abu Fahad by the hand along the pavement to the ambulance at the start point
        RescueDriver,   // Task 5: take the lifebuoy from the truck, throw it to the driver and pull him to the pharmacy pavement
        BuildBarrier,   // Task 6: block both pharmacy doorways, 2 filled sandbags at each door (4 in total)
        MoveUp,         // Task 7: go back to the driver and go up to the pharmacy terrace together (the end)
        Complete,
        Failed
    }

    /// <summary>The seven scored objectives shown on the results screen (one per task).</summary>
    public enum ObjectiveId
    {
        AssessHazards,
        IsolatePower,
        ConvinceOwner,
        EscortOwner,
        RescueDriver,
        BuildBarrier,
        ReachSafeFloor
    }

    /// <summary>The three hazards listed on the situation console (ParkedCar = the stalled car with the driver).</summary>
    public enum HazardChoice { BlockedDrain, LiveElectricalPanel, ParkedCar }

    /// <summary>The states of the bags on the pile.</summary>
    public enum SandbagState { Filled, Torn, Empty }

    [Serializable]
    public class DecisionRecord
    {
        public string phase;
        public string description;
        public bool correct;
        public float timeSeconds;

        public DecisionRecord(string phase, string description, bool correct, float timeSeconds)
        {
            this.phase = phase;
            this.description = description;
            this.correct = correct;
            this.timeSeconds = timeSeconds;
        }
    }

    /// <summary>Plain C# snapshot of the mission. No Unity dependency so rules are unit-testable.</summary>
    public class MissionState
    {
        public const int ObjectiveCount = 7;

        public MissionPhase Phase = MissionPhase.NotStarted;
        public float ElapsedSeconds;
        /// <summary>Time added for wrong decisions (already included in ElapsedSeconds).</summary>
        public float PenaltySeconds;
        public readonly HashSet<ObjectiveId> Completed = new HashSet<ObjectiveId>();
        public readonly List<DecisionRecord> Decisions = new List<DecisionRecord>();
        public int AiInteractions;
        public int AiFallbackCount;
        public string LastDecisionDescription = "";

        public int CorrectDecisions { get { int n = 0; foreach (var d in Decisions) if (d.correct) n++; return n; } }
        public int Mistakes { get { int n = 0; foreach (var d in Decisions) if (!d.correct) n++; return n; } }
        public bool IsComplete(ObjectiveId id) => Completed.Contains(id);

        public void Reset()
        {
            Phase = MissionPhase.NotStarted;
            ElapsedSeconds = 0f;
            PenaltySeconds = 0f;
            Completed.Clear();
            Decisions.Clear();
            AiInteractions = 0;
            AiFallbackCount = 0;
            LastDecisionDescription = "";
        }
    }
}
