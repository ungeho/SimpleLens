// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 kudryavka

using SimpleLens.Core.Data;

namespace SimpleLens.Core.Combos;

/// <summary>表示するコンボ。段ごとに候補を持ち、候補が2つ以上なら分岐を表す。</summary>
/// <param name="CurrentColumn">参照しているアクションの段。候補は必ず1つ。</param>
public sealed record ComboView(IReadOnlyList<IReadOnlyList<uint>> Columns, int CurrentColumn)
{
    public uint Current => Columns[CurrentColumn][0];

    public IEnumerable<uint> ActionIds => Columns.SelectMany(c => c);
}

/// <summary>参照しているアクションの前後の手順を、現在のレベルで使うアクションで求める。</summary>
public sealed class ComboResolver(ActionDataSet data)
{
    public const int MaxColumns = 3;

    /// <param name="actionId">Tooltip に表示しているアクション。</param>
    /// <param name="canUse">有効レベルと習得状態で、そのアクションを使えるか。</param>
    /// <returns>順序を示せなければ null。</returns>
    public ComboView? Resolve(uint actionId, Func<uint, bool> canUse)
    {
        foreach (var combo in data.Combos)
        {
            var routes = combo.Routes.Select(r => ResolveRoute(r, canUse)).Where(r => r.Contains(actionId)).ToList();
            if (routes.Count > 0)
            {
                // 続きを出せなくても、後ろのコンボの途中の段としては示さない。前の技が1つに決まらないため。
                return Build(routes, actionId);
            }
        }

        return null;
    }

    /// <summary>使えない段からは続けられないので、そこで打ち切る。</summary>
    private static List<uint> ResolveRoute(IReadOnlyList<IReadOnlyList<uint>> route, Func<uint, bool> canUse) =>
        route.Select(series => series.LastOrDefault(canUse)).TakeWhile(id => id != 0).ToList();

    private static ComboView? Build(List<List<uint>> routes, uint actionId)
    {
        // 分岐の片方だけを習得していると、打ち切った手順がもう片方の途中までと同じになる。候補の重複は Distinct で除く。
        // 順番を入れ替えられる段では、手順ごとに位置が違う。早いほうに合わせ、もう一方を「次」として示す。
        var position = routes.Min(r => r.IndexOf(actionId));
        routes = routes.Where(r => r.IndexOf(actionId) == position).ToList();
        var length = routes.Max(r => r.Count);
        if (length < 2)
        {
            return null;
        }

        // 3手以下なら全体、長ければ前・現在・次だけを出す。
        var (first, last) = length <= MaxColumns ? (0, length - 1) : (Math.Max(0, position - 1), Math.Min(length - 1, position + 1));
        var columns = new List<IReadOnlyList<uint>>();
        for (var i = first; i <= last; i++)
        {
            var candidates = routes.Where(r => r.Count > i).Select(r => r[i]).Distinct().ToList();
            columns.Add(candidates);

            // 分岐の先は、どの候補の続きか分からなくなるので出さない。
            if (i > position && candidates.Count > 1)
            {
                break;
            }
        }

        return new(columns, position - first);
    }
}
