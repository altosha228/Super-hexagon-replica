using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public class PolygonGraphic : MaskableGraphic
{
    public enum Shape
    {
        LeftSongPanel,   // левая чёрная трапеция со скосом справа
        RightStatBar,    // ступенчатая плашка LAST / BEST
        TopRightTab,     // кнопка STAGE SELECT сверху справа
        BottomRetryBar   // нижняя трапеция PRESS ANY KEY TO RETRY
    }

    public Shape shape = Shape.LeftSongPanel;
    public float slant = 40f;
    [Tooltip("Для RightStatBar: ширина тонкой левой части под слово LAST/BEST")]
    public float stepX = 270f;
    [Range(0.2f, 0.9f), Tooltip("Для RightStatBar: высота левой части от общей высоты")]
    public float topHeightRatio = 0.58f;

    [Header("Обводка (для TopRightTab)")]
    public float outlineWidth = 0f;
    public Color outlineColor = new Color(1f, 0.92f, 0.4f, 0.9f);

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = GetPixelAdjustedRect();
        float x0 = r.xMin, x1 = r.xMax, y0 = r.yMin, y1 = r.yMax;
        float w = r.width, h = r.height;
        if (w <= 0.1f || h <= 0.1f) return;

        Color32 fill = color;

        switch (shape)
        {
            case Shape.LeftSongPanel:
            {
                float s = Mathf.Clamp(slant, 0f, w * 0.45f);
                AddQuad(vh,
                    new Vector2(x0, y1),
                    new Vector2(x1 - s, y1),
                    new Vector2(x1, y0),
                    new Vector2(x0, y0), fill);
                break;
            }
            case Shape.RightStatBar:
            {
                float s = Mathf.Clamp(slant, 0f, w * 0.25f);
                float sx = Mathf.Clamp(stepX, s, w - s);
                float yMid = y1 - h * topHeightRatio;

                // Верхняя полоса на всю ширину
                AddQuad(vh,
                    new Vector2(x0, y1),
                    new Vector2(x1, y1),
                    new Vector2(x1, yMid),
                    new Vector2(x0 + s, yMid), fill);

                // Нижний уступ справа под крупное число
                AddQuad(vh,
                    new Vector2(x0 + sx, yMid),
                    new Vector2(x1, yMid),
                    new Vector2(x1, y0),
                    new Vector2(x0 + sx + s, y0), fill);
                break;
            }
            case Shape.TopRightTab:
            {
                float s = Mathf.Clamp(slant, 0f, w * 0.45f);
                float ow = Mathf.Clamp(outlineWidth, 0f, Mathf.Min(w, h) * 0.25f);

                if (ow > 0.01f)
                {
                    Color32 oc = outlineColor;
                    float xLeftMid = x0 + s * (1f - ow / h);

                    // Нижняя обводка
                    AddQuad(vh,
                        new Vector2(xLeftMid, y0 + ow),
                        new Vector2(x1, y0 + ow),
                        new Vector2(x1, y0),
                        new Vector2(x0 + s, y0), oc);

                    // Левая диагональная обводка
                    AddQuad(vh,
                        new Vector2(x0, y1),
                        new Vector2(x0 + ow, y1),
                        new Vector2(xLeftMid + ow, y0 + ow),
                        new Vector2(xLeftMid, y0 + ow), oc);

                    // Основная заливка без наложения на обводку
                    AddQuad(vh,
                        new Vector2(x0 + ow, y1),
                        new Vector2(x1, y1),
                        new Vector2(x1, y0 + ow),
                        new Vector2(xLeftMid + ow, y0 + ow), fill);
                }
                else
                {
                    AddQuad(vh,
                        new Vector2(x0, y1),
                        new Vector2(x1, y1),
                        new Vector2(x1, y0),
                        new Vector2(x0 + s, y0), fill);
                }
                break;
            }
            case Shape.BottomRetryBar:
            {
                float s = Mathf.Clamp(slant, 0f, w * 0.45f);
                AddQuad(vh,
                    new Vector2(x0 + s, y1),
                    new Vector2(x1 - s, y1),
                    new Vector2(x1, y0),
                    new Vector2(x0, y0), fill);
                break;
            }
        }
    }

    static void AddQuad(VertexHelper vh, Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, Color32 col)
    {
        int i = vh.currentVertCount;
        UIVertex v = UIVertex.simpleVert;
        v.color = col;

        v.position = p0; vh.AddVert(v);
        v.position = p1; vh.AddVert(v);
        v.position = p2; vh.AddVert(v);
        v.position = p3; vh.AddVert(v);

        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i, i + 2, i + 3);
    }
}