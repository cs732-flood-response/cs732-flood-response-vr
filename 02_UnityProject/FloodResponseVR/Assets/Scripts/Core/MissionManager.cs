using System;
using System.Collections.Generic;
using UnityEngine;

namespace FloodResponse.Core
{
    /// <summary>
    /// Central mission state machine. Everything else (panels, sockets, levers, NPC, HUD, AI)
    /// reports to this component and listens to its events. There is exactly one per scene.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class MissionManager : MonoBehaviour
    {
        public static MissionManager Instance { get; private set; }

        [Header("Rules")]
        [Tooltip("Soft time limit in seconds before the main flood wave reaches the street (mission failed). Set to 0 to disable.")]
        public float timeLimitSeconds = 20f * 60f;
        [Tooltip("Time lost for each wrong hazard choice on the start table.")]
        public float wrongHazardPenaltySeconds = 30f;

        [Header("Task details for each phase (shown when the player asks for them: H on desktop, X in VR)")]
        public string[] phaseInstructions =
        {
            "Read the alert on the table screen, then select START RESPONSE.",
            "Task 1 - Look at the street from the table, then select the hazard to handle FIRST (the buttons under the screen).",
            "Task 2 - Walk along the pavement to Abu Fahad's shop. On the board on the shop wall, switch the breakers OFF in the order of procedure 4.2 (ask SANAD if unsure).",
            "Task 3 - Talk to Abu Fahad at his shop door and convince him to leave.",
            "Task 4 - Take Abu Fahad's hand and walk him along the pavement to the ambulance at the start point. Keep him out of the strong water.",
            "Task 5 - Step 1: Take the lifebuoy from the side of the Civil Defense truck at the start point.",
            "Task 6 - Block both pharmacy doorways: 2 FILLED bags on the marked spots at each door (4 in total). The bag pile is on the lot right beside the pharmacy.",
            "Task 7 - Go back to the driver on the pharmacy pavement. You go up to the pharmacy terrace together.",
            "Response complete - you and the driver are on the safe floor, Abu Fahad is safe with the ambulance crew.",
            "The water rose too high. Mission failed."
        };

        [Tooltip("Short task title for the top bar of the view, per phase (same order as phaseInstructions).")]
        public string[] phaseTitles =
        {
            "Read the alert, press START",
            "Choose the first hazard",
            "Cut the power at the shop",
            "Convince Abu Fahad",
            "Take Abu Fahad to the ambulance",
            "Take the lifebuoy from the truck",
            "Sandbags at the pharmacy doors",
            "Go up with the driver",
            "Response complete",
            "Mission failed"
        };

        public MissionState State { get; private set; } = new MissionState();

        // ---- Events -----------------------------------------------------------------------
        public event Action<MissionPhase> PhaseChanged;
        public event Action<ObjectiveId> ObjectiveCompleted;
        public event Action<DecisionRecord> DecisionRecorded;
        public event Action<string, bool> FeedbackRaised;   // message, isPositive
        public event Action MissionRestarted;

        public bool IsRunning => State.Phase != MissionPhase.NotStarted &&
                                 State.Phase != MissionPhase.Complete &&
                                 State.Phase != MissionPhase.Failed;

        public float TimeRemaining => timeLimitSeconds <= 0 ? float.PositiveInfinity
                                                             : Mathf.Max(0f, timeLimitSeconds - State.ElapsedSeconds);

        public int CurrentScore => MissionScorer.Calculate(State);

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        void Update()
        {
            if (!IsRunning) return;
            State.ElapsedSeconds += Time.deltaTime;
            if (timeLimitSeconds > 0 && State.ElapsedSeconds >= timeLimitSeconds)
                SetPhase(MissionPhase.Failed);
        }

        // ---- Public API ---------------------------------------------------------------------
        public void StartMission()
        {
            if (State.Phase != MissionPhase.NotStarted) return;
            SetPhase(MissionPhase.Assess);                                  // Stage 13: the briefing is read before START
        }

        public void RestartMission()
        {
            State.Reset();
            MissionRestarted?.Invoke();
            SetPhase(MissionPhase.NotStarted);
        }

        [Tooltip("Task 5, step 2: shown once the lifebuoy has been taken.")]
        public string rescueStep2 = "Task 5 - Step 2: Go to the pharmacy pavement beside the car. Throw the lifebuoy to the driver and pull him across to you.";
        public string rescueStep2Title = "Throw the lifebuoy, pull the driver in";

        /// <summary>Task 5 has two steps: set by the lifebuoy when it is taken (reset on every phase change).</summary>
        public bool LifebuoyTaken { get; private set; }
        public void MarkLifebuoyTaken() { LifebuoyTaken = true; }

        /// <summary>The full task text (task details on demand).</summary>
        public string CurrentInstruction()
        {
            if (State.Phase == MissionPhase.RescueDriver && LifebuoyTaken) return rescueStep2;
            int i = (int)State.Phase;
            return i < phaseInstructions.Length ? phaseInstructions[i] : "";
        }

        /// <summary>The short task title for the top bar.</summary>
        public string CurrentTitle()
        {
            if (State.Phase == MissionPhase.RescueDriver && LifebuoyTaken) return rescueStep2Title;
            int i = (int)State.Phase;
            return i < phaseTitles.Length ? phaseTitles[i] : "";
        }

        /// <summary>Task number 1..7 of the current phase (0 before START and after the end).</summary>
        public int CurrentTaskNumber
        {
            get
            {
                int i = (int)State.Phase;
                return i >= (int)MissionPhase.Assess && i <= (int)MissionPhase.MoveUp ? i - (int)MissionPhase.Assess + 1 : 0;
            }
        }

        /// <summary>Marks an objective complete and advances the phase when appropriate.</summary>
        public void CompleteObjective(ObjectiveId id)
        {
            if (!IsRunning || State.Completed.Contains(id)) return;
            State.Completed.Add(id);
            ObjectiveCompleted?.Invoke(id);
            RaiseFeedback("Objective complete: " + Describe(id), true);

            switch (id)
            {
                case ObjectiveId.AssessHazards:  SetPhase(MissionPhase.IsolatePower); break;
                case ObjectiveId.IsolatePower:   SetPhase(MissionPhase.ConvinceOwner); break;
                case ObjectiveId.ConvinceOwner:  SetPhase(MissionPhase.EscortOwner); break;
                case ObjectiveId.EscortOwner:    SetPhase(MissionPhase.RescueDriver); break;
                case ObjectiveId.RescueDriver:   SetPhase(MissionPhase.BuildBarrier); break;
                case ObjectiveId.BuildBarrier:   SetPhase(MissionPhase.MoveUp); break;
                case ObjectiveId.ReachSafeFloor: SetPhase(MissionPhase.Complete); break;
            }
        }

        /// <summary>A wrong decision costs time: the clock jumps forward (the flood keeps rising meanwhile).</summary>
        public void AddTimePenalty(float seconds, string reason)
        {
            if (!IsRunning || seconds <= 0f) return;
            State.ElapsedSeconds += seconds;
            State.PenaltySeconds += seconds;
            RaiseFeedback("-" + Mathf.RoundToInt(seconds) + " s: " + reason, false);
        }

        public void RecordDecision(string description, bool correct)
        {
            if (!IsRunning) return;
            var rec = new DecisionRecord(State.Phase.ToString(), description, correct, State.ElapsedSeconds);
            State.Decisions.Add(rec);
            State.LastDecisionDescription = (correct ? "Correct: " : "Mistake: ") + description;
            DecisionRecorded?.Invoke(rec);
        }

        public void RegisterAiInteraction(bool usedFallback)
        {
            State.AiInteractions++;
            if (usedFallback) State.AiFallbackCount++;
        }

        public void RaiseFeedback(string message, bool positive) => FeedbackRaised?.Invoke(message, positive);

        public static string Describe(ObjectiveId id)
        {
            switch (id)
            {
                case ObjectiveId.AssessHazards:  return "Choose the most urgent hazard";
                case ObjectiveId.IsolatePower:   return "Isolate the power at the shop";
                case ObjectiveId.ConvinceOwner:  return "Convince Abu Fahad";
                case ObjectiveId.EscortOwner:    return "Abu Fahad safe at the ambulance";
                case ObjectiveId.RescueDriver:   return "Rescue the driver";
                case ObjectiveId.BuildBarrier:   return "Block the pharmacy doors (4 bags)";
                case ObjectiveId.ReachSafeFloor: return "Up to the safe floor with the driver";
                default: return id.ToString();
            }
        }

        /// <summary>Convenience list used by the results screen.</summary>
        public static IEnumerable<ObjectiveId> AllObjectives()
        {
            foreach (ObjectiveId id in Enum.GetValues(typeof(ObjectiveId))) yield return id;
        }

        void SetPhase(MissionPhase phase)
        {
            if (State.Phase == phase) return;
            State.Phase = phase;
            LifebuoyTaken = false;
            PhaseChanged?.Invoke(phase);
            // the tip is no longer raised as a feedback line: it is part of the task details the player opens on demand
            if (phase == MissionPhase.EscortOwner) RaiseFeedback(PriorityLine, true);
        }

        /// <summary>SANAD's priority line (Reem): why Abu Fahad goes before the driver.</summary>
        public const string PriorityLine = "SANAD: The driver is safe on the roof for now. Abu Fahad is old and near the electricity, so he comes first.";

        /// <summary>Short how-to for a phase (shown with the task details). Follow the ground ring and the arrow.</summary>
        public static string TipFor(MissionPhase phase)
        {
            switch (phase)
            {
                case MissionPhase.Assess:        return "Tip: point at one of the three blue buttons under the table screen and click / pull the trigger. A wrong choice costs 30 seconds.";
                case MissionPhase.IsolatePower:  return "Tip: stay on the pavement, away from the car. The marker shows which breaker is next: click it (desktop) or grab and pull it down (VR).";
                case MissionPhase.ConvinceOwner: return "Tip: walk up to Abu Fahad at his shop door. Choose a reply (1-3) or TYPE your own words.";
                case MissionPhase.EscortOwner:   return "Tip: click Abu Fahad / point at him and pull the trigger to take his hand. Walk along the pavement next to the houses; he keeps up with you and lets go only if you step into the strong water.";
                case MissionPhase.RescueDriver:  return "Tip: SANAD: the driver is safe on the roof for now. Throw from the pharmacy pavement - never walk into the fast water around the car.";
                case MissionPhase.BuildBarrier:  return "Tip: the bags are on the pile beside the pharmacy - check each one. Click a FILLED bag to pick it up, then click near a yellow marked spot at a door to place it.";
                case MissionPhase.MoveUp:        return "Tip: walk back to the driver on the pharmacy pavement. You go up to the terrace together.";
                default: return null;
            }
        }
    }
}
