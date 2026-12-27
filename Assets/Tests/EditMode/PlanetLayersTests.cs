using NUnit.Framework;

namespace SolarSystemAR.Tests
{
    public class PlanetLayersTests
    {
        [TestCase("earth")]
        [TestCase("sun")]
        public void LayersCoverCenterToSurfaceWithoutGaps(string id)
        {
            Assert.IsTrue(PlanetLayers.TryGet(id, out var layers));
            Assert.AreEqual(1f, layers[0].outer, 1e-6f);
            Assert.AreEqual(0f, layers[layers.Length - 1].inner, 1e-6f);
            for (int i = 0; i < layers.Length; i++)
            {
                Assert.Less(layers[i].inner, layers[i].outer, layers[i].name);
                if (i > 0) Assert.AreEqual(layers[i - 1].inner, layers[i].outer, 1e-6f, layers[i].name);
                Assert.IsNotEmpty(layers[i].fact);
                Assert.IsNotEmpty(layers[i].size);
            }
        }

        [Test]
        public void EarthUsesRealCoreProportions()
        {
            PlanetLayers.TryGet("earth", out var layers);
            // 内核 1,221 km、外核外缘 3,480 km，地球半径 6,371 km。
            Assert.AreEqual(1221f / 6371f, layers[3].outer, .005f);
            Assert.AreEqual(3480f / 6371f, layers[2].outer, .005f);
        }

        [Test]
        public void SunUsesRealZoneProportions()
        {
            PlanetLayers.TryGet("sun", out var layers);
            Assert.AreEqual(.25f, layers[3].outer, .01f);
            Assert.AreEqual(.7f, layers[2].outer, .01f);
        }

        [Test]
        public void IndexAtFindsTheRightLayer()
        {
            PlanetLayers.TryGet("earth", out var layers);
            Assert.AreEqual("Inner core", layers[PlanetLayers.IndexAt(layers, .1f)].name);
            Assert.AreEqual("Outer core", layers[PlanetLayers.IndexAt(layers, .4f)].name);
            Assert.AreEqual("Mantle", layers[PlanetLayers.IndexAt(layers, .8f)].name);
            Assert.AreEqual("Crust", layers[PlanetLayers.IndexAt(layers, .99f)].name);
            Assert.AreEqual("Crust", layers[PlanetLayers.IndexAt(layers, 1.2f)].name);
        }

        [Test]
        public void OnlySunAndEarthHaveCutaways()
        {
            Assert.IsTrue(PlanetLayers.Supports("earth"));
            Assert.IsTrue(PlanetLayers.Supports("sun"));
            Assert.IsFalse(PlanetLayers.Supports("mars"));
            Assert.IsFalse(PlanetLayers.Supports(null));
        }
    }
}
