using NUnit.Framework;

namespace SolarSystemAR.Tests
{
    public class PlanetHighlightsTests
    {
        [Test]
        public void EveryCardHasThreeShortHighlights()
        {
            foreach (var info in PlanetData.All)
            {
                var highlights = PlanetHighlights.Get(info.id);
                Assert.AreEqual(PlanetHighlights.PerBody, highlights.Length, info.id);
                foreach (var highlight in highlights)
                {
                    Assert.IsFalse(string.IsNullOrEmpty(highlight.value), info.id);
                    Assert.LessOrEqual(highlight.value.Length, 12, info.id + ": " + highlight.value);
                    Assert.LessOrEqual(highlight.label.Length, 32, info.id + ": " + highlight.label);
                }
            }
        }

        [Test]
        public void UnknownBodyHasNoHighlights()
        {
            Assert.AreEqual(0, PlanetHighlights.Get("pluto").Length);
            Assert.AreEqual(0, PlanetHighlights.Get(null).Length);
        }
    }
}
