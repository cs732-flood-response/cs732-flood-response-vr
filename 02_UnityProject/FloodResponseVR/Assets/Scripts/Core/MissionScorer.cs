namespace FloodResponse.Core
{
    /// <summary>
    /// Scoring rules (documented in the Technical Report, section 4.4).
    ///  +15 per completed objective (7 tasks = 105; Stage 13: the alert-board task was removed)
    ///  +5  per correct decision: the first hazard, each of the 3 breakers, each of the 4 filled bags in the pharmacy
    ///      doorways (2 per door), and convincing Abu Fahad (9 in a perfect run: +45)
    ///  -5  per mistake: a wrong hazard or breaker, a torn or empty bag tried in a doorway, wading into the fast water, an
    ///      order / a threat or a weak preset reply to Abu Fahad, walking into the strong water with Abu Fahad (score never
    ///      drops below 0)
    ///  +10 time bonus when the mission is completed in under the bonus threshold
    /// </summary>
    public static class MissionScorer
    {
        public const int PointsPerObjective = 15;
        public const int PointsPerCorrectDecision = 5;
        public const int PenaltyPerMistake = 5;
        public const int TimeBonus = 10;
        public const float TimeBonusThresholdSeconds = 6f * 60f;

        public static int Calculate(MissionState state)
        {
            int score = state.Completed.Count * PointsPerObjective;
            score += state.CorrectDecisions * PointsPerCorrectDecision;
            score -= state.Mistakes * PenaltyPerMistake;
            if (state.Phase == MissionPhase.Complete && state.ElapsedSeconds < TimeBonusThresholdSeconds)
                score += TimeBonus;
            return score < 0 ? 0 : score;
        }

        /// <summary>
        /// Letter rank shown on the results screen. A perfect fast run scores 160 (7 tasks 105 + 9 correct decisions
        /// [hazard, 3 breakers, 4 bags, Abu Fahad convinced] 45 + time bonus 10); a perfect run without the time bonus 150.
        /// Stage 13: the bands moved down by 15 with the alert-board task gone (same meaning as before): S needs 130, so a
        /// perfect run may have up to 6 mistakes (or 4 without the bonus).
        /// </summary>
        public static string Rank(int score)
        {
            if (score >= 130) return "S";
            if (score >= 110) return "A";
            if (score >= 85) return "B";
            if (score >= 55) return "C";
            return "D";
        }

        public static string FormatTime(float seconds)
        {
            if (seconds < 0) seconds = 0;
            int m = (int)(seconds / 60f);
            int s = (int)(seconds % 60f);
            return m.ToString("00") + ":" + s.ToString("00");
        }
    }
}
