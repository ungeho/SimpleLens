// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 kudryavka

using System.Text.Json;
using SimpleLens.Core.Combos;
using SimpleLens.Core.Data;

namespace SimpleLens.Core.Tests;

/// <summary>コンボの一覧の検査。ゲームデータの値は tools/ComboReport が書き出す。</summary>
public class ComboDataTests
{
    /// <summary>コンボ元の列がなく、説明文を根拠に加えた技。増やすときは、根拠を確かめてからここにも加える。</summary>
    private static readonly uint[] FromDescription =
    [
        36918, 36919, // ゲベート、グラブカッマー
        36925, // ルイネーター
        16485, 16486, 36967, 36968, 25782, // 返し五剣・雪月花、天道返し、返し波切
        34627, 34628, 34629, 34630, 34631, // 祖霊の牙、祖霊の大蛇牙
        36981, // エクスカベーター
        25885, // クリムゾンストライク
        7525, 7526, // ヴァルフレア、ヴァルホーリー
        34651, 34652, 34657, 34658, 34654, 34655, 34660, 34661, // 色の魔法の2・3手目
    ];

    /// <summary>コンボ元の列は、強化前の魔法剣だけを指す。説明文では、強化後の技からも続く。</summary>
    private static readonly Dictionary<uint, uint> EnchantedToBase = new() { [7527] = 7504, [7528] = 7512, [45960] = 7504, [45961] = 7512 };

    private static readonly ActionDataSet Data = ActionDataSet.LoadEmbedded();
    private static readonly ComboResolver Resolver = new(Data);
    private static readonly IReadOnlyDictionary<uint, Sample> Samples = LoadSamples();

    [Fact]
    public void EveryComboAction_IsListedAfterItsPreviousAction()
    {
        Assert.Equal(84, Samples.Values.Count(s => s.Previous != 0));
        Assert.Equal(Samples.Keys.Order(), Data.ComboActionIds.Order());
        Assert.All(Samples.Values, s => Assert.True(s.Gcd, $"{s.Id} は GCD ではない"));
        var steps = Data.Combos.SelectMany(c => c.Routes).SelectMany(r => r.Skip(1).Select((next, i) => (Previous: r[i], Next: next))).ToList();
        Assert.All(Samples.Values.Where(s => s.Previous != 0), s => Assert.True(
            steps.Any(x => x.Next.Contains(s.Id) && x.Previous.Any(id => EnchantedToBase.GetValueOrDefault(id, id) == s.Previous || id == s.Previous)),
            $"{s.Id} の前に {s.Previous} がない"));
        Assert.Equal(FromDescription.Order(), steps.SelectMany(x => x.Next).Distinct().Where(id => Samples[id].Previous == 0).Order());
    }

    [Fact]
    public void Series_IsOrderedByLevel() => Assert.All(
        Data.Combos.SelectMany(c => c.Routes).SelectMany(r => r),
        s => Assert.Equal(s.OrderBy(id => Samples[id].Level), s));

    /// <summary>レベルシンクを含む全レベルで、使えない技を出さず、説明文の幅に収まる。</summary>
    [Fact]
    public void EveryActionAtEveryLevel_ResolvesToUsableView()
    {
        foreach (var sample in Samples.Values)
        {
            for (var level = sample.Level; level <= 100; level++)
            {
                if (Resolver.Resolve(sample.Id, id => Samples[id].Level <= level) is not { } view)
                {
                    continue;
                }

                var at = $"{sample.Id} Lv{level}";
                Assert.True(view.Current == sample.Id && view.Columns[view.CurrentColumn].Count == 1, at);
                Assert.True(view.Columns.Count is >= 2 and <= ComboResolver.MaxColumns, at);
                Assert.True(view.ActionIds.All(id => Samples[id].Level <= level), at);
                Assert.True(view.ActionIds.Distinct().Count() == view.ActionIds.Count(), at);
                Assert.True(ComboLayout.Create(view).Width <= 342, at);
            }
        }
    }

    /// <summary>前と次の両方が分かれる表示は、ヴァイパーの2手目だけ。候補の枠と線が重ならず、上下も左右も対称になる。</summary>
    [Fact]
    public void BranchesOnBothSides_AreSymmetricAndApart()
    {
        var views = Samples.Keys.Select(id => Resolver.Resolve(id, _ => true)).OfType<ComboView>()
            .Where(v => v.Columns.Count == 3 && v.Columns[0].Count > 1 && v.Columns[2].Count > 1).ToList();
        Assert.Equal([34608u, 34609u, 34616u, 34617u], views.Select(v => v.Current).Order());
        Assert.All(views, view =>
        {
            var layout = ComboLayout.Create(view);
            Assert.Equal([2, 1, 2], view.Columns.Select(c => c.Count));
            Assert.True(layout.Cells[2].IsCurrent && layout.Cells.Count(c => c.IsCurrent) == 1);

            // 右の候補は、左の候補を左右に反転した位置。中央は、上下の候補のちょうど中間。
            Assert.Equal(layout.Width - layout.Cells[0].Position.X - layout.Cells[0].Size, layout.Cells[3].Position.X, 3);
            Assert.Equal(layout.Cells[0].Position.Y, layout.Cells[3].Position.Y, 3);
            Assert.Equal(layout.Height / 2, layout.Cells[2].Position.Y + (layout.Cells[2].Size / 2), 3);

            // 枠の太さ(現在の技は3.5)を含めても、ほかのアイコンと線に触れない。
            foreach (var cell in layout.Cells)
            {
                bool Inside(float x, float y) => x > cell.Position.X - 4 && x < cell.Position.X + cell.Size + 4 && y > cell.Position.Y - 4 && y < cell.Position.Y + cell.Size + 4;
                Assert.DoesNotContain(layout.Lines.SelectMany(l => l), p => Inside(p.X, p.Y));
                Assert.DoesNotContain(layout.Cells.Where(o => o != cell), o => o.Position.X < cell.Position.X + cell.Size + 4 && cell.Position.X < o.Position.X + o.Size + 4
                    && o.Position.Y < cell.Position.Y + cell.Size + 4 && cell.Position.Y < o.Position.Y + o.Size + 4);
                Assert.True(cell.Position.Y >= 3.5f && cell.Position.Y + cell.Size <= layout.Height - 3.5f);
            }
        });
    }

    /// <summary>上位の技に置き換わるもの以外は、Lv100 で必ず順番を出せる。</summary>
    [Fact]
    public void AtMaxLevel_OnlyReplacedActionsHaveNoView()
    {
        var replaced = Data.Combos.SelectMany(c => c.Routes).SelectMany(r => r).SelectMany(s => s.SkipLast(1)).Distinct().Order();
        Assert.Equal(replaced, Samples.Keys.Where(id => Resolver.Resolve(id, _ => true) == null).Order());
    }

    [Theory]
    [InlineData(16459, 100, "[16459] > 25748")] // コンフィテオル
    [InlineData(16459, 80, null)]
    [InlineData(25749, 100, "25748 > [25749] > 25750")]
    [InlineData(75, 100, "[75] > 36954/36955")] // トゥルースラスト
    [InlineData(16479, 100, "[16479] > 36954/36955")] // 竜眼雷電
    [InlineData(36952, 100, "3554/3556 > [36952]")] // 雲蒸竜変
    [InlineData(84, 50, "75 > 78 > [84]")]
    [InlineData(2242, 100, "2240 > [2242] > 2255/3563")] // 風断ち
    [InlineData(2242, 53, "2240 > [2242] > 2255")]
    [InlineData(36963, 100, "[36963] > 7478/7479/7480")] // 暁風
    [InlineData(7480, 100, "36963 > [7480]")] // 雪風
    [InlineData(34606, 100, "[34606] > 34608/34609")] // 壱の牙
    [InlineData(34608, 100, "34606/34607 > [34608] > 34610/34611")]
    [InlineData(34612, 100, "34606/34607 > 34609 > [34612]")]
    [InlineData(34620, 100, "[34620] > 34621/34622")] // 壱の蛇
    [InlineData(34621, 100, "34620 > [34621] > 34622")]
    [InlineData(34622, 100, "34620 > [34622] > 34621")]
    [InlineData(34630, 95, "34629 > [34630]")] // 祖霊の牙【肆】
    [InlineData(34630, 96, "34629 > [34630] > 34631")]
    [InlineData(7413, 100, "7411 > 7412 > [7413]")] // ヒートクリーンショット
    [InlineData(7412, 60, "7411 > [7412] > 2873")]
    [InlineData(7529, 100, "7528 > [7529] > 7525/7526")] // エンルドゥブルマン
    [InlineData(7529, 67, "7527 > 7528 > [7529]")]
    [InlineData(7525, 100, "[7525] > 16530 > 25858")] // ヴァルフレア
    [InlineData(7525, 79, null)]
    [InlineData(16530, 100, "7525/7526 > [16530] > 25858")] // スコーチ
    [InlineData(7504, 100, "[7504] > 7512 > 7516")] // リポスト
    [InlineData(25788, 95, null)] // 回転のこぎり
    [InlineData(25788, 96, "[25788] > 36981")]
    [InlineData(44883, 100, "44879 > [44883] > 44885")] // アクスバイト
    public void Representative_ShowsExpectedOrder(uint id, int level, string? expected) => Assert.Equal(
        expected,
        Resolver.Resolve(id, x => Samples[x].Level <= level) is { } view
            ? string.Join(" > ", view.Columns.Select((c, i) => i == view.CurrentColumn ? $"[{string.Join("/", c)}]" : string.Join("/", c)))
            : null);

    [Theory]
    [InlineData(53)] // 連撃(型)
    [InlineData(74)] // 双竜脚(型)
    [InlineData(16496)] // エイペックスアロー(条件付き)
    [InlineData(24398)] // コムニオ(条件付き)
    [InlineData(2267)] // 雷遁の術
    [InlineData(7503)] // ジョルト(連続魔)
    [InlineData(16533)] // グレア
    [InlineData(15991)] // リバースカスケード
    public void WithoutFixedOrder_IsNotListed(uint id) => Assert.Null(Resolver.Resolve(id, _ => true));

    private static IReadOnlyDictionary<uint, Sample> LoadSamples()
    {
        using var stream = typeof(ComboDataTests).Assembly.GetManifestResourceStream("combo-actions.json")!;
        return JsonSerializer.Deserialize<List<Sample>>(stream, JsonSerializerOptions.Web)!.ToDictionary(s => s.Id);
    }

    private sealed record Sample(uint Id, int Level, uint Previous, bool Gcd);
}
