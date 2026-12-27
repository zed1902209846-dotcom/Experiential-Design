using System.Collections.Generic;

namespace SolarSystemAR
{
    /// 资料抽屉收起时显示的三个「大数字」：尽量用和地球比较的说法，游客扫一眼就能记住。
    public struct PlanetHighlight
    {
        public string value;   // 大字，例如 "1,300"
        public string label;   // 小字说明，例如 "Earths could fit inside"

        public PlanetHighlight(string value, string label)
        {
            this.value = value;
            this.label = label;
        }
    }

    public static class PlanetHighlights
    {
        public const int PerBody = 3;

        // 数值来源：NASA Planetary Fact Sheet / NASA Solar System Exploration。
        private static readonly Dictionary<string, PlanetHighlight[]> Table = new Dictionary<string, PlanetHighlight[]>
        {
            { "mercury", new[] { H("88 days", "to circle the Sun"), H("430 °C", "daytime heat"), H("38%", "as wide as Earth") } },
            { "venus", new[] { H("465 °C", "on the surface, day and night"), H("243 days", "to spin around once"), H("92×", "Earth's air pressure") } },
            { "earth", new[] { H("365 days", "one trip around the Sun"), H("71%", "covered by ocean"), H("1", "Moon") } },
            { "mars", new[] { H("38%", "of your weight on Earth"), H("687 days", "one Mars year"), H("2", "tiny moons") } },
            { "jupiter", new[] { H("1,300", "Earths could fit inside"), H("10 hours", "one Jupiter day"), H("11×", "as wide as Earth") } },
            { "saturn", new[] { H("9×", "as wide as Earth"), H("29 years", "one Saturn year"), H("Floats", "lighter than water") } },
            { "uranus", new[] { H("98°", "tipped on its side"), H("84 years", "one Uranus year"), H("-224 °C", "coldest air measured") } },
            { "neptune", new[] { H("2,000 km/h", "fastest winds"), H("165 years", "one Neptune year"), H("30×", "farther from the Sun than Earth") } },
            { "sun", new[] { H("109×", "as wide as Earth"), H("1.3 million", "Earths could fit inside"), H("8 minutes", "for its light to reach us") } },
            { "solarsystem", new[] { H("8", "planets"), H("4.6 billion", "years old"), H("1", "star: the Sun") } }
        };

        private static PlanetHighlight H(string value, string label) => new PlanetHighlight(value, label);

        public static PlanetHighlight[] Get(string id) =>
            id != null && Table.TryGetValue(id, out var highlights) ? highlights : new PlanetHighlight[0];
    }
}
