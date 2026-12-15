using UnityEngine;
using UnityEngine.UI;

namespace SolarSystemAR
{
    // The source is the approved 941 x 1672 cover. Only the illustration above
    // the printed wordmark is sampled. All type and input come from native controls.
    public sealed class MainMenuArtwork : RawImage
    {
        private const float Cut = .698f;
        public const float Aspect = 1672f * Cut / 941f;
        private Rect art;
        private bool landscape;

        public void SetLayout(MainMenuLayout layout)
        {
            art = layout.Illustration;
            landscape = layout.Landscape;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (art.width <= 0) return;
            Rect canvas = rectTransform.rect;
            float end = landscape ? Mathf.Max(art.xMax, canvas.xMin + canvas.width * .56f) : canvas.xMax;
            // Only the top strip of sky extends into the extra height of tall phones.
            Row(canvas.yMax, 0, .14f, .86f);
            Band(.11f, .10f, .88f);
            Band(.15f, .05f, .90f);
            Band(.27f, .05f, .92f);
            Band(.36f, .14f, .92f);
            Band(.48f, .14f, .92f);
            Band(.54f, .11f, .87f);
            Band(.59f, .075f, .86f);
            Band(.62f, .045f, .86f);
            Band(.71f, .045f, .86f);
            Band(.8f, .14f, .90f);
            Band(.913f, .16f, .90f);
            Row(landscape ? canvas.yMin : art.yMin, 1f, .16f, .86f, landscape ? 1f : 0f);

            void Band(float t, float left, float right) => Row(art.yMax - art.height * t, t, left, right);

            void Row(float y, float t, float left, float right, float opacity = 1f)
            {
                // Reflect the sky and clouds into the side margins. The limits above
                // follow the outline of the ring, star and card to avoid repeating them.
                int first = mesh.currentVertCount;
                float extraLeft = (art.xMin - canvas.xMin) / art.width;
                float extraRight = (end - art.xMax) / art.width;
                Point(canvas.xMin, Mathf.Min(left, extraLeft), opacity);
                Point(art.xMin, 0, opacity);
                Point(art.xMin + art.width * .86f, .86f, opacity);
                Point(art.xMax, 1, landscape ? opacity * Mathf.Clamp01(extraRight / (.14f + extraRight)) : opacity);
                Point(end, 1 - Mathf.Min(1 - right, extraRight), landscape ? 0 : opacity);

                if (first == 0) return;
                for (int i = first; i < first + 4; i++)
                {
                    mesh.AddTriangle(i - 5, i - 4, i);
                    mesh.AddTriangle(i, i - 4, i + 1);
                }

                void Point(float x, float u, float alpha)
                {
                    Color tint = color;
                    tint.a *= alpha;
                    mesh.AddVert(new Vector3(x, y), tint, new Vector2(u, 1f - t * Cut));
                }
            }
        }
    }
}
