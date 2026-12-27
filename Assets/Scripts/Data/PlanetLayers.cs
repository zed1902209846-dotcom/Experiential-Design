using System.Collections.Generic;
using UnityEngine;

namespace SolarSystemAR
{
    /// 剖面图的一层：半径用占天体半径的比例表示（0 = 中心，1 = 表面）。
    public sealed class PlanetLayer
    {
        public string name;
        public string size;   // 标签第二行，例如 "about 2,900 km thick"
        public string fact;   // 点标签后显示的一句说明
        public float inner, outer;
        public Color color;   // 该层外缘颜色
        public Color deep;    // 该层内缘颜色（越往里越热、越亮）
    }

    /// 地球和太阳的内部分层，按真实半径比例（由外到内排列）。
    /// 地球：NASA / USGS 常用数值，半径 6,371 km；太阳：NASA 太阳结构，半径约 696,000 km。
    /// 地壳和光球层真实厚度不到半径的 1%，画面上加厚到能看见，并在说明里注明。
    public static class PlanetLayers
    {
        private static readonly Dictionary<string, PlanetLayer[]> Table = new Dictionary<string, PlanetLayer[]>
        {
            {
                "earth", new[]
                {
                    new PlanetLayer { name = "Crust", size = "5-70 km thick", inner = .965f, outer = 1f,
                        fact = "The rocky skin we live on. It is so thin that it is drawn thicker here.",
                        color = new Color(.42f, .33f, .27f), deep = new Color(.55f, .4f, .3f) },
                    new PlanetLayer { name = "Mantle", size = "about 2,900 km thick", inner = .546f, outer = .965f,
                        fact = "Hot rock that flows very slowly, like thick toffee, over millions of years.",
                        color = new Color(.78f, .36f, .16f), deep = new Color(.96f, .55f, .2f) },
                    new PlanetLayer { name = "Outer core", size = "about 2,260 km thick", inner = .192f, outer = .546f,
                        fact = "Liquid iron and nickel. Its swirling currents create Earth's magnetic field.",
                        color = new Color(1f, .62f, .16f), deep = new Color(1f, .78f, .3f) },
                    new PlanetLayer { name = "Inner core", size = "1,220 km radius", inner = 0f, outer = .192f,
                        fact = "A solid ball of iron and nickel, about 5,200 °C - nearly as hot as the Sun's surface.",
                        color = new Color(1f, .88f, .5f), deep = new Color(1f, .97f, .82f) }
                }
            },
            {
                "sun", new[]
                {
                    new PlanetLayer { name = "Photosphere", size = "a few hundred km thick", inner = .975f, outer = 1f,
                        fact = "The glowing surface we see, about 5,500 °C. It is drawn thicker here.",
                        color = new Color(1f, .5f, .08f), deep = new Color(1f, .62f, .14f) },
                    new PlanetLayer { name = "Convective zone", size = "about 200,000 km thick", inner = .7f, outer = .975f,
                        fact = "Hot gas rises, cools and sinks again, like a pot of boiling soup.",
                        color = new Color(.95f, .36f, .06f), deep = new Color(1f, .56f, .12f) },
                    new PlanetLayer { name = "Radiative zone", size = "about 300,000 km thick", inner = .25f, outer = .7f,
                        fact = "Light bounces around here for over 100,000 years before it escapes.",
                        color = new Color(1f, .7f, .22f), deep = new Color(1f, .86f, .45f) },
                    new PlanetLayer { name = "Core", size = "about 170,000 km radius", inner = 0f, outer = .25f,
                        fact = "Nuclear fusion turns hydrogen into helium here, at about 15 million °C.",
                        color = new Color(1f, .93f, .66f), deep = Color.white }
                }
            }
        };

        public static bool Supports(string id) => id != null && Table.ContainsKey(id);

        public static bool TryGet(string id, out PlanetLayer[] layers)
        {
            layers = null;
            return id != null && Table.TryGetValue(id, out layers);
        }

        /// 半径比例 r 落在哪一层（超出表面算最外层）。
        public static int IndexAt(PlanetLayer[] layers, float r)
        {
            for (int i = layers.Length - 1; i >= 0; i--)
                if (r < layers[i].outer) return i;
            return 0;
        }

        /// 某一半径处的切面颜色：层内由内缘颜色渐变到外缘颜色。
        public static Color ColorAt(PlanetLayer[] layers, float r)
        {
            var layer = layers[IndexAt(layers, r)];
            float t = Mathf.InverseLerp(layer.inner, layer.outer, Mathf.Clamp01(r));
            return Color.Lerp(layer.deep, layer.color, t);
        }
    }
}
