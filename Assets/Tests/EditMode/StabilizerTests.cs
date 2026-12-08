using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SolarSystemAR.Tests
{
    public class StabilizerTests
    {
        private static readonly Rect Safe = new Rect(0, 0, 720, 1280);
        private static readonly Rect Planet = new Rect(400, 500, 200, 200);
        private static readonly Rect Panel = new Rect(60, 400, 320, 400);

        [Test]
        public void PanelStaysPutWhileThePlanetOnlyJitters()
        {
            bool moving = false;
            var jittered = new Rect(Planet.x + 6, Planet.y - 5, Planet.width, Planet.height);
            var target = new Rect(Panel.x + 6, Panel.y - 5, Panel.width, Panel.height);
            var shown = PlanetPanelLayout.Steady(Panel, target, Safe, jittered, new[] { jittered },
                new List<Rect>(), ref moving, 1f / 60f);
            Assert.AreEqual(Panel, shown);
            Assert.IsFalse(moving);
        }

        [Test]
        public void PanelGlidesAwayWhenThePlanetCoversIt()
        {
            bool moving = false;
            var covering = new Rect(300, 500, 200, 200);
            var target = new Rect(0, 400, 320, 400);
            var shown = PlanetPanelLayout.Steady(Panel, target, Safe, covering, new[] { covering },
                new List<Rect>(), ref moving, 1f / 60f);
            Assert.IsTrue(moving);
            Assert.Less(shown.x, Panel.x);
            Assert.Greater(shown.x, target.x);
            for (int i = 0; i < 300 && moving; i++)
                shown = PlanetPanelLayout.Steady(shown, target, Safe, covering, new[] { covering },
                    new List<Rect>(), ref moving, 1f / 60f);
            Assert.IsFalse(moving);
            Assert.AreEqual(target, shown);
        }

        [Test]
        public void PanelFollowsWhenThePlanetMovesFarAway()
        {
            bool moving = false;
            var moved = new Rect(400, 0, 200, 150);
            var target = new Rect(60, 0, 320, 400);
            PlanetPanelLayout.Steady(Panel, target, Safe, moved, new[] { moved }, new List<Rect>(), ref moving, .016f);
            Assert.IsTrue(moving);
        }

        [Test]
        public void HoldIgnoresSmallShakesAndCatchesUpOnLargeMoves()
        {
            bool moving = false;
            var shown = new Vector2(100, 100);
            Assert.AreEqual(shown, PlanetPanelLayout.Hold(shown, new Vector2(108, 95), 14, ref moving, .016f));
            Assert.IsFalse(moving);
            var next = PlanetPanelLayout.Hold(shown, new Vector2(160, 100), 14, ref moving, .016f);
            Assert.IsTrue(moving);
            Assert.Greater(next.x, shown.x);
        }

        [Test]
        public void ColumnAlignsLabelsWithTheirMarkersWhenThereIsRoom()
        {
            var y = PlanetPanelLayout.SpreadColumn(new[] { 900f, 700f, 500f, 300f }, 76, 0, 1280);
            CollectionAssert.AreEqual(new[] { 900f, 700f, 500f, 300f }, y);
        }

        [Test]
        public void ColumnPushesCrowdedLabelsApartInsideTheSafeArea()
        {
            var y = PlanetPanelLayout.SpreadColumn(new[] { 620f, 600f, 590f, 585f }, 76, 0, 1280);
            for (int i = 1; i < y.Length; i++) Assert.GreaterOrEqual(y[i - 1] - y[i], 76f - .001f);
            Assert.AreEqual(620f, y[0]);

            var low = PlanetPanelLayout.SpreadColumn(new[] { 40f, 30f, 20f, 10f }, 76, 0, 1280);
            Assert.GreaterOrEqual(low[3], 38f - .001f);
            for (int i = 1; i < low.Length; i++) Assert.GreaterOrEqual(low[i - 1] - low[i], 76f - .001f);
        }

        [Test]
        public void SwipesTurnOnePageAtATimeAndStopAtTheEnds()
        {
            Assert.AreEqual(1, PlanetInfoDrawer.SnapPage(0, .3f, 5));
            Assert.AreEqual(0, PlanetInfoDrawer.SnapPage(0, .1f, 5));
            Assert.AreEqual(2, PlanetInfoDrawer.SnapPage(3, -.9f, 5));
            Assert.AreEqual(0, PlanetInfoDrawer.SnapPage(0, -.5f, 5));
            Assert.AreEqual(4, PlanetInfoDrawer.SnapPage(4, .5f, 5));
        }
    }
}
