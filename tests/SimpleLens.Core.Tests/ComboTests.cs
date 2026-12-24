// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 kudryavka

using SimpleLens.Core.Combos;
using SimpleLens.Core.Data;

namespace SimpleLens.Core.Tests;

public class ComboTests
{
    private static readonly Dictionary<uint, int> Levels = new()
    {
        [9] = 1, [15] = 4, [21] = 26, [3539] = 60, [7381] = 6, [16457] = 40, [31] = 1, [37] = 4, [42] = 26, [45] = 50,
    };

    private static string? Show(uint id, int level, ActionDataSet? data = null) =>
        new ComboResolver(data ?? ActionDataSet.LoadEmbedded()).Resolve(id, x => Levels.GetValueOrDefault(x, 1) <= level) is { } view
            ? string.Join(" > ", view.Columns.Select((c, i) => i == view.CurrentColumn ? $"[{string.Join("/", c)}]" : string.Join("/", c)))
            : null;

    [Theory]
    [InlineData(9, 100, "[9] > 15 > 3539")]
    [InlineData(15, 100, "9 > [15] > 3539")]
    [InlineData(3539, 100, "9 > 15 > [3539]")]
    [InlineData(15, 50, "9 > [15] > 21")]
    [InlineData(21, 100, null)]
    [InlineData(9, 20, "[9] > 15")]
    [InlineData(9, 3, null)]
    [InlineData(7381, 100, "[7381] > 16457")]
    [InlineData(7381, 39, null)]
    [InlineData(37, 100, "31 > [37] > 42/45")]
    [InlineData(31, 100, "[31] > 37 > 42/45")]
    [InlineData(45, 100, "31 > 37 > [45]")]
    [InlineData(42, 100, "31 > 37 > [42]")]
    [InlineData(37, 49, "31 > [37] > 42")]
    [InlineData(31, 20, "[31] > 37")]
    [InlineData(25866, 100, null)]
    public void Resolve_FollowsLevelAndBranches(uint id, int level, string? expected) => Assert.Equal(expected, Show(id, level));

    [Theory]
    [InlineData(1, "[1] > 2")]
    [InlineData(3, "2 > [3] > 4")]
    [InlineData(5, "4 > [5]")]
    public void Resolve_LongCombo_ShowsNeighborsOnly(uint id, string expected) =>
        Assert.Equal(expected, Show(id, 100, Data("[[1],[2],[3],[4],[5]]")));

    [Fact]
    public void Resolve_BranchFollowedByMoreSteps_StopsAtBranch() =>
        Assert.Equal("[1] > 2/3/4", Show(1, 100, Data("[[1],[2],[5]],[[1],[3],[6]],[[1],[4]]")));

    [Theory]
    [InlineData(15)]
    [InlineData(37)]
    [InlineData(45)]
    public void Layout_KeepsIconsApartAndInside(uint id)
    {
        var view = new ComboResolver(ActionDataSet.LoadEmbedded()).Resolve(id, _ => true)!;
        var layout = ComboLayout.Create(view);
        Assert.True(layout.Width <= 342, "説明文の幅に収まる");
        Assert.Equal(id, Assert.Single(layout.Cells, c => c.IsCurrent).ActionId);
        Assert.All(layout.Cells, c => Assert.True(c.Position.Y >= 4 && c.Position.Y + c.Size <= layout.Height - 4));
        Assert.All(layout.Lines.SelectMany(l => l), p => Assert.DoesNotContain(layout.Cells, c =>
            p.X > c.Position.X - 2 && p.X < c.Position.X + c.Size + 2 && p.Y > c.Position.Y && p.Y < c.Position.Y + c.Size));
    }

    private static ActionDataSet Data(string routes) =>
        ActionDataSet.Parse($$"""{"schemaVersion":1,"gameVersion":"x","areas":[],"combos":[{"id":"t","routes":[{{routes}}]}]}""");
}
