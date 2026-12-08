using NUnit.Framework;

namespace SolarSystemAR.Tests
{
    public class CutawayTimelineTests
    {
        [Test]
        public void WedgeStartsClosedInPlace()
        {
            var pose = CutawayTimeline.Wedge(0f);
            Assert.AreEqual(0f, pose.push);
            Assert.AreEqual(0f, pose.lift);
            Assert.AreEqual(1f, pose.scale);
            Assert.IsTrue(pose.Visible);
        }

        [Test]
        public void WedgePushesOutBeforeLifting()
        {
            var early = CutawayTimeline.Wedge(.6f);
            Assert.Greater(early.push, 0f);
            Assert.AreEqual(0f, early.lift);
        }

        [Test]
        public void WedgeIsGoneBeforeLabelsAppear()
        {
            Assert.IsFalse(CutawayTimeline.Wedge(CutawayTimeline.RevealStart).Visible);
            Assert.AreEqual(0f, CutawayTimeline.LabelAlpha(CutawayTimeline.RevealStart, 0));
            Assert.IsFalse(CutawayTimeline.Wedge(CutawayTimeline.Duration).Visible);
        }

        [Test]
        public void LabelsRevealOutsideFirstAndAllFinishInTime()
        {
            float t = CutawayTimeline.RevealStart + .2f;
            Assert.Greater(CutawayTimeline.LabelAlpha(t, 0), CutawayTimeline.LabelAlpha(t, 1));
            for (int i = 0; i < 4; i++) Assert.AreEqual(1f, CutawayTimeline.LabelAlpha(CutawayTimeline.Duration, i));
        }

        [Test]
        public void ClosingRunsBackwardFasterAndStopsAtZero()
        {
            float clock = CutawayTimeline.Advance(1f, .1f, true);
            Assert.AreEqual(1f - .1f * CutawayTimeline.CloseSpeed, clock, 1e-5f);
            Assert.AreEqual(0f, CutawayTimeline.Advance(.05f, 1f, true));
            Assert.AreEqual(CutawayTimeline.Duration, CutawayTimeline.Advance(CutawayTimeline.Duration, 1f, false));
        }
    }
}
