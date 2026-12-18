using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public class PolygonGraphic : MaskableGraphic
{
    public enum Shape
    {
        BottomRetryBar,
        TopRightButton,
        LeftSlantedPanel,
        RightSlantedBar,
        Parallelogram,
        ArrowLeft,
        ArrowRight
    }

    [Header("Форма")]
    public Shape shape = Shape.BottomRetryBar;
    public float slant = 30f;

    [Header("Обводка")]
    public float outlineThickness = 4f;
    public Color outlineColor = Color.black;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = GetPixelAdjustedRect();

        if (r.width <= 0f || r.height <= 0f)
            return;

        switch (shape)
        {
            case Shape.BottomRetryBar:
                DrawBottomRetryBar(vh, r, slant, outlineThickness, color, outlineColor);
                break;

            case Shape.TopRightButton:
                DrawTopRightButton(vh, r, slant, outlineThickness, color, outlineColor);
                break;

            case Shape.LeftSlantedPanel:
                DrawLeftSlantedPanel(vh, r, slant, outlineThickness, color, outlineColor);
                break;

            case Shape.RightSlantedBar:
                DrawRightSlantedBar(vh, r, slant, outlineThickness, color, outlineColor);
                break;

            case Shape.Parallelogram:
                DrawParallelogram(vh, r, slant, outlineThickness, color, outlineColor);
                break;

            case Shape.ArrowLeft:
                DrawArrow(vh, r, pointRight: false, color);
                break;

            case Shape.ArrowRight:
                DrawArrow(vh, r, pointRight: true, color);
                break;
        }
    }

    // Трапеция (для RetryBar и TapToStartBtn)
    static void DrawBottomRetryBar(VertexHelper vh, Rect r, float slant, float outline, Color fillColor, Color borderColor)
    {
        float s = Mathf.Clamp(slant, -r.width * 0.45f, r.width * 0.45f);
        float topInset = Mathf.Max(0f, s);
        float botInset = Mathf.Max(0f, -s);

        AddOutlinedQuad(
            vh,
            new Vector2(r.xMin + botInset, r.yMin),
            new Vector2(r.xMin + topInset, r.yMax),
            new Vector2(r.xMax - topInset, r.yMax),
            new Vector2(r.xMax - botInset, r.yMin),
            outline,
            fillColor,
            borderColor
        );
    }

    // Скошенная кнопка в правом верхнем углу (StageSelectBtn / BackBtn)
    static void DrawTopRightButton(VertexHelper vh, Rect r, float slant, float outline, Color fillColor, Color borderColor)
    {
        float s = Mathf.Clamp(Mathf.Abs(slant), 0f, r.width * 0.45f);

        AddOutlinedQuad(
            vh,
            new Vector2(r.xMin + s, r.yMin),
            new Vector2(r.xMin, r.yMax),
            new Vector2(r.xMax, r.yMax),
            new Vector2(r.xMax, r.yMin),
            outline,
            fillColor,
            borderColor
        );
    }

    // Левая панель (LeftSongPanel)
    static void DrawLeftSlantedPanel(VertexHelper vh, Rect r, float slant, float outline, Color fillColor, Color borderColor)
    {
        float s = Mathf.Clamp(Mathf.Abs(slant), 0f, r.width * 0.45f);

        AddOutlinedQuad(
            vh,
            new Vector2(r.xMin, r.yMin),
            new Vector2(r.xMin, r.yMax),
            new Vector2(r.xMax, r.yMax),
            new Vector2(r.xMax - s, r.yMin),
            outline,
            fillColor,
            borderColor
        );
    }

    // Правые плашки (LastBar / BestBar)
    static void DrawRightSlantedBar(VertexHelper vh, Rect r, float slant, float outline, Color fillColor, Color borderColor)
    {
        float s = Mathf.Clamp(Mathf.Abs(slant), 0f, r.width * 0.45f);

        AddOutlinedQuad(
            vh,
            new Vector2(r.xMin, r.yMin),
            new Vector2(r.xMin + s, r.yMax),
            new Vector2(r.xMax, r.yMax),
            new Vector2(r.xMax, r.yMin),
            outline,
            fillColor,
            borderColor
        );
    }

    // Параллелограмм (PrevStageBtn / NextStageBtn)
    static void DrawParallelogram(VertexHelper vh, Rect r, float slant, float outline, Color fillColor, Color borderColor)
    {
        float s = Mathf.Clamp(slant, -r.width * 0.45f, r.width * 0.45f);
        float shiftRight = Mathf.Max(0f, s);
        float shiftLeft = Mathf.Max(0f, -s);

        AddOutlinedQuad(
            vh,
            new Vector2(r.xMin + shiftLeft, r.yMin),
            new Vector2(r.xMin + shiftRight, r.yMax),
            new Vector2(r.xMax - shiftLeft, r.yMax),
            new Vector2(r.xMax - shiftRight, r.yMin),
            outline,
            fillColor,
            borderColor
        );
    }

    // Полая рамка из 4 полос + отдельная внутренняя заливка (прозрачность фона не смешивается с обводкой)
    static void AddOutlinedQuad(
        VertexHelper vh,
        Vector2 bl, Vector2 tl, Vector2 tr, Vector2 br,
        float outline,
        Color fillColor, Color borderColor)
    {
        if (outline <= 0f)
        {
            AddQuad(vh, bl, tl, tr, br, fillColor);
            return;
        }

        Vector2[] p = { bl, tl, tr, br };
        Vector2[] lineOrigin = new Vector2[4];
        Vector2[] lineDir = new Vector2[4];

        for (int i = 0; i < 4; i++)
        {
            Vector2 edge = p[(i + 1) % 4] - p[i];
            float len = edge.magnitude;
            Vector2 dir = len > 0.0001f ? edge / len : Vector2.right;
            // Для обхода по часовой стрелке (bl -> tl -> tr -> br) внутренняя нормаль = (dir.y, -dir.x)
            Vector2 inwardNormal = new Vector2(dir.y, -dir.x);

            lineOrigin[i] = p[i] + inwardNormal * outline;
            lineDir[i] = dir;
        }

        Vector2 ibl = IntersectLines(lineOrigin[3], lineDir[3], lineOrigin[0], lineDir[0], bl);
        Vector2 itl = IntersectLines(lineOrigin[0], lineDir[0], lineOrigin[1], lineDir[1], tl);
        Vector2 itr = IntersectLines(lineOrigin[1], lineDir[1], lineOrigin[2], lineDir[2], tr);
        Vector2 ibr = IntersectLines(lineOrigin[2], lineDir[2], lineOrigin[3], lineDir[3], br);

        // Если обводка слишком толстая и съедает всю фигуру — рисуем только внешний контур
        if (ibl.x >= ibr.x || itl.x >= itr.x || ibl.y >= itl.y || ibr.y >= itr.y)
        {
            AddQuad(vh, bl, tl, tr, br, borderColor);
            return;
        }

        // 4 отдельные грани рамки (без перекрытия центра)
        AddQuad(vh, bl, tl, itl, ibl, borderColor); // левая
        AddQuad(vh, tl, tr, itr, itl, borderColor); // верхняя
        AddQuad(vh, tr, br, ibr, itr, borderColor); // правая
        AddQuad(vh, br, bl, ibl, ibr, borderColor); // нижняя

        // Внутренняя заливка
        if (fillColor.a > 0f)
            AddQuad(vh, ibl, itl, itr, ibr, fillColor);
    }

    static Vector2 IntersectLines(Vector2 p1, Vector2 d1, Vector2 p2, Vector2 d2, Vector2 fallback)
    {
        float denom = d1.x * d2.y - d1.y * d2.x;
        if (Mathf.Abs(denom) < 0.0001f)
            return fallback;

        Vector2 diff = p2 - p1;
        float t = (diff.x * d2.y - diff.y * d2.x) / denom;
        return p1 + d1 * t;
    }

    // Стрелка влево/вправо
    static void DrawArrow(VertexHelper vh, Rect r, bool pointRight, Color col)
    {
        float cx = r.center.x;
        float cy = r.center.y;
        float hw = r.width * 0.5f;
        float hh = r.height * 0.5f;
        float shaftH = hh * 0.45f;
        float headX = pointRight ? (cx + hw * 0.1f) : (cx - hw * 0.1f);
        float tipX = pointRight ? (cx + hw) : (cx - hw);
        float backX = pointRight ? (cx - hw) : (cx + hw);

        AddQuad(
            vh,
            new Vector2(backX, cy - shaftH),
            new Vector2(backX, cy + shaftH),
            new Vector2(headX, cy + shaftH),
            new Vector2(headX, cy - shaftH),
            col
        );

        int idx = vh.currentVertCount;
        UIVertex v = UIVertex.simpleVert;
        v.color = col;
        v.position = new Vector2(headX, cy - hh); vh.AddVert(v);
        v.position = new Vector2(headX, cy + hh); vh.AddVert(v);
        v.position = new Vector2(tipX, cy); vh.AddVert(v);
        vh.AddTriangle(idx, idx + 1, idx + 2);
    }

    static void AddQuad(VertexHelper vh, Vector2 bl, Vector2 tl, Vector2 tr, Vector2 br, Color col)
    {
        int idx = vh.currentVertCount;
        UIVertex v = UIVertex.simpleVert;
        v.color = col;
        v.position = bl; vh.AddVert(v);
        v.position = tl; vh.AddVert(v);
        v.position = tr; vh.AddVert(v);
        v.position = br; vh.AddVert(v);
        vh.AddTriangle(idx, idx + 1, idx + 2);
        vh.AddTriangle(idx, idx + 2, idx + 3);
    }
}