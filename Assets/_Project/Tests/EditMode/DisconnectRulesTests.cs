using NUnit.Framework;
using PowerCutCrew.Net;

namespace PowerCutCrew.Tests.EditMode
{
    public class DisconnectRulesTests
    {
        [Test]
        public void TheHostQuittingOrATimeoutSendsAConnectedClientBackWithTheHostLeftMessage()
        {
            Assert.AreEqual(DisconnectOutcome.HostLeft, DisconnectRules.ForClient(false, true, ""));
            Assert.AreEqual(DisconnectOutcome.HostLeft, DisconnectRules.ForClient(false, true, null));
            Assert.AreEqual(DisconnectOutcome.HostLeft, DisconnectRules.ForClient(false, true, "Transport failure"), "a timeout carries no net.error reason");
            Assert.AreEqual("net.error.host_left", DisconnectRules.ReasonHostLeft);
        }

        [Test]
        public void ARejectionShowsTheHostsReason_EvenWhenTheClientNeverConnected()
        {
            Assert.AreEqual(DisconnectOutcome.Rejected, DisconnectRules.ForClient(false, false, ConnectionRules.ReasonFull));
            Assert.AreEqual(DisconnectOutcome.Rejected, DisconnectRules.ForClient(false, true, ConnectionRules.ReasonVersion));
        }

        [Test]
        public void AnUnreachableHostIsAConnectFailure_AndLeavingOnPurposeIsIgnored()
        {
            Assert.AreEqual(DisconnectOutcome.ConnectFailed, DisconnectRules.ForClient(false, false, ""));
            Assert.AreEqual(DisconnectOutcome.Ignore, DisconnectRules.ForClient(true, true, ""));
            Assert.AreEqual(DisconnectOutcome.Ignore, DisconnectRules.ForClient(true, false, ConnectionRules.ReasonFull));
        }
    }
}
