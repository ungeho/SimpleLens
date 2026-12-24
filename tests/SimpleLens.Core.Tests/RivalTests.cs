// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 kudryavka

using System.Numerics;
using SimpleLens.Core.Figures;
using SimpleLens.Core.Tooltip;

namespace SimpleLens.Core.Tests;

/// <summary>切り替えに使う部品ごとのテスト。全体の順序は <see cref="TooltipUpdateTests"/>。</summary>
public class RivalTests
{
    [Fact]
    public void Replacer_ShiftRestoresExactBytes_AndReplacesAgain()
    {
        var replacer = new DescriptionReplacer();
        byte[] official = [1, 2, 3], placeholder = [9, 9];
        Assert.Equal(placeholder, replacer.Apply(official, placeholder));
        Assert.Null(replacer.Apply(placeholder, placeholder));
        Assert.Equal(official, replacer.Apply(placeholder, null));
        Assert.False(replacer.IsActive);
        Assert.Null(replacer.Apply(official, null));
        Assert.Equal(placeholder, replacer.Apply(official, placeholder));
    }

    [Fact]
    public void Replacer_ChangesPlaceholder_WithoutLosingOriginal()
    {
        var replacer = new DescriptionReplacer();
        replacer.Apply([1, 2], [9]);
        Assert.Equal([8, 8], replacer.Apply([9], [8, 8]));
        Assert.Equal([1, 2], replacer.Apply([8, 8], null));
        Assert.Throws<ArgumentException>(() => replacer.Apply([1], []));
    }

    [Fact]
    public void Gate_StopsImmediately_AndResumesOnlyWhenSafe()
    {
        var gate = new RivalGate();
        Assert.True(gate.IsBlocked);
        gate.OnPolled(false);
        Assert.False(gate.IsBlocked);
        gate.OnLoaded();
        Assert.True(gate.IsBlocked);

        // 相手の後始末の途中でも「読み込まれていない」と見えるので、1回では再開しない。
        gate.OnPolled(false);
        Assert.True(gate.IsBlocked);
        gate.OnUnloaded();
        Assert.True(gate.IsBlocked);
        gate.OnPolled(true);
        Assert.True(gate.IsBlocked);
        gate.OnUnloaded();
        gate.OnPolled(false);
        Assert.False(gate.IsBlocked);

        // 通知が来なくても、いずれ再開する。
        gate.OnLoaded();
        for (var i = 0; i < RivalGate.ReleaseStreak; i++)
        {
            Assert.True(gate.IsBlocked);
            gate.OnPolled(false);
        }

        Assert.False(gate.IsBlocked);
    }

    [Theory]
    [InlineData(200, 20, true)]
    [InlineData(200, 20, false)]
    [InlineData(150, 40, true)]
    [InlineData(150, 40, false)]
    public void Position_BothMovedDuringLoading_ReturnsToOfficialPosition(float x, float y, bool simpleLensUpdatesBetween)
    {
        Vector2 official = new(280, 38), node = official, ours = new(200, 20), theirs = new(x, y);
        var simpleLens = new NodePositionKeeper();
        var actionLens = new MovedNode();
        node = simpleLens.MoveTo(ours, node) ?? node;
        node = actionLens.MoveTo(theirs, node) ?? node;
        if (simpleLensUpdatesBetween)
        {
            node = simpleLens.MoveTo(ours, node) ?? node;
            node = actionLens.MoveTo(theirs, node) ?? node;
        }

        // SimpleLens が譲ったあと、ActionLens が次の更新で動かし、最後に戻す。
        node = simpleLens.Restore(node, force: true) ?? node;
        Assert.Equal(official, node);
        node = actionLens.MoveTo(theirs, node) ?? node;
        Assert.Null(simpleLens.Restore(node, force: true));
        node = actionLens.MoveTo(null, node) ?? node;
        Assert.Equal(official, node);
    }
}
