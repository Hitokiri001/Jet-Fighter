using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class AircraftHudButtonPlate : MaskableGraphic
{
    [SerializeField] Color edgeColor = Color.white;
    [SerializeField] bool circular;

    public void SetStyle(Color faceColor, Color outlineColor, bool useCircle)
    {
        color = faceColor;
        edgeColor = outlineColor;
        circular = useCircle;
        raycastTarget = true;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect rect = GetPixelAdjustedRect();
        if (rect.width <= 0f || rect.height <= 0f) return;

        Color stroke = edgeColor;
        stroke.a *= color.a;
        if (circular)
        {
            float radius = Mathf.Min(rect.width, rect.height) * 0.47f;
            AddFilledCircle(vh, rect.center, radius, color, 48);
            AddCircleOutline(vh, rect.center, radius, Mathf.Max(1f, radius * 0.035f), stroke, 48);
            Color inset = stroke;
            inset.a *= 0.38f;
            AddCircleOutline(vh, rect.center, radius * 0.78f, Mathf.Max(1f, radius * 0.018f), inset, 48);
            DrawTicks(vh, rect.center, radius, stroke);
            return;
        }

        float cut = Mathf.Min(rect.width, rect.height) * 0.13f;
        Vector2[] outer = CutCorners(rect, 0f, cut);
        AddFilledPolygon(vh, outer, color);
        AddClosedOutline(vh, outer, Mathf.Max(1f, Mathf.Min(rect.width, rect.height) * 0.018f), stroke);

        Color insetColor = stroke;
        insetColor.a *= 0.34f;
        Vector2[] inner = CutCorners(rect, Mathf.Min(rect.width, rect.height) * 0.07f, cut * 0.72f);
        AddClosedOutline(vh, inner, Mathf.Max(1f, Mathf.Min(rect.width, rect.height) * 0.009f), insetColor);

        float accentWidth = Mathf.Max(1.5f, Mathf.Min(rect.width, rect.height) * 0.022f);
        AddLine(vh, new Vector2(rect.xMin + cut * 1.3f, rect.yMax - accentWidth),
            new Vector2(rect.xMin + cut * 2.8f, rect.yMax - accentWidth), accentWidth, stroke);
        AddLine(vh, new Vector2(rect.xMax - cut * 2.8f, rect.yMin + accentWidth),
            new Vector2(rect.xMax - cut * 1.3f, rect.yMin + accentWidth), accentWidth, stroke);
    }

    static Vector2[] CutCorners(Rect rect, float inset, float cut)
    {
        return new[]
        {
            new Vector2(rect.xMin + inset + cut, rect.yMin + inset),
            new Vector2(rect.xMax - inset - cut, rect.yMin + inset),
            new Vector2(rect.xMax - inset, rect.yMin + inset + cut),
            new Vector2(rect.xMax - inset, rect.yMax - inset - cut),
            new Vector2(rect.xMax - inset - cut, rect.yMax - inset),
            new Vector2(rect.xMin + inset + cut, rect.yMax - inset),
            new Vector2(rect.xMin + inset, rect.yMax - inset - cut),
            new Vector2(rect.xMin + inset, rect.yMin + inset + cut)
        };
    }

    static void AddFilledPolygon(VertexHelper vh, Vector2[] points, Color fill)
    {
        if (points.Length < 3) return;
        Vector2 center = Vector2.zero;
        for (int i = 0; i < points.Length; i++) center += points[i];
        center /= points.Length;
        int start = vh.currentVertCount;
        AddVertex(vh, center, fill);
        for (int i = 0; i < points.Length; i++) AddVertex(vh, points[i], fill);
        for (int i = 0; i < points.Length; i++)
            vh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % points.Length);
    }

    static void AddFilledCircle(VertexHelper vh, Vector2 center, float radius, Color fill, int segments)
    {
        Vector2[] points = new Vector2[segments];
        for (int i = 0; i < segments; i++)
        {
            float angle = i * (360f / segments) * Mathf.Deg2Rad;
            points[i] = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }
        AddFilledPolygon(vh, points, fill);
    }

    static void AddClosedOutline(VertexHelper vh, Vector2[] points, float width, Color stroke)
    {
        for (int i = 0; i < points.Length; i++)
            AddLine(vh, points[i], points[(i + 1) % points.Length], width, stroke);
    }

    static void AddCircleOutline(VertexHelper vh, Vector2 center, float radius, float width, Color stroke, int segments)
    {
        Vector2 previous = center + Vector2.right * radius;
        for (int i = 1; i <= segments; i++)
        {
            float angle = i * (360f / segments) * Mathf.Deg2Rad;
            Vector2 next = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            AddLine(vh, previous, next, width, stroke);
            previous = next;
        }
    }

    static void DrawTicks(VertexHelper vh, Vector2 center, float radius, Color stroke)
    {
        for (int i = 0; i < 8; i++)
        {
            float angle = (22.5f + i * 45f) * Mathf.Deg2Rad;
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            AddLine(vh, center + direction * radius * 0.84f, center + direction * radius * 0.94f,
                Mathf.Max(1f, radius * 0.022f), stroke);
        }
    }

    static void AddLine(VertexHelper vh, Vector2 from, Vector2 to, float width, Color stroke)
    {
        Vector2 direction = to - from;
        if (direction.sqrMagnitude < 0.001f) return;
        Vector2 perpendicular = new Vector2(-direction.y, direction.x).normalized * width * 0.5f;
        int start = vh.currentVertCount;
        AddVertex(vh, from + perpendicular, stroke);
        AddVertex(vh, to + perpendicular, stroke);
        AddVertex(vh, to - perpendicular, stroke);
        AddVertex(vh, from - perpendicular, stroke);
        vh.AddTriangle(start, start + 1, start + 2);
        vh.AddTriangle(start, start + 2, start + 3);
    }

    static void AddVertex(VertexHelper vh, Vector2 position, Color vertexColor)
    {
        UIVertex vertex = UIVertex.simpleVert;
        vertex.position = position;
        vertex.color = vertexColor;
        vh.AddVert(vertex);
    }
}
