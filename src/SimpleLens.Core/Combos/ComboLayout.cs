// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 kudryavka

using System.Numerics;
using SimpleLens.Core.Figures;

namespace SimpleLens.Core.Combos;

public readonly record struct ComboCell(uint ActionId, Vector2 Position, float Size, bool IsCurrent);

/// <summary>コンボのアイコンと線の配置。単位は UI 倍率をかける前の座標。</summary>
public sealed record ComboLayout(float Width, float Height, IReadOnlyList<ComboCell> Cells, IReadOnlyList<IReadOnlyList<Vector2>> Lines)
{
    public const float IconSize = 40f;

    /// <summary>枠が隣の文字に触れないための、上下の余白。</summary>
    private const float Margin = 5f;

    private const float ColumnGap = 38f;
    private const float RowGap = 8f;
    private const float LineInset = 7f;
    private const float ArrowHead = 5f;

    public static ComboLayout Create(ComboView view)
    {
        var sizes = view.Columns.Select(c => c.Count switch { 1 => IconSize, 2 => 34f, _ => 30f }).ToList();
        var heights = view.Columns.Select((c, i) => (c.Count * sizes[i]) + ((c.Count - 1) * RowGap)).ToList();
        var height = heights.Max() + (Margin * 2);
        var middle = height / 2;
        var cells = new List<ComboCell>();
        var lines = new List<IReadOnlyList<Vector2>>();
        var x = 0f;
        IReadOnlyList<float> previous = [];
        for (var i = 0; i < view.Columns.Count; i++)
        {
            var top = middle - (heights[i] / 2);
            var centers = view.Columns[i].Select((_, row) => top + (row * (sizes[i] + RowGap)) + (sizes[i] / 2)).ToList();
            if (i > 0)
            {
                Connect(lines, x + LineInset, x + ColumnGap - LineInset, previous, centers);
                x += ColumnGap;
            }

            cells.AddRange(view.Columns[i].Select((id, row) => new ComboCell(id, new(x, centers[row] - (sizes[i] / 2)), sizes[i], i == view.CurrentColumn)));
            x += sizes[i];
            previous = centers;
        }

        return new(x, height, cells, lines);
    }

    /// <summary>1対1なら矢印、どちらかが複数なら枝分かれの線でつなぐ。</summary>
    private static void Connect(List<IReadOnlyList<Vector2>> lines, float left, float right, IReadOnlyList<float> from, IReadOnlyList<float> to)
    {
        if (from.Count == 1 && to.Count == 1)
        {
            var tip = new Vector2(right, to[0]);
            lines.Add([new(left, from[0]), tip]);
            lines.Add([tip + new Vector2(-ArrowHead, -ArrowHead), tip, tip + new Vector2(-ArrowHead, ArrowHead)]);
            return;
        }

        var stem = (left + right) / 2;
        lines.AddRange(from.Select(y => (IReadOnlyList<Vector2>)[new(left, y), new(stem, y)]));
        lines.Add([new(stem, MathF.Min(from.Min(), to.Min())), new(stem, MathF.Max(from.Max(), to.Max()))]);
        lines.AddRange(to.Select(y => (IReadOnlyList<Vector2>)[new(stem, y), new(right, y)]));
    }

    /// <summary>線と枠を描く。アイコンは <paramref name="drawIcon"/> が、線と枠の間に描く。</summary>
    public void Paint(IFigureCanvas canvas, Vector2 origin, float scale, float alpha, Action<ComboCell, Vector2, float> drawIcon)
    {
        foreach (var line in Lines)
        {
            canvas.Polyline(line.Select(p => origin + (p * scale)).ToArray(), false, new(0.93f, 0.93f, 0.93f, alpha), 2f * scale);
        }

        foreach (var cell in Cells)
        {
            var position = origin + (cell.Position * scale);
            var size = cell.Size * scale;
            drawIcon(cell, position, size);

            // 現在の技だけを、太い金色の枠で囲む。
            var (grow, thickness, color) = cell.IsCurrent
                ? (2f * scale, 3f * scale, new Vector4(1f, 0.78f, 0.27f, alpha))
                : (0f, 1f * scale, new Vector4(0.55f, 0.55f, 0.55f, alpha));
            Vector2 min = position - new Vector2(grow), max = position + new Vector2(size + grow);
            canvas.Polyline([min, new(max.X, min.Y), max, new(min.X, max.Y)], true, color, thickness);
        }
    }
}
