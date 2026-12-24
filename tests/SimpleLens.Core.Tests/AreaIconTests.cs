// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 kudryavka

using System.Numerics;
using SimpleLens.Core.Areas;
using SimpleLens.Core.Data;
using SimpleLens.Core.Figures;

namespace SimpleLens.Core.Tests;

public class AreaIconTests
{
    public static TheoryData<AreaShape, int, bool> All
    {
        get
        {
            var data = new TheoryData<AreaShape, int, bool>();
            foreach (var shape in new[] { AreaShape.Circle, AreaShape.Cone, AreaShape.Rectangle, AreaShape.Donut })
            {
                for (var targets = 1; targets <= 3; targets++)
                {
                    data.Add(shape, targets, true);
                    data.Add(shape, targets, false);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(All))]
    public void Dots_AreInsideAndApart(AreaShape shape, int targets, bool showSelf)
    {
        var icon = new AreaIcon(shape, targets, showSelf);
        Assert.Equal(targets, icon.Dots.Count);
        Assert.All(icon.Outline, p => Assert.True(p.X is >= 2 and <= 98 && p.Y is >= 2 and <= 98, "輪郭が枠からはみ出す"));
        var others = showSelf ? icon.Dots.Append(icon.SelfPosition).ToList() : icon.Dots.ToList();
        for (var i = 0; i < icon.Dots.Count; i++)
        {
            // 点の半径 9.5 に、輪郭の太さの半分を加えた距離。
            Assert.True(DistanceInside(icon.Outline, icon.Dots[i]) >= 11, $"点 {i} が輪郭に近い");
            Assert.All(others.Where((_, j) => j != i), o => Assert.True(Vector2.Distance(o, icon.Dots[i]) >= 21));
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void TargetCenteredCircle_HasDotAtCenterAndIsSymmetric(int targets)
    {
        var dots = new AreaIcon(AreaShape.Circle, targets, false).Dots;
        Assert.Contains(new Vector2(50, 50), dots);
        Assert.All(dots, d => Assert.Contains(new Vector2(100 - d.X, d.Y), dots));
    }

    /// <summary>自分中心の円は、ゲーム内で確認済みの配置を変えない。</summary>
    [Fact]
    public void SelfCenteredCircle_KeepsLayout()
    {
        Assert.Equal([new(50, 22)], new AreaIcon(AreaShape.Circle, 1, true).Dots);
        Assert.Equal([new(26, 36), new(74, 36)], new AreaIcon(AreaShape.Circle, 2, true).Dots);
        Assert.Equal([new(50, 21), new(25, 65), new(75, 65)], new AreaIcon(AreaShape.Circle, 3, true).Dots);
    }

    [Fact]
    public void UnknownTargets_ShowsShapeOnly() => Assert.Empty(new AreaIcon(AreaShape.Cone, null, true).Dots);

    [Theory]
    [InlineData(23, 1)]
    [InlineData(7381, 3)]
    [InlineData(25866, 2)]
    public void EmbeddedData_MatchesGameShape(uint id, int targets)
    {
        // 値はゲームデータ 2026.11.25(自分中心、半径5m)。
        var effect = new AreaResolver(CorrectionSet.LoadEmbedded())
            .Resolve(new RawActionData(id, 2, 0, 5, 0, false, true, false, false, false), 100).Primary;
        var entry = ActionDataSet.LoadEmbedded().Areas[id];
        Assert.Equal(entry.Shape, effect.Shape);
        Assert.Equal(new AreaIcon(AreaShape.Circle, targets, true), AreaIcon.Create(effect, entry.Targets));
    }

    /// <summary>凸多角形の辺までの最短距離。外なら負。</summary>
    private static float DistanceInside(IReadOnlyList<Vector2> outline, Vector2 point) => outline.Select((a, i) =>
    {
        var edge = Vector2.Normalize(outline[(i + 1) % outline.Count] - a);
        var offset = point - a;
        return (edge.X * offset.Y) - (edge.Y * offset.X);
    }).Min();
}
