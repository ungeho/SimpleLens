// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 kudryavka

using System.Numerics;
using SimpleLens.Core.Areas;

namespace SimpleLens.Core.Figures;

/// <summary>描画先。ゲーム内では ImGui、確認用の道具では SVG。</summary>
public interface IFigureCanvas
{
    /// <summary>凸多角形を塗る。点は画面上の時計回り。</summary>
    void FillConvex(ReadOnlySpan<Vector2> points, Vector4 color);

    void Polyline(ReadOnlySpan<Vector2> points, bool closed, Vector4 color, float thickness);
}

/// <summary>範囲の形と、対象数の目安を示す赤い点。大きさや角度は、実際の寸法を表さない。</summary>
/// <param name="Targets">点の数(1〜4)。null なら形だけを描く。</param>
/// <param name="ShowSelf">自分が範囲の起点か。</param>
public sealed record AreaIcon(AreaShape Shape, int? Targets, bool ShowSelf)
{
    /// <summary>図形の座標系の一辺。</summary>
    private const float Extent = 100f;

    private const float Radius = 44f;
    private const float InnerRadius = 15f;
    private const float ConeRadius = 84f;
    private const float ConeHalfAngle = 33f;
    private const float DotRadius = 9.5f;
    private const float SelfRadius = 6.5f;

    private static readonly Vector2 Center = new(50, 50);
    private static readonly Vector2 Apex = new(50, 93);

    /// <summary>描けない形なら null。</summary>
    public static AreaIcon? Create(AreaEffect effect, int? targets) =>
        effect.Shape is AreaShape.Circle or AreaShape.Cone or AreaShape.Rectangle or AreaShape.Donut
            ? new(effect.Shape, targets, effect.Origin is EffectOrigin.Self or EffectOrigin.SelfPlaced or EffectOrigin.SelfFront or EffectOrigin.SelfTowardTarget)
            : null;

    public Vector2 SelfPosition => Shape is AreaShape.Cone or AreaShape.Rectangle ? Apex : Center;

    public IReadOnlyList<Vector2> Dots => (Shape, Targets) switch
    {
        (_, null) => [],
        (AreaShape.Cone, 1) => [new(50, 40)],
        (AreaShape.Cone, 2) => [new(34, 40), new(66, 40)],
        (AreaShape.Cone, 3) => [new(50, 22), new(32, 42), new(68, 42)],
        (AreaShape.Cone, _) => [new(50, 21), new(27, 35), new(73, 35), new(50, 50)],
        (AreaShape.Rectangle, 1) => [new(50, 42)],
        (AreaShape.Rectangle, 2) => [new(50, 28), new(50, 58)],
        (AreaShape.Rectangle, 3) => [new(50, 19), new(50, 43), new(50, 67)],

        // 1列では点が重なるので、点の大きさを保って左右にずらす。
        (AreaShape.Rectangle, _) => [new(44, 16), new(56, 34.5f), new(44, 53), new(56, 71.5f)],

        // 対象を中心とする円は、中央の点が対象、残りが周りの敵。
        (AreaShape.Circle, 1) when !ShowSelf => [Center],
        (AreaShape.Circle, 2) when !ShowSelf => [Center, new(50, 21)],
        (AreaShape.Circle, 3) when !ShowSelf => [Center, new(25, 66), new(75, 66)],
        (AreaShape.Circle, _) when !ShowSelf => [Center, new(50, 21), new(25, 66), new(75, 66)],

        // 円の中心に自分がいるときや、中心が空いているドーナツでは、中央を避ける。
        (_, 1) => [new(50, 22)],
        (_, 2) => [new(26, 36), new(74, 36)],
        (_, 3) => [new(50, 21), new(25, 65), new(75, 65)],
        (_, _) => [new(29, 29), new(71, 29), new(29, 71), new(71, 71)],
    };

    /// <summary>範囲の輪郭。凸多角形。</summary>
    public IReadOnlyList<Vector2> Outline => Shape switch
    {
        AreaShape.Cone => [Apex, .. Arc(Apex, ConeRadius, -90 - ConeHalfAngle, -90 + ConeHalfAngle, 24)],
        AreaShape.Rectangle => [new(33, 5), new(67, 5), new(67, 93), new(33, 93)],
        _ => Circle(Center, Radius, 48),
    };

    public void Paint(IFigureCanvas canvas, Vector2 origin, float size, float alpha)
    {
        var scale = size / Extent;
        Vector2[] Map(IEnumerable<Vector2> points) => points.Select(p => origin + (p * scale)).ToArray();
        var line = new Vector4(0.89f, 0.71f, 0.34f, alpha);
        var fill = new Vector4(0.89f, 0.71f, 0.34f, 0.2f * alpha);
        var thickness = MathF.Max(1f, 3.5f * scale);
        var outline = Map(Outline);
        if (Shape == AreaShape.Donut)
        {
            // 中心を塗らないよう、帯を四角形に分ける。
            var inner = Map(Circle(Center, InnerRadius, 48));
            for (var i = 0; i < outline.Length; i++)
            {
                var next = (i + 1) % outline.Length;
                canvas.FillConvex([outline[i], outline[next], inner[next], inner[i]], fill);
            }

            canvas.Polyline(inner, true, line, thickness);
        }
        else
        {
            canvas.FillConvex(outline, fill);
        }

        canvas.Polyline(outline, true, line, thickness);
        if (ShowSelf)
        {
            Disc(SelfPosition, SelfRadius, new(0.36f, 0.78f, 0.64f, alpha));
        }

        foreach (var dot in Dots)
        {
            Disc(dot, DotRadius, new(0.95f, 0.36f, 0.36f, alpha));
        }

        void Disc(Vector2 center, float radius, Vector4 color)
        {
            // 暗い縁を付けて、範囲の塗りと分ける。
            canvas.FillConvex(Map(Circle(center, radius + 2.5f, 20)), new(0.08f, 0.08f, 0.08f, 0.85f * alpha));
            canvas.FillConvex(Map(Circle(center, radius, 20)), color);
        }
    }

    private static Vector2[] Circle(Vector2 center, float radius, int segments) => Arc(center, radius, 0, 360f * (segments - 1) / segments, segments);

    private static Vector2[] Arc(Vector2 center, float radius, float from, float to, int count) => Enumerable.Range(0, count)
        .Select(i => (from + ((to - from) * i / (count - 1))) * MathF.PI / 180)
        .Select(a => center + (radius * new Vector2(MathF.Cos(a), MathF.Sin(a))))
        .ToArray();
}
