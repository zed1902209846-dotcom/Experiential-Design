using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SolarSystemAR.Tests
{
    public class CardTrackingFilterTests
    {
        private Transform camera;
        private CardTrackingFilter filter;
        private List<string> visible;

        [SetUp]
        public void SetUp()
        {
            camera = new GameObject("Test camera").transform;
            filter = new CardTrackingFilter();
            visible = new List<string>();
            filter.Found += (id, _) => visible.Add(id);
            filter.Lost += (id, _) => visible.Remove(id);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(camera.gameObject);

        private Transform See(string id, float x, float z = .4f)
        {
            var anchor = new GameObject(id).transform;
            anchor.SetParent(camera, false);
            anchor.localPosition = new Vector3(x, 0, z);
            filter.Begin(id, anchor, null);
            return anchor;
        }

        private void Advance(int frames = 10)
        {
            for (int i = 0; i < frames; i++) filter.Tick(camera, 1f / 30);
        }

        [Test]
        public void BriefDetectionsAndSingleFrameStallsDoNotCount()
        {
            var card = See("saturn", 0);
            Advance(8);
            filter.End("saturn", card);
            filter.Begin("saturn", card, null);
            filter.Tick(camera, 1f);
            Assert.IsEmpty(visible);
            Advance();
            filter.Begin("saturn", card, null);
            Advance();
            CollectionAssert.AreEqual(new[] { "saturn" }, visible);
            filter.End("saturn", card);
            Assert.IsEmpty(visible);
        }

        [Test]
        public void BriefOcclusionDoesNotRestartOrDuplicateAConfirmedCard()
        {
            var card = See("venus",0);
            int confirmations = 0;
            filter.Found += (_, __) => confirmations++;
            Advance();
            filter.End("venus", card, true);
            Advance(5);
            CollectionAssert.AreEqual(new[] { "venus" }, visible);
            filter.Begin("venus", card, null);
            Advance();
            Assert.AreEqual(1, confirmations);
            filter.End("venus", card, true);
            Advance(6);
            Assert.IsEmpty(visible);
            filter.Begin("venus", card, null);
            Advance(5);
            Assert.IsEmpty(visible);
            Advance();
            Assert.AreEqual(2, confirmations);
        }

        [Test]
        public void UnconfirmedCardCannotUseGraceToAccumulateShortSightings()
        {
            var card = See("saturn",0);
            for (int i=0; i<4; i++)
            {
                Advance(6);
                filter.End("saturn", card, true);
                Advance(2);
                filter.Begin("saturn", card, null);
            }
            Assert.IsEmpty(visible);
        }

        [Test]
        public void LostCardCannotHoldAReplacementOrInterruptItsNeighbours()
        {
            var old = See("venus",0);
            See("earth",.06f);
            Advance();
            filter.End("venus",old,true);
            See("mars",0);
            Advance(6);
            CollectionAssert.AreEqual(new[] { "earth" }, visible);
            Advance();
            CollectionAssert.AreEquivalent(new[] { "earth","mars" }, visible);
        }

        [Test]
        public void SunAndVenusRejectLongLivedDuplicatesEvenAtDifferentDepths()
        {
            See("sun", -.05f);
            See("venus", .05f);
            Advance();
            See("saturn", -.044f);
            See("mercury", .075f, .6f);
            Advance(250);
            CollectionAssert.AreEqual(new[] { "sun", "venus" }, visible);
        }

        [Test]
        public void FiveTouchingCardsRemainIndependent()
        {
            string[] ids = { "saturn", "mercury", "venus", "earth", "sun" };
            for (int i = 0; i < ids.Length; ++i) See(ids[i], (i - 2) * .06f);
            Advance();
            CollectionAssert.AreEquivalent(ids, visible);
        }

        [Test]
        public void BlockedCardMustConfirmAgainAfterMovingClear()
        {
            See("saturn", 0);
            var other = See("venus", .005f);
            Advance();
            CollectionAssert.AreEqual(new[] { "saturn" }, visible);
            other.localPosition += Vector3.right * .08f;
            Advance(5);
            Assert.AreEqual(1, visible.Count);
            Advance();
            Assert.AreEqual(2, visible.Count);
            other.localPosition -= Vector3.right * .08f;
            Advance();
            CollectionAssert.AreEqual(new[] { "saturn" }, visible);
        }

        [Test]
        public void InvalidPoseAndResetCannotLeavePendingDetections()
        {
            See("mercury", 0, -1);
            Advance();
            Assert.IsEmpty(visible);
            See("sun", 0);
            Advance(6);
            filter.Clear();
            Advance();
            Assert.IsEmpty(visible);
        }
    }
}
