using System.Linq;
using NUnit.Framework;

namespace ARChemLab.Tests
{
    public sealed class ActionLogTests
    {
        private static string Names(System.Collections.Generic.IEnumerable<LabAction> actions) => string.Join(",", actions.Select(a => a.kind));

        [Test]
        public void ActionsFromTwoPhonesAreCarriedOutInOrderOnce()
        {
            var host = new ActionLog();
            var a = host.Append(new LabAction("Choose", "04"));
            var b = host.Append(new LabAction("Pour"));
            var c = host.Append(new LabAction("Drip"));
            var viewer = new ActionLog();
            Assert.That(Names(viewer.Receive(c)), Is.Empty);
            Assert.That(viewer.HasGap, Is.True);
            Assert.That(Names(viewer.Receive(a)), Is.EqualTo("Choose"));
            Assert.That(Names(viewer.Receive(b)), Is.EqualTo("Pour,Drip"));
            Assert.That(Names(viewer.Receive(b)), Is.Empty, "a repeat is not carried out twice");
            Assert.That(viewer.Next, Is.EqualTo(3));
        }

        [Test]
        public void LateJoinerReplaysTheExperimentAndSomeoneBehindOnlyTheRest()
        {
            var host = new ActionLog();
            var viewer = new ActionLog();
            viewer.Receive(host.Append(new LabAction("Choose", "01")));
            viewer.Receive(host.Append(new LabAction("Add", "Hydrogen")));
            host.Append(new LabAction("Add", "Oxygen"));
            Assert.That(Names(viewer.Load(host.Snapshot("host"), out bool reset)), Is.EqualTo("Add"));
            Assert.That(reset, Is.False);
            host.Append(new LabAction("Choose", "04"));
            host.Append(new LabAction("Pour"));
            var late = new ActionLog();
            Assert.That(Names(late.Load(host.Snapshot("host"), out reset)), Is.EqualTo("Choose,Pour"));
            Assert.That(reset, Is.True);
            Assert.That(late.Next, Is.EqualTo(host.Next));
        }

        [Test]
        public void ActionsFromBeforeTheHostTookControlBackAreIgnored()
        {
            var host = new ActionLog();
            var viewer = new ActionLog();
            viewer.Receive(host.Append(new LabAction("Choose", "04")));
            host.BeginEpoch(1, 1);
            Assert.That(viewer.BeginEpoch(1, 1), Is.True);
            Assert.That(viewer.Receive(new LabAction("Drip") { seq = 1, epoch = 0 }), Is.Empty);
            Assert.That(Names(viewer.Receive(host.Append(new LabAction("Pour")))), Is.EqualTo("Pour"));
        }
    }
}
