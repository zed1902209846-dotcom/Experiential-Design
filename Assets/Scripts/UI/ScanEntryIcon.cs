using UnityEngine;
using UnityEngine.UI;

namespace SolarSystemAR
{
    // Four round-ended camera brackets, sized relative to the Start label.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ScanEntryIcon : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = rectTransform.rect;
            float unit = Mathf.Min(rect.width, rect.height);
            for (int i = 0; i < 4; i++)
            {
                Quaternion rotation = Quaternion.Euler(0, 0, i * 90f);
                Vector2 At(float x, float y) => rect.center + (Vector2)(rotation * new Vector2(x, y)) * unit;
                Arc(At(.185f, .446f), 0, .054f, 90 + 90 * i, 180);
                Arc(At(.322f, .322f), .07f, .178f, 90 * i, 90);
                Arc(At(.446f, .185f), 0, .054f, -180 + 90 * i, 180);
                Bar(At(.185f, .392f), At(.185f, .5f), At(.322f, .392f), At(.322f, .5f));
                Bar(At(.392f, .322f), At(.5f, .322f), At(.392f, .185f), At(.5f, .185f));
            }

            void Arc(Vector2 center, float inner, float outer, float start, float sweep)
            {
                int first = mesh.currentVertCount;
                for (int i = 0; i <= 10; i++)
                {
                    float angle = (start + i * sweep / 10f) * Mathf.Deg2Rad;
                    Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * unit;
                    mesh.AddVert(center + dir * inner, color, Vector2.zero);
                    mesh.AddVert(center + dir * outer, color, Vector2.zero);
                    if (i > 0) Join(first + (i - 1) * 2);
                }
            }

            void Bar(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
            {
                int first = mesh.currentVertCount;
                mesh.AddVert(a, color, Vector2.zero);
                mesh.AddVert(b, color, Vector2.zero);
                mesh.AddVert(c, color, Vector2.zero);
                mesh.AddVert(d, color, Vector2.zero);
                Join(first);
            }

            void Join(int first)
            {
                mesh.AddTriangle(first, first + 1, first + 2);
                mesh.AddTriangle(first + 2, first + 1, first + 3);
            }
        }
    }
}
