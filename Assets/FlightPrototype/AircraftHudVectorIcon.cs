using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public enum AircraftHudIconKind
{
    ThrottleUp,
    ThrottleDown,
    TurnLeft,
    TurnRight,
    Power,
    Boost,
    Profiler,
    Settings,
    Exit,
    Layout,
    Reset,
    Resume,
    Confirm,
    Close
}

public sealed class AircraftHudVectorIcon : MaskableGraphic
{
    [SerializeField] AircraftHudIconKind iconKind;

    Rect drawRect;
    float unitScale;

    public void SetIcon(AircraftHudIconKind kind, Color tint)
    {
        iconKind = kind;
        color = tint;
        raycastTarget = false;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        drawRect = GetPixelAdjustedRect();
        unitScale = Mathf.Min(drawRect.width, drawRect.height) / 100f;
        if (unitScale <= 0f) return;

        switch (iconKind)
        {
            case AircraftHudIconKind.ThrottleUp: DrawThrottleUp(vh); break;
            case AircraftHudIconKind.ThrottleDown: DrawThrottleDown(vh); break;
            case AircraftHudIconKind.TurnLeft: DrawTurn(vh, true); break;
            case AircraftHudIconKind.TurnRight: DrawTurn(vh, false); break;
            case AircraftHudIconKind.Power: DrawPower(vh); break;
            case AircraftHudIconKind.Boost: DrawBoost(vh); break;
            case AircraftHudIconKind.Profiler: DrawProfiler(vh); break;
            case AircraftHudIconKind.Settings: DrawGear(vh); break;
            case AircraftHudIconKind.Exit: DrawExit(vh); break;
            case AircraftHudIconKind.Layout: DrawLayout(vh); break;
            case AircraftHudIconKind.Reset: DrawReset(vh); break;
            case AircraftHudIconKind.Resume: DrawResume(vh); break;
            case AircraftHudIconKind.Confirm: DrawConfirm(vh); break;
            case AircraftHudIconKind.Close: DrawClose(vh); break;
        }
    }

    void DrawThrottleUp(VertexHelper vh)
    {
        DrawJet(vh, new Vector2(0f, 4f), 0f, 0.66f);
        DrawLine(vh, new Vector2(-21f, -34f), new Vector2(-21f, -46f), 3.5f);
        DrawLine(vh, new Vector2(0f, -34f), new Vector2(0f, -48f), 3.5f);
        DrawLine(vh, new Vector2(21f, -34f), new Vector2(21f, -46f), 3.5f);
    }

    void DrawThrottleDown(VertexHelper vh)
    {
        DrawJet(vh, new Vector2(0f, 8f), 0f, 0.64f);
        DrawPolygon(vh, new[] { new Vector2(-12f, -22f), new Vector2(-34f, -34f), new Vector2(-31f, -44f), new Vector2(-9f, -34f) });
        DrawPolygon(vh, new[] { new Vector2(12f, -22f), new Vector2(34f, -34f), new Vector2(31f, -44f), new Vector2(9f, -34f) });
        DrawLine(vh, new Vector2(-20f, -38f), new Vector2(20f, -38f), 3f);
    }

    void DrawTurn(VertexHelper vh, bool left)
    {
        float rotation = left ? 30f : -30f;
        DrawJet(vh, Vector2.zero, rotation, 0.67f);
        float mirror = left ? -1f : 1f;
        const float start = -65f;
        const float end = 65f;
        Vector2 previous = TurnArcPoint(start, mirror);
        for (int i = 1; i <= 16; i++)
        {
            float angle = Mathf.Lerp(start, end, i / 16f);
            Vector2 next = TurnArcPoint(angle, mirror);
            DrawLine(vh, previous, next, 3.2f);
            previous = next;
        }

        float radians = end * Mathf.Deg2Rad;
        Vector2 tangent = new Vector2(-Mathf.Sin(radians) * mirror, Mathf.Cos(radians));
        DrawArrowHead(vh, previous, tangent, 10f, 7f, 3.2f);
    }

    Vector2 TurnArcPoint(float angle, float mirror)
    {
        float radians = angle * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(radians) * 42f * mirror, Mathf.Sin(radians) * 42f);
    }

    void DrawJet(VertexHelper vh, Vector2 offset, float rotation, float scale)
    {
        DrawPolygon(vh, new[]
        {
            new Vector2(0f, 45f), new Vector2(6f, 21f), new Vector2(6f, -26f),
            new Vector2(0f, -41f), new Vector2(-6f, -26f), new Vector2(-6f, 21f)
        }, offset, rotation, scale);
        DrawPolygon(vh, new[]
        {
            new Vector2(-5f, 17f), new Vector2(-39f, 3f), new Vector2(-29f, -9f), new Vector2(-6f, -2f)
        }, offset, rotation, scale);
        DrawPolygon(vh, new[]
        {
            new Vector2(5f, 17f), new Vector2(39f, 3f), new Vector2(29f, -9f), new Vector2(6f, -2f)
        }, offset, rotation, scale);
        DrawPolygon(vh, new[]
        {
            new Vector2(-4f, -25f), new Vector2(-20f, -39f), new Vector2(-13f, -39f), new Vector2(-2f, -31f)
        }, offset, rotation, scale);
        DrawPolygon(vh, new[]
        {
            new Vector2(4f, -25f), new Vector2(20f, -39f), new Vector2(13f, -39f), new Vector2(2f, -31f)
        }, offset, rotation, scale);
    }

    void DrawPower(VertexHelper vh)
    {
        DrawArc(vh, Vector2.zero, 34f, 135f, 405f, 5f, 40);
        DrawLine(vh, new Vector2(0f, 17f), new Vector2(0f, 46f), 5f);
    }

    void DrawBoost(VertexHelper vh)
    {
        DrawLine(vh, new Vector2(-34f, 27f), new Vector2(-20f, 27f), 3.5f);
        DrawLine(vh, new Vector2(-39f, 10f), new Vector2(-22f, 10f), 3.5f);
        DrawLine(vh, new Vector2(-34f, -7f), new Vector2(-19f, -7f), 3.5f);
        DrawPolygon(vh, new[]
        {
            new Vector2(9f, 45f), new Vector2(-19f, 5f), new Vector2(-2f, 5f),
            new Vector2(-11f, -45f), new Vector2(23f, 1f), new Vector2(5f, 1f)
        });
    }

    void DrawProfiler(VertexHelper vh)
    {
        DrawArc(vh, new Vector2(0f, -7f), 34f, 180f, 0f, 4f, 28);
        DrawLine(vh, new Vector2(-39f, -16f), new Vector2(39f, -16f), 4f);
        DrawLine(vh, new Vector2(-25f, -29f), new Vector2(-25f, -16f), 4f);
        DrawLine(vh, new Vector2(0f, -29f), new Vector2(0f, -16f), 4f);
        DrawLine(vh, new Vector2(25f, -29f), new Vector2(25f, -16f), 4f);
        DrawLine(vh, new Vector2(0f, -7f), new Vector2(22f, 18f), 4.5f);
        DrawFilledCircle(vh, new Vector2(0f, -7f), 5f, 16);
    }

    void DrawGear(VertexHelper vh)
    {
        Vector2[] teeth = new Vector2[32];
        for (int i = 0; i < teeth.Length; i++)
        {
            float angle = (90f + i * (360f / teeth.Length)) * Mathf.Deg2Rad;
            int step = i % 4;
            float radius = step == 1 || step == 2 ? 39f : 31f;
            teeth[i] = new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);
        }
        DrawClosedLine(vh, teeth, 4f);
        DrawCircle(vh, Vector2.zero, 17f, 4.5f, 24);
        DrawCircle(vh, Vector2.zero, 5f, 3.5f, 16);
    }

    void DrawExit(VertexHelper vh)
    {
        DrawClosedLine(vh, new[]
        {
            new Vector2(-25f, -36f), new Vector2(5f, -36f), new Vector2(5f, 36f),
            new Vector2(-25f, 36f), new Vector2(-25f, -36f)
        }, 4.5f);
        DrawLine(vh, new Vector2(-5f, 0f), new Vector2(37f, 0f), 4.5f);
        DrawArrowHead(vh, new Vector2(37f, 0f), Vector2.right, 12f, 9f, 4.5f);
    }

    void DrawLayout(VertexHelper vh)
    {
        const float outer = 38f;
        const float inner = 21f;
        const float width = 4.5f;
        DrawLine(vh, new Vector2(-outer, -inner), new Vector2(-outer, -outer), width);
        DrawLine(vh, new Vector2(-outer, -outer), new Vector2(-inner, -outer), width);
        DrawLine(vh, new Vector2(inner, -outer), new Vector2(outer, -outer), width);
        DrawLine(vh, new Vector2(outer, -outer), new Vector2(outer, -inner), width);
        DrawLine(vh, new Vector2(outer, inner), new Vector2(outer, outer), width);
        DrawLine(vh, new Vector2(outer, outer), new Vector2(inner, outer), width);
        DrawLine(vh, new Vector2(-inner, outer), new Vector2(-outer, outer), width);
        DrawLine(vh, new Vector2(-outer, outer), new Vector2(-outer, inner), width);
    }

    void DrawReset(VertexHelper vh)
    {
        DrawArc(vh, Vector2.zero, 34f, 40f, 325f, 4.5f, 36);
        float radians = 325f * Mathf.Deg2Rad;
        Vector2 end = new Vector2(Mathf.Cos(radians) * 34f, Mathf.Sin(radians) * 34f);
        Vector2 tangent = new Vector2(-Mathf.Sin(radians), Mathf.Cos(radians));
        DrawArrowHead(vh, end, tangent, 12f, 9f, 4.5f);
    }

    void DrawResume(VertexHelper vh)
    {
        DrawPolygon(vh, new[] { new Vector2(-21f, -33f), new Vector2(34f, 0f), new Vector2(-21f, 33f) });
    }

    void DrawConfirm(VertexHelper vh)
    {
        DrawLine(vh, new Vector2(-34f, -2f), new Vector2(-11f, -25f), 6f);
        DrawLine(vh, new Vector2(-11f, -25f), new Vector2(36f, 27f), 6f);
    }

    void DrawClose(VertexHelper vh)
    {
        DrawLine(vh, new Vector2(-28f, -28f), new Vector2(28f, 28f), 5f);
        DrawLine(vh, new Vector2(-28f, 28f), new Vector2(28f, -28f), 5f);
    }

    void DrawArc(VertexHelper vh, Vector2 center, float radius, float startDegrees, float endDegrees, float width, int segments)
    {
        Vector2 previous = ArcPoint(center, radius, startDegrees);
        for (int i = 1; i <= segments; i++)
        {
            float angle = Mathf.Lerp(startDegrees, endDegrees, i / (float)segments);
            Vector2 next = ArcPoint(center, radius, angle);
            DrawLine(vh, previous, next, width);
            previous = next;
        }
    }

    Vector2 ArcPoint(Vector2 center, float radius, float degrees)
    {
        float radians = degrees * Mathf.Deg2Rad;
        return center + new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)) * radius;
    }

    void DrawCircle(VertexHelper vh, Vector2 center, float radius, float width, int segments)
    {
        DrawArc(vh, center, radius, 0f, 360f, width, segments);
    }

    void DrawFilledCircle(VertexHelper vh, Vector2 center, float radius, int segments)
    {
        Vector2[] points = new Vector2[segments];
        for (int i = 0; i < segments; i++)
        {
            float angle = i * (360f / segments) * Mathf.Deg2Rad;
            points[i] = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }
        DrawPolygon(vh, points);
    }

    void DrawClosedLine(VertexHelper vh, Vector2[] points, float width)
    {
        for (int i = 0; i < points.Length - 1; i++)
            DrawLine(vh, points[i], points[i + 1], width);
        if (points.Length > 2)
            DrawLine(vh, points[points.Length - 1], points[0], width);
    }

    void DrawArrowHead(VertexHelper vh, Vector2 tip, Vector2 direction, float length, float halfWidth, float width)
    {
        direction.Normalize();
        Vector2 perpendicular = new Vector2(-direction.y, direction.x);
        Vector2 basePoint = tip - direction * length;
        DrawLine(vh, tip, basePoint + perpendicular * halfWidth, width);
        DrawLine(vh, tip, basePoint - perpendicular * halfWidth, width);
    }

    void DrawPolygon(VertexHelper vh, Vector2[] points, Vector2 offset, float rotation, float scale)
    {
        if (points == null || points.Length < 3) return;
        int start = vh.currentVertCount;
        Vector2[] transformed = new Vector2[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            transformed[i] = Transform(points[i], offset, rotation, scale);
            AddVertex(vh, transformed[i]);
        }

        float area = 0f;
        for (int i = 0; i < transformed.Length; i++)
        {
            Vector2 current = transformed[i];
            Vector2 next = transformed[(i + 1) % transformed.Length];
            area += current.x * next.y - next.x * current.y;
        }
        float winding = area >= 0f ? 1f : -1f;
        List<int> remaining = new List<int>(transformed.Length);
        for (int i = 0; i < transformed.Length; i++) remaining.Add(i);

        int guard = transformed.Length * transformed.Length;
        while (remaining.Count > 3 && guard-- > 0)
        {
            bool clipped = false;
            for (int i = 0; i < remaining.Count; i++)
            {
                int previousIndex = remaining[(i + remaining.Count - 1) % remaining.Count];
                int currentIndex = remaining[i];
                int nextIndex = remaining[(i + 1) % remaining.Count];
                Vector2 a = transformed[previousIndex];
                Vector2 b = transformed[currentIndex];
                Vector2 c = transformed[nextIndex];
                if (Cross(b - a, c - b) * winding <= 0.00001f) continue;

                bool containsPoint = false;
                for (int j = 0; j < remaining.Count; j++)
                {
                    int pointIndex = remaining[j];
                    if (pointIndex == previousIndex || pointIndex == currentIndex || pointIndex == nextIndex) continue;
                    if (!InsideTriangle(transformed[pointIndex], a, b, c, winding)) continue;
                    containsPoint = true;
                    break;
                }
                if (containsPoint) continue;

                if (winding > 0f) vh.AddTriangle(start + previousIndex, start + currentIndex, start + nextIndex);
                else vh.AddTriangle(start + previousIndex, start + nextIndex, start + currentIndex);
                remaining.RemoveAt(i);
                clipped = true;
                break;
            }
            if (!clipped) break;
        }

        if (remaining.Count == 3)
        {
            if (winding > 0f) vh.AddTriangle(start + remaining[0], start + remaining[1], start + remaining[2]);
            else vh.AddTriangle(start + remaining[0], start + remaining[2], start + remaining[1]);
        }
    }

    static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

    static bool InsideTriangle(Vector2 point, Vector2 a, Vector2 b, Vector2 c, float winding)
    {
        float first = Cross(b - a, point - a) * winding;
        float second = Cross(c - b, point - b) * winding;
        float third = Cross(a - c, point - c) * winding;
        return first >= -0.001f && second >= -0.001f && third >= -0.001f;
    }

    void DrawPolygon(VertexHelper vh, Vector2[] points) => DrawPolygon(vh, points, Vector2.zero, 0f, 1f);

    void DrawLine(VertexHelper vh, Vector2 from, Vector2 to, float width)
        => DrawLine(vh, from, to, width, Vector2.zero, 0f, 1f);

    void DrawLine(VertexHelper vh, Vector2 from, Vector2 to, float width, Vector2 offset, float rotation, float scale)
    {
        Vector2 a = Transform(from, offset, rotation, scale);
        Vector2 b = Transform(to, offset, rotation, scale);
        Vector2 direction = b - a;
        if (direction.sqrMagnitude < 0.0001f) return;
        Vector2 perpendicular = new Vector2(-direction.y, direction.x).normalized * (width * unitScale * scale * 0.5f);
        int start = vh.currentVertCount;
        AddVertex(vh, a + perpendicular);
        AddVertex(vh, b + perpendicular);
        AddVertex(vh, b - perpendicular);
        AddVertex(vh, a - perpendicular);
        vh.AddTriangle(start, start + 1, start + 2);
        vh.AddTriangle(start, start + 2, start + 3);
    }

    Vector2 Transform(Vector2 point, Vector2 offset, float rotation, float scale)
    {
        float radians = rotation * Mathf.Deg2Rad;
        float sine = Mathf.Sin(radians);
        float cosine = Mathf.Cos(radians);
        Vector2 scaled = point * scale;
        Vector2 rotated = new Vector2(scaled.x * cosine - scaled.y * sine, scaled.x * sine + scaled.y * cosine);
        return drawRect.center + (rotated + offset) * unitScale;
    }

    void AddVertex(VertexHelper vh, Vector2 position)
    {
        UIVertex vertex = UIVertex.simpleVert;
        vertex.position = position;
        vertex.color = color;
        vh.AddVert(vertex);
    }
}
