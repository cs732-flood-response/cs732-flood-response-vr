using System.Collections.Generic;

namespace FloodResponse.Core
{
    /// <summary>
    /// Pure C# rules for every decision point, each with the explanation shown to the volunteer.
    /// The content follows general flood-safety principles (electricity first, never enter moving water,
    /// use higher ground) and is written as training material, not as official Civil Defense guidance.
    /// </summary>
    public static class DecisionValidator
    {
        /// <summary>Correct breaker order: main supply (C), generator transfer (B), ground-floor circuits (A).</summary>
        public static readonly char[] BreakerSequence = { 'C', 'B', 'A' };

        public struct Result
        {
            public bool Correct;
            public string Feedback;
            public Result(bool correct, string feedback) { Correct = correct; Feedback = feedback; }
        }

        public static Result ValidateHazard(HazardChoice choice)
        {
            switch (choice)
            {
                case HazardChoice.LiveElectricalPanel:
                    return new Result(true,
                        "Correct. Scene safety first: the sparking board on Abu Fahad's shop is LIVE in the flood water. Isolate the electricity at the board on the shop wall before anyone enters the water.");
                case HazardChoice.BlockedDrain:
                    return new Result(false,
                        "Not first. The blocked drain makes the water rise, but a live electrical board in the water can kill within seconds. Make the scene safe first.");
                default:
                    return new Result(false,
                        "Not first. The driver needs help, but the water around the car may be live from the sparking shop board. Make the scene safe first, then rescue him.");
            }
        }

        public static Result ValidateSandbag(SandbagState bag)
        {
            switch (bag)
            {
                case SandbagState.Filled:
                    return new Result(true, "Good bag. The filled 20 kg bag blocks half of this doorway: less water reaches the pharmacy.");
                case SandbagState.Torn:
                    return new Result(false, "Rejected: this bag is torn and will wash out. Use an intact, filled bag.");
                default:
                    return new Result(false, "Rejected: an empty bag has no weight and floats away. Use a filled bag.");
            }
        }

        /// <summary>Validates the breakers switched so far against the prefix of the required order.</summary>
        public static Result ValidateBreakerSequence(IList<char> switchedSoFar)
        {
            if (switchedSoFar == null || switchedSoFar.Count == 0)
                return new Result(true, "Switch the breakers in the order given in isolation procedure 4.2.");

            if (switchedSoFar.Count > BreakerSequence.Length)
                return new Result(false, "Too many switches. Sequence reset.");

            for (int i = 0; i < switchedSoFar.Count; i++)
            {
                if (char.ToUpperInvariant(switchedSoFar[i]) != BreakerSequence[i])
                {
                    return new Result(false,
                        "Wrong breaker. Step " + (i + 1) + " must be Breaker " + BreakerSequence[i] +
                        ": main supply off first, then the generator transfer, then the ground-floor circuits. Sequence reset.");
                }
            }

            if (switchedSoFar.Count == BreakerSequence.Length)
                return new Result(true, "Power isolated. The shop board is dead: the water around the shop and the car is now safe from electricity.");

            return new Result(true, "Breaker " + BreakerSequence[switchedSoFar.Count - 1] + " off. Next: Breaker " + BreakerSequence[switchedSoFar.Count] + ".");
        }
    }
}
