using NUnit.Framework;
using UnityEngine;

namespace SolarSystemAR.Tests
{
    public class MainMenuLayoutTests
    {
        [TestCase(320, 568, 0, 0, 0, 0)]
        [TestCase(393, 852, 0, 59, 0, 34)]
        [TestCase(852, 393, 59, 0, 59, 21)]
        [TestCase(800, 360, 46, 0, 0, 16)]
        [TestCase(800, 360, 0, 0, 46, 16)]
        [TestCase(768, 1024, 0, 24, 0, 20)]
        [TestCase(1024, 768, 0, 24, 0, 20)]
        [TestCase(834, 1194, 0, 24, 0, 20)]
        [TestCase(1194, 834, 0, 24, 0, 20)]
        public void CoverFitsSafeArea(int w, int h, int left, int top, int right, int bottom)
        {
            var safe = new Rect(left - w * .5f, bottom - h * .5f, w - left - right, h - top - bottom);
            var layout = new MainMenuLayout(safe);
            Assert.AreEqual(w > h, layout.Landscape);
            foreach (var item in new[] { layout.Title, layout.Instruction, layout.Button })
            {
                Assert.GreaterOrEqual(item.xMin, safe.xMin);
                Assert.GreaterOrEqual(item.yMin, safe.yMin);
                Assert.LessOrEqual(item.xMax, safe.xMax);
                Assert.LessOrEqual(item.yMax, safe.yMax);
            }
            Assert.GreaterOrEqual(layout.Button.height, 48f);
            Assert.Greater(layout.Title.yMin, layout.Instruction.yMax);
            Assert.Greater(layout.Instruction.yMin, layout.Button.yMax);
            var art = layout.Illustration;
            Assert.AreEqual(1672f * .698f / 941f, art.height / art.width, .0001f);
            // From the left tip of the star to the outer edge of the orbit and the card.
            var subject = new Rect(art.xMin + art.width * .055f, art.yMin + art.height * .09f,
                art.width * .865f, art.height * .80f);
            Assert.IsTrue(safe.Contains(subject.min) && safe.Contains(subject.max));
            Assert.IsFalse(layout.Title.Overlaps(subject));
            Assert.IsFalse(layout.Instruction.Overlaps(subject));
            Assert.IsFalse(layout.Button.Overlaps(subject));
        }
    }
}
