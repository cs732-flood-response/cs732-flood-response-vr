using FloodResponse.Core;

namespace FloodResponse.AI
{
    /// <summary>
    /// Predefined offline guidance used when the AI service is unreachable or times out
    /// (requirement: fallback if the service fails). Pure C#, unit tested. Short answers for VR panels.
    /// </summary>
    public static class FallbackKnowledgeBase
    {
        public const string Prefix = "[SANAD offline - field guide] ";

        struct Rule
        {
            public string[] Keywords;
            public string Answer;
            public Rule(string answer, params string[] keywords) { Answer = answer; Keywords = keywords; }
        }

        static readonly Rule[] Rules =
        {
            // first: "who should I rescue first?" also contains "rescue" and "first" (same keywords as the backend mock)
            // Reem's priority (Stage 10): Abu Fahad before the driver
            new Rule("Cut the power first. The driver is safe on the roof for now. Abu Fahad is old and near the electricity, so he comes first. Then rescue the driver.",
                     "rescue first", "save first", "help first", "who first", "who to rescue", "who to save", "who should i rescue",
                     "who should i save", "who should i help", "driver or abu", "abu fahad or the driver", "abu fahad or driver", "which person"),
            // Stage 13b: shortened to fit the VR panel (220 characters with the prefix), same three points
            new Rule("Never walk into moving water: 30 cm can sweep an adult away. Keep to the pavements, away from the strong water round the car. All places are on one side: no need to cross the street.",
                     "underpass", "tunnel", "route", "path", "shortcut", "wade", "walk through", "cross the water", "deep", "flooded road",
                     "cross", "strong water"),
            new Rule("Take Abu Fahad's hand and walk him back along the pavement, buildings on your right, to the ambulance beside the Civil Defense truck. Never into the strong water.",
                     "take abu fahad", "his hand", "hold his hand", "escort", "ambulance", "walk him", "bring abu fahad"),
            new Rule("Take the lifebuoy from the Civil Defense truck. Stand on the pharmacy pavement under the red PHARMACY sign, throw it to the driver and pull him across. Never wade in.",
                     "driver", "rescue", "lifebuoy", "buoy", "trapped", "drowning", "pull him"),
            new Rule("Each pharmacy doorway needs 2 filled 20 kg bags (marked OK) on the marked spots, 4 in total. The pile is on the lot right beside the pharmacy (red PHARMACY sign). Torn bags wash out.",
                     "sandbag", "bag", "barrier", "gap", "pharmacy door", "doorway"),
            new Rule("Breaker order: C (main supply), then B (generator transfer), then A (shop circuits).",
                     "breaker", "switch", "order", "sequence", "electric", "power", "board", "fuse", "spark"),
            new Rule("Scene safety first: the sparking shop board can make the water live and kill in seconds. Isolate the power, then Abu Fahad, then the driver; the drain comes later.",
                     "hazard", "first", "priority", "urgent", "drain", "car", "assess", "most important"),
            // Stage 13c: shortened to fit the VR panel (220 characters with the prefix), same points
            new Rule("Abu Fahad won't leave his shop. Be respectful - no orders or threats. Give him a real reason: the water is rising, the flood wave is coming, his life matters more than his goods.",
                     "abu fahad", "owner", "shopkeeper", "old man", "convince", "persuade", "refuse", "leave"),
            new Rule("The safe floor is the pharmacy terrace (red crescent). After the sandbags, go back to the driver under the red PHARMACY sign: you go up together. Abu Fahad stays with the ambulance crew.",
                     "pharmacy", "safe", "crescent", "upstairs", "floor", "terrace", "finish", "end", "complete", "where do i go"),
            new Rule("The water keeps rising. The bar at the top of your view shows the time left, and every wrong decision costs time. Work steadily.",
                     "time", "timer", "wave", "how long", "hurry", "rain", "rising"),
            new Rule("Desktop: mouse look, WASD move, click to use, R radio, H task details. Quest: left stick move, trigger select, grip grab, Y radio, X task details.",
                     "control", "how do i move", "grab", "teleport", "turn", "button", "trigger", "grip", "radio", "details", "help"),
        };

        public static string Answer(string question, MissionPhase phase)
        {
            string q = (question ?? "").ToLowerInvariant();
            foreach (var rule in Rules)
                foreach (var k in rule.Keywords)
                    if (q.Contains(k)) return Prefix + rule.Answer;
            return Prefix + PhaseGuidance(phase);
        }

        public static string PhaseGuidance(MissionPhase phase)
        {
            switch (phase)
            {
                case MissionPhase.NotStarted:   return "Read the alert on the table screen at the start point, then select START RESPONSE to begin.";
                case MissionPhase.Assess:        return "On the table at the start point, select the sparking shop board (ELECTRICAL) first: scene safety comes first.";
                case MissionPhase.IsolatePower:  return "Follow the yellow arrow along the pavement, buildings on your left, to the ABU FAHAD - GENERAL STORE sign. Switch the wall board's breakers off: C, then B, then A.";
                case MissionPhase.ConvinceOwner: return "Talk to Abu Fahad at his door, under the ABU FAHAD - GENERAL STORE sign. Be respectful, no orders: the water is rising and his life matters more than his goods.";
                case MissionPhase.EscortOwner:   return "The driver is safe on the roof for now. Abu Fahad comes first: take his hand and walk him back along the pavement, buildings on your right, to the ambulance beside the truck.";
                case MissionPhase.RescueDriver:  return "Take the lifebuoy from the Civil Defense truck, follow the yellow arrow to the pharmacy pavement under the red PHARMACY sign, throw it to the driver and pull him across.";
                case MissionPhase.BuildBarrier:  return "Block both pharmacy doorways: 2 filled 20 kg bags on the marked spots at each door, 4 in total. Check each bag on the pile beside the red PHARMACY sign first.";
                case MissionPhase.MoveUp:        return "Go back to the driver at the pharmacy wall, under the red PHARMACY sign. You go up to the pharmacy terrace together.";
                case MissionPhase.Complete:      return "Response complete. Select RESTART on the results in front of you (Enter on the PC) to try again.";
                case MissionPhase.Failed:        return "The water rose too high. Select RESTART on the results in front of you (Enter on the PC) to try again.";
                default: return "Follow the task shown at the top of your view (H / X for the details).";
            }
        }
    }
}
