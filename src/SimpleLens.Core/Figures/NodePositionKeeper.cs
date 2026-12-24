// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 kudryavka

using System.Numerics;

namespace SimpleLens.Core.Figures;

/// <summary>動かしたノードを、ActionLens と切り替わるときにも、最初の位置へ戻せるようにする。</summary>
/// <remarks>
/// <see cref="MovedNode"/> は、他者が動かした位置を新しい「もとの位置」とみなす。ActionLens も同じなので、
/// 読み込みの途中で両方が動かすと、本当の位置がどちらからも失われる。そこで、動かす前の位置を別に覚えておく。
/// ActionLens は、自分が置いた位置と違う位置を見つけると、それを「もとの位置」として覚え直す。
/// </remarks>
public sealed class NodePositionKeeper
{
    private readonly MovedNode moved = new();
    private Vector2? baseline;

    public Vector2 GetOriginal(Vector2 current) => moved.GetOriginal(current);

    /// <returns>書き込むべき位置。書き込む必要がなければ null。</returns>
    public Vector2? MoveTo(Vector2 target, Vector2 current)
    {
        baseline ??= current;
        return moved.MoveTo(target, current);
    }

    /// <param name="force">他者が動かしていても、最初の位置へ戻す。ActionLens に譲るときに使う。</param>
    public Vector2? Restore(Vector2 current, bool force)
    {
        var position = moved.MoveTo(null, current);
        if (force && baseline is { } first)
        {
            position = first == current ? null : first;
            moved.Forget();
        }

        baseline = null;
        return position;
    }

    /// <summary>addon が破棄されたときに呼ぶ。</summary>
    public void Forget()
    {
        moved.Forget();
        baseline = null;
    }
}
