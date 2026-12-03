using Mazandasht.Core.Domain;
using NUnit.Framework;

namespace Mazandasht.Core.Tests
{
    [TestFixture]
    public class ChequeStateMachineTests
    {
        [TestCase("DRAFT", "ISSUED", true)]
        [TestCase("DRAFT", "RECEIVED", true)]
        [TestCase("ISSUED", "CLEARED", true)]
        [TestCase("ISSUED", "BOUNCED", true)]
        [TestCase("RECEIVED", "DEPOSITED", true)]
        [TestCase("RECEIVED", "ENDORSED", true)]
        [TestCase("RECEIVED", "CLEARED", true)]
        [TestCase("RECEIVED", "BOUNCED", true)]
        [TestCase("ENDORSED", "DEPOSITED", true)]
        [TestCase("ENDORSED", "BOUNCED", true)]
        [TestCase("DEPOSITED", "CLEARED", true)]
        [TestCase("DEPOSITED", "BOUNCED", true)]
        [TestCase("CLEARED", "BOUNCED", false)]
        [TestCase("BOUNCED", "CLEARED", false)]
        [TestCase("ISSUED", "DEPOSITED", false)]
        [TestCase("UNKNOWN", "CLEARED", false)]
        [TestCase("", "ISSUED", false)]
        public void AllowsOnlyDefinedForwardTransitions(string current, string target, bool expected)
        {
            Assert.That(ChequeStateMachine.IsAllowedTransition(current, target), Is.EqualTo(expected));
        }

        [Test]
        public void TransitionComparisonIsCaseInsensitive()
        {
            Assert.That(ChequeStateMachine.IsAllowedTransition("received", "cleared"), Is.True);
        }
    }
}