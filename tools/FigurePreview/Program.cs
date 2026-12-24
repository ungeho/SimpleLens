// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 kudryavka

using System.Globalization;
using System.Numerics;
using System.Text;
using SimpleLens.Core.Areas;
using SimpleLens.Core.Combos;
using SimpleLens.Core.Data;
using SimpleLens.Core.Figures;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args is ["sample", var samplePath])
{
    File.WriteAllText(samplePath, Sample());
    return 0;
}

if (args.Length != 1)
{
    Console.Error.WriteLine("使い方: FigurePreview <出力する HTML のパス>、または FigurePreview sample <出力する HTML のパス>(README の見本)");
    return 1;
}

var html = new StringBuilder("<!DOCTYPE html><meta charset=\"utf-8\"><title>SimpleLens preview</title><style>body{background:#2b2b2b;color:#ddd;font:13px sans-serif;margin:16px}figure{display:inline-block;margin:6px 10px;text-align:center}</style>");
foreach (var size in new[] { 44f, 64f, 128f })
{
    html.Append($"<h3>範囲アイコン {size}px</h3>");
    foreach (var shape in new[] { AreaShape.Circle, AreaShape.Cone, AreaShape.Rectangle, AreaShape.Donut })
    {
        foreach (int? targets in new int?[] { 1, 2, 3, 4, null })
        {
            var canvas = new SvgCanvas();
            new AreaIcon(shape, targets, true).Paint(canvas, Vector2.Zero, size, 1);
            Add(canvas, size, size, $"{shape} {targets?.ToString() ?? "-"}");
        }
    }

    foreach (int? targets in new int?[] { 1, 2, 3, 4, null })
    {
        var canvas = new SvgCanvas();
        new AreaIcon(AreaShape.Circle, targets, false).Paint(canvas, Vector2.Zero, size, 1);
        Add(canvas, size, size, $"対象中心 {targets?.ToString() ?? "-"}");
    }

    html.Append("<br>");
}

html.Append("<h3>コンボ(100% と 150%)</h3>");
var resolver = new ComboResolver(ActionDataSet.LoadEmbedded());
foreach (var scale in new[] { 1f, 1.5f })
{
    foreach (var id in new uint[] { 9, 15, 7381, 37, 31, 45, 75, 36952, 36963, 34608, 34616, 34612, 34622, 7529, 16530, 25749 })
    {
        var layout = ComboLayout.Create(resolver.Resolve(id, _ => true)!);
        var canvas = new SvgCanvas();
        layout.Paint(canvas, new(6, 0), scale, 1, (cell, at, size) => canvas.Icon(cell.ActionId, at, size));
        Add(canvas, (layout.Width * scale) + 12, layout.Height * scale, $"{id}");
    }

    html.Append("<br>");
}

File.WriteAllText(args[0], html.ToString());
return 0;

// README に載せる見本。ゲームのアイコンは使わず、番号の付いた四角で代える。
static string Sample()
{
    var page = new StringBuilder("<!DOCTYPE html><meta charset=\"utf-8\"><style>body{background:#2b2b2b;color:#ddd;font:14px/1.5 'Yu Gothic UI',sans-serif;margin:0;padding:20px 24px;width:792px}h3{font-size:15px;color:#e3b557;margin:0 0 10px}div{display:flex;align-items:flex-end;margin-bottom:22px}figure{flex:1;margin:0;text-align:center}figcaption{margin-top:8px}</style>");
    page.Append("<h3>範囲アイコン / Area icons</h3><div>");
    foreach (var (shape, targets, self, caption) in new[]
    {
        (AreaShape.Circle, 1, false, "敵中心の円・1体から<br>Circle on target, 1+"),
        (AreaShape.Circle, 3, true, "自分中心の円・3体から<br>Circle on self, 3+"),
        (AreaShape.Circle, 4, true, "自分中心の円・4体から<br>Circle on self, 4+"),
        (AreaShape.Cone, 2, true, "扇・2体から<br>Cone, 2+"),
        (AreaShape.Rectangle, 3, true, "直線・3体から<br>Line, 3+"),
    })
    {
        var canvas = new SvgCanvas();
        new AreaIcon(shape, targets, self).Paint(canvas, Vector2.Zero, 88, 1);
        page.Append($"<figure><svg width=\"88\" height=\"88\">{canvas}</svg><figcaption>{caption}</figcaption></figure>");
    }

    page.Append("</div><h3>コンボの順番 / Combo order</h3><div style=\"margin:0\">");
    foreach (var (view, caption) in new[]
    {
        (new ComboView([[1], [2], [3]], 1), "3手のコンボ<br>3-step combo"),
        (new ComboView([[1], [2], [3, 4]], 1), "次が分かれるとき<br>Branching next step"),
        (new ComboView([[1, 2], [3], [4, 5]], 1), "前後が分かれるとき<br>Branches on both sides"),
    })
    {
        var layout = ComboLayout.Create(view);
        var canvas = new SvgCanvas();
        layout.Paint(canvas, new(6, 0), 1, 1, (cell, at, size) => canvas.Icon(cell.ActionId, at, size));
        page.Append($"<figure><svg width=\"{layout.Width + 12}\" height=\"{layout.Height}\">{canvas}</svg><figcaption>{caption}</figcaption></figure>");
    }

    return page.Append("</div>").ToString();
}

void Add(SvgCanvas canvas, float width, float height, string caption) =>
    html.Append($"<figure><svg width=\"{width}\" height=\"{height}\">{canvas}</svg><figcaption>{caption}</figcaption></figure>");

internal sealed class SvgCanvas : IFigureCanvas
{
    private readonly StringBuilder svg = new();

    public void FillConvex(ReadOnlySpan<Vector2> points, Vector4 color) =>
        svg.Append($"<polygon points=\"{Points(points)}\" fill=\"{Rgb(color)}\" fill-opacity=\"{color.W}\"/>");

    public void Polyline(ReadOnlySpan<Vector2> points, bool closed, Vector4 color, float thickness) =>
        svg.Append($"<{(closed ? "polygon" : "polyline")} points=\"{Points(points)}\" fill=\"none\" stroke=\"{Rgb(color)}\" stroke-opacity=\"{color.W}\" stroke-width=\"{thickness}\"/>");

    /// <summary>ゲームのアイコンの代わり。</summary>
    public void Icon(uint id, Vector2 at, float size) =>
        svg.Append($"<rect x=\"{at.X}\" y=\"{at.Y}\" width=\"{size}\" height=\"{size}\" fill=\"#3d5a80\"/><text x=\"{at.X + (size / 2)}\" y=\"{at.Y + (size / 2) + 4}\" fill=\"#fff\" font-size=\"11\" text-anchor=\"middle\">{id}</text>");

    public override string ToString() => svg.ToString();

    private static string Points(ReadOnlySpan<Vector2> points) => string.Join(' ', points.ToArray().Select(p => $"{p.X:F2},{p.Y:F2}"));

    private static string Rgb(Vector4 c) => $"rgb({(int)(c.X * 255)},{(int)(c.Y * 255)},{(int)(c.Z * 255)})";
}
