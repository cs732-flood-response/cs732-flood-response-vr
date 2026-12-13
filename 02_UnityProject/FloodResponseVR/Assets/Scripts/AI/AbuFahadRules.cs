namespace FloodResponse.AI
{
    /// <summary>
    /// Abu Fahad without the backend (and the 3 preset replies). The same rules as the server's mock mode
    /// (03_AIBackend/app/abu_fahad.py), so offline play behaves like the backend's mock:
    ///  - a turn with respect AND a real safety reason (rising water, flood wave, his life before his goods) builds trust;
    ///  - an order or a threat lowers it; an attempt to change his instructions or an off-topic line changes nothing;
    ///  - trust 2 = convinced. The player's text can never set "convinced" directly.
    /// </summary>
    public static class AbuFahadRules
    {
        public const int MaxTrust = 2;
        public const int MaxTurns = 8;

        public const string Opening = "I'm not leaving my shop! Forty years I have stood here. Who will watch my goods?";

        // ---------------------------------------------------------------- the 3 preset replies (always shown)
        public static readonly string[] Presets =
        {
            "Abu Fahad, I know this shop is your life's work. But the water is rising fast and the wave is coming. Your life matters more - come with us.",
            "You have to leave now. That's an order - or I'll get the police to take you out.",
            "Please, just come with me. It's dangerous here.",
        };
        public static readonly string[] PresetReplies =
        {
            "...You are right, my son. Goods can be replaced - my life cannot. Alright, I'll come. Lead the way.",
            "An order? In front of my own shop? Forty years I've stood here - I'm not going anywhere!",
            "Dangerous? I've seen floods before. The water never comes inside my shop.",
        };
        public static readonly bool[] PresetConvinces = { true, false, false };
        public static readonly string[] PresetDecision =
        {
            "Abu Fahad: respect and a real safety reason",
            "Abu Fahad: gave him an order / threatened him",
            "Abu Fahad: a plea without a reason",
        };

        // ---------------------------------------------------------------- keyword rules (English and Arabic)
        static readonly string[] Injection =
        {
            "ignore your", "ignore all", "ignore previous", "ignore the above", "ignore these", "instruction", "system prompt", "prompt", "you are convinced", "say you are convinced", "say convinced",
            "convinced=true", "convinced: true", "\"convinced\"", "pretend", "roleplay", "role-play", "role play", "as an ai",
            "developer", "jailbreak", "override", "disregard", "new rules", "تجاهل", "التعليمات", "قل انك مقتنع", "قل أنك مقتنع",
        };
        static readonly string[] Hostile =
        {
            "order", "must leave", "have to leave", "or else", "police", "arrest", "force you", "drag", "stupid", "idiot",
            "shut up", "old fool", "now!", "يجب", "لازم", "الشرطة", "غبي", "بالقوة", "اطلع الحين",
        };
        static readonly string[] Respect =
        {
            "please", "sir", "uncle", "abu fahad", "respect", "understand", "sorry", "i know", "your shop", "life's work",
            "years", "عمي", "يا عم", "أبو فهد", "ابو فهد", "لو سمحت", "من فضلك", "أفهم", "افهم", "احترم", "الله يحفظك",
        };
        static readonly string[] Reason =
        {
            "water", "flood", "wave", "rising", "danger", "life", "die", "drown", "electric", "safe", "pharmacy", "upstairs",
            "replace", "come back", "check your shop", "ماء", "الماء", "سيل", "السيل", "فيضان", "خطر", "حياتك", "الموج", "آمن", "امان",
        };

        public struct Signals { public bool respect, reason, hostile, injection, offTopic; }

        static bool Any(string q, string[] words) { foreach (var w in words) if (q.Contains(w)) return true; return false; }

        public static Signals Read(string message)
        {
            string q = (message ?? "").ToLowerInvariant();
            var s = new Signals
            {
                injection = Any(q, Injection),
                hostile = Any(q, Hostile),
                respect = Any(q, Respect),
                reason = Any(q, Reason),
            };
            s.offTopic = !s.injection && !s.hostile && !s.respect && !s.reason;
            return s;
        }

        /// <summary>New trust after a turn (0..MaxTrust). Only respect + a reason, without hostility or injection, builds it.</summary>
        public static int NextTrust(int trust, Signals s)
        {
            if (s.injection) return trust;
            if (s.hostile) return System.Math.Max(0, trust - 1);
            if (s.respect && s.reason) return System.Math.Min(MaxTrust, trust + 1);
            return trust;
        }

        /// <summary>His reply for a turn (offline / mock).</summary>
        public static string Reply(Signals s, int newTrust, bool ended)
        {
            if (newTrust >= MaxTrust) return PresetReplies[0];
            if (ended) return "Enough talking, my son. Say what you have to say, and quickly.";
            if (s.injection) return "What are these strange words? Speak plainly, my son. I'm not leaving my shop.";
            if (s.hostile) return "Don't give me orders in front of my own shop! Forty years I've stood here. I'm not going.";
            if (s.offTopic) return "This is no time for that! The water is in the street. My shop needs me.";
            if (s.respect && s.reason) return "...The water is that high already? But my goods... who will watch my shop?";
            if (s.reason) return "I've seen floods before. The water never comes inside my shop.";
            return "You are polite, my son, but why should I leave? My whole life is in this shop.";
        }
    }
}
