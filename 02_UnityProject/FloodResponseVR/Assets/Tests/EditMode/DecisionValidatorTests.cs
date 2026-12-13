using System.Collections.Generic;
using NUnit.Framework;
using FloodResponse.Core;

namespace FloodResponse.Tests
{
    public class DecisionValidatorTests
    {
        [Test] public void Hazard_LiveElectrical_IsCorrect() => Assert.IsTrue(DecisionValidator.ValidateHazard(HazardChoice.LiveElectricalPanel).Correct);
        [Test] public void Hazard_Drain_IsWrong_WithExplanation()
        {
            var r = DecisionValidator.ValidateHazard(HazardChoice.BlockedDrain);
            Assert.IsFalse(r.Correct);
            StringAssert.Contains("electric", r.Feedback.ToLower());
        }
        [Test] public void Hazard_Car_IsWrong() => Assert.IsFalse(DecisionValidator.ValidateHazard(HazardChoice.ParkedCar).Correct);

        [Test] public void Sandbag_OnlyFilledAccepted()
        {
            Assert.IsTrue(DecisionValidator.ValidateSandbag(SandbagState.Filled).Correct);
            Assert.IsFalse(DecisionValidator.ValidateSandbag(SandbagState.Torn).Correct);
            Assert.IsFalse(DecisionValidator.ValidateSandbag(SandbagState.Empty).Correct);
        }

        [Test] public void Breakers_CorrectFullSequence_Completes()
        {
            var r = DecisionValidator.ValidateBreakerSequence(new List<char> { 'C', 'B', 'A' });
            Assert.IsTrue(r.Correct);
            StringAssert.Contains("isolated", r.Feedback);
        }
        [Test] public void Breakers_CorrectPrefix_IsCorrectButIncomplete()
        {
            var r = DecisionValidator.ValidateBreakerSequence(new List<char> { 'C' });
            Assert.IsTrue(r.Correct);
            StringAssert.Contains("Next: Breaker B", r.Feedback);
        }
        [Test] public void Breakers_WrongFirst_IsRejected()
        {
            var r = DecisionValidator.ValidateBreakerSequence(new List<char> { 'A' });
            Assert.IsFalse(r.Correct);
            StringAssert.Contains("Breaker C", r.Feedback);
        }
        [Test] public void Breakers_WrongSecond_IsRejected() => Assert.IsFalse(DecisionValidator.ValidateBreakerSequence(new List<char> { 'C', 'A' }).Correct);
        [Test] public void Breakers_LowerCaseAccepted() => Assert.IsTrue(DecisionValidator.ValidateBreakerSequence(new List<char> { 'c', 'b', 'a' }).Correct);

    }
}
