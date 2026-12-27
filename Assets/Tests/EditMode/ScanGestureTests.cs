using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace SolarSystemAR.Tests
{
    public class ScanGestureTests
    {
        [TestCase(680,1280)]
        [TestCase(720,1520)]
        [TestCase(894,1280)]
        [TestCase(1024,1280)]
        [TestCase(1707,1280)]
        [TestCase(2048,1280)]
        [TestCase(2450,1280)]
        public void CompactLabStaysInTheHintSlot(float width, float height)
        {
            var safe = new Rect(-width/2+11,-height/2+15,width,height);
            var strip = ScanStyle.LabStrip(safe);
            float scale = ScanStyle.DockScale(safe);
            float pad = ScanStyle.Gutter(safe);
            Assert.GreaterOrEqual(strip.width/scale,375);
            Assert.GreaterOrEqual(strip.xMin,safe.xMin);
            Assert.LessOrEqual(strip.yMax,safe.yMin+ScanStyle.Bottom(safe));
            if (ScanStyle.Compact(safe))
                Assert.Greater(strip.yMin,safe.yMin+pad+100*scale);
            else
                Assert.LessOrEqual(strip.xMax,safe.xMax-pad-(376+295)*scale);
        }

        [Test]
        public void ReturnFollowsMovingCardWithoutChangingScaleOrRotation()
        {
            var card = new GameObject("Tracked card");
            var model = new GameObject("Model");
            model.transform.SetParent(card.transform, false);
            try
            {
                var origin = new Vector3(.012f,0,.03f);
                model.transform.localPosition = origin;
                var target = model.AddComponent<PlanetTapTarget>();
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(PlanetTapTarget).GetMethod("Awake",flags).Invoke(target,null);
                Assert.IsFalse(target.Displaced);
                model.transform.localPosition += Vector3.right * .06f;
                var scale = model.transform.localScale = Vector3.one * 2;
                var rotation = model.transform.localRotation = Quaternion.Euler(10,80,15);
                Assert.IsTrue(target.Displaced);
                target.ReturnToCard();
                var step = typeof(PlanetTapTarget).GetMethod("AdvanceReturn", flags);
                step.Invoke(target,new object[]{.1f});
                Assert.That(Vector3.Distance(model.transform.localPosition,origin),Is.InRange(.001f,.059f));
                card.transform.SetPositionAndRotation(Vector3.up, Quaternion.Euler(0,46,0));
                step.Invoke(target,new object[]{.3f});
                Assert.That(Vector3.Distance(model.transform.position,card.transform.TransformPoint(origin)), Is.LessThan(.00001f));
                Assert.That(Quaternion.Angle(model.transform.localRotation,rotation), Is.LessThan(.05f));
                Assert.AreEqual(scale,model.transform.localScale);
                Assert.IsFalse(target.Displaced);
            }
            finally { Object.DestroyImmediate(card); }
        }

        [TestCase(2048,1280)]
        [TestCase(1707,1280)]
        [TestCase(2450,1280)]
        [TestCase(2000,1190)]
        public void ComparisonLeavesRoomForVerticalTools(float width, float height)
        {
            var safe = new Rect(-width / 2 + 25, -height / 2 + 10, width, height);
            Rect area = ScanStyle.ComparisonArea(safe, out Rect tools);
            Assert.LessOrEqual(area.xMax + 15, tools.xMin);
            Assert.AreEqual(safe.xMax - ScanStyle.Gutter(safe), tools.xMax, .01f);
            Assert.AreEqual(area.yMin, tools.yMin, .01f);
            Assert.Greater(tools.height, tools.width);
            Assert.Less(tools.yMax, safe.yMax - 120 * ScanStyle.Scale(safe));
            Assert.GreaterOrEqual(area.width, 880);
        }

        [TestCase(680,1280)]
        [TestCase(720,1520)]
        [TestCase(894,1280)]
        [TestCase(960,1280)]
        [TestCase(1707,1280)]
        [TestCase(2450,1280)]
        public void BottomControlsFitWithoutCoveringTheDrawer(float width, float height)
        {
            var safe = new Rect(0,0,width,height);
            float unit = ScanStyle.DockScale(safe);
            float inner = width-2*ScanStyle.Gutter(safe);
            float required = ScanStyle.Compact(safe) ? 376+16+270 : 398+138+200+295;
            Assert.LessOrEqual(unit*required,inner+.01f);
            Assert.Less(ScanStyle.DockHeight(safe)+ScanStyle.Gutter(safe),ScanStyle.Bottom(safe));
            Assert.Less(ScanStyle.Bottom(safe)+120*ScanStyle.Scale(safe)+396,height);
        }
    }
}
