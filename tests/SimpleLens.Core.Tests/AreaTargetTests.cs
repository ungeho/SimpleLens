// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 kudryavka

using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SimpleLens.Core.Areas;
using SimpleLens.Core.Data;
using SimpleLens.Core.Figures;

namespace SimpleLens.Core.Tests;

/// <summary>範囲攻撃の一覧の検査。ゲームデータの値は tools/AreaTargets/generate.py が書き出す。</summary>
public class AreaTargetTests
{
    private static readonly ActionDataSet Data = ActionDataSet.LoadEmbedded();
    private static readonly IReadOnlyList<Sample> Samples = LoadSamples();

    [Fact]
    public void Areas_CoverAllSamples()
    {
        Assert.Equal(292, Samples.Count);
        Assert.Equal(Samples.Select(s => s.Raw.ActionId).Order(), Data.Areas.Keys.Order());
    }

    /// <summary>形状が一覧と違うとゲーム内では表示されないので、使えるレベルの下限と上限で全件を確かめる。</summary>
    [Fact]
    public void EveryArea_IsShownWithExpectedShapeAndOrigin()
    {
        var resolver = new AreaResolver(CorrectionSet.LoadEmbedded());
        var failures = new List<string>();
        foreach (var sample in Samples)
        {
            var entry = Data.Areas[sample.Raw.ActionId];
            foreach (var level in new[] { sample.Level, 100 })
            {
                var effect = resolver.Resolve(sample.Raw, level).Primary;
                if (effect.Shape != entry.Shape || effect.Shape != sample.Shape || effect.Origin != sample.Origin || AreaIcon.Create(effect, entry.Targets) == null)
                {
                    failures.Add($"{entry.Id} {entry.Name} Lv{level}: {effect.Shape}/{effect.Origin}");
                }
            }
        }

        Assert.Empty(failures);
    }

    [Theory]
    [InlineData(25747, AreaShape.Circle, 1, false)] // エクスピアシオン(減衰あり)
    [InlineData(25760, AreaShape.Circle, 1, true)] // ダブルダウン(減衰あり、自分中心)
    [InlineData(25781, AreaShape.Cone, 1, true)] // 奥義波切
    [InlineData(7400, AreaShape.Rectangle, 1, true)] // ナーストレンド
    [InlineData(7422, AreaShape.Circle, 2, false)] // ファウル(減衰はあるが、単体用の技がある)
    [InlineData(162, AreaShape.Circle, 3, false)] // フレア
    [InlineData(25783, AreaShape.Cone, 2, true)] // ラドンバイト
    [InlineData(15994, AreaShape.Circle, 2, true)] // ブレードシャワー
    [InlineData(25872, AreaShape.Circle, 3, false)] // グラビラ(2体では4%差)
    [InlineData(16497, AreaShape.Cone, 3, true)] // オートボウガン(個別に判断)
    [InlineData(86, AreaShape.Rectangle, 3, true)] // ドゥームスパイク
    [InlineData(3550, AreaShape.Circle, 4, true)] // デシメート
    [InlineData(25826, AreaShape.Circle, 4, false)] // トライディザスター
    [InlineData(25776, AreaShape.Circle, null, false)] // 幻影野槌(形だけ)
    public void Representative_HasExpectedIcon(uint id, AreaShape shape, int? targets, bool showSelf)
    {
        var sample = Samples.Single(s => s.Raw.ActionId == id);
        var effect = new AreaResolver(CorrectionSet.LoadEmbedded()).Resolve(sample.Raw, 100).Primary;
        Assert.Equal(new AreaIcon(shape, targets, showSelf), AreaIcon.Create(effect, Data.Areas[id].TargetsAt(100)));
    }

    /// <summary>目安が4体になる技と、その境目のレベル。根拠は docs/範囲攻撃の対象一覧.md。</summary>
    [Theory]
    [InlineData(3550, 60, 93, 94, 100)] // デシメート
    [InlineData(51, 45, 53, 54, 59)] // スチールサイクロン
    [InlineData(16463, 72, 79, 80, 100)] // カオティックサイクロン
    [InlineData(25763, 40, 53, 54, 73)] // 空鳴拳
    [InlineData(25826, 74, 93, 94, 100)] // トライディザスター
    [InlineData(25816, 26, 71, 72, 73)] // エメラルド・アウトバースト
    [InlineData(24376, 25, 93, 94, 100)] // スピニングサイズ
    [InlineData(24377, 45, 93, 94, 100)] // ナイトメアサイズ
    public void FourTargets_OnlyInExpectedLevels(uint id, int learned, int lastThree, int firstFour, int lastFour)
    {
        var entry = Data.Areas[id];
        Assert.Equal(learned, Samples.Single(s => s.Raw.ActionId == id).Level);
        Assert.All(Enumerable.Range(learned, lastThree - learned + 1), level => Assert.Equal(3, entry.TargetsAt(level)));
        Assert.All(Enumerable.Range(firstFour, lastFour - firstFour + 1), level => Assert.Equal(4, entry.TargetsAt(level)));
        Assert.Equal(lastFour == 100 ? 4 : 3, entry.TargetsAt(100));
    }

    [Fact]
    public void FourTargets_AreExactlyTheListedActions() =>
        Assert.Equal([51u, 3550u, 16463u, 24376u, 24377u, 25763u, 25816u, 25826u], Data.Areas.Values.Where(a => a.Levels != null || a.Targets == 4).Select(a => a.Id).Order());

    /// <summary>理論値では4体以上でも、同じ威力や条件で変わる技は、どのレベルでも3点のまま。</summary>
    [Theory]
    [InlineData(16458)] // ホーリーサークル(Divine Might)
    [InlineData(16473)] // 四面脚(型の効果)
    [InlineData(16488)] // 八卦無刃殺(土遁の術)
    [InlineData(16499)] // バイオブラスト(継続ダメージ)
    [InlineData(7530)] // エンムーリネ・アン(時間あたりでは3体)
    [InlineData(24379)] // ワーラル・オブ・デス(3体で同じ威力)
    [InlineData(24392)] // シーフスウェーズ(相手の技で変わる)
    [InlineData(16497)] // オートボウガン(リキャスト短縮)
    public void ConditionalActions_StayAtThree(uint id) => Assert.All(Enumerable.Range(1, 100), level => Assert.Equal(3, Data.Areas[id].TargetsAt(level)));

    [Theory]
    [InlineData("\"targets\": 5")]
    [InlineData("\"targets\": 0")]
    [InlineData("\"targets\": 3, \"levels\": []")]
    [InlineData("\"targets\": 3, \"levels\": [{\"from\": 94, \"to\": 100, \"targets\": 5}]")]
    [InlineData("\"targets\": 3, \"levels\": [{\"from\": 94, \"to\": 100, \"targets\": 3}]")] // 元の数と同じ
    [InlineData("\"targets\": 3, \"levels\": [{\"from\": 95, \"to\": 94, \"targets\": 4}]")]
    [InlineData("\"targets\": 3, \"levels\": [{\"from\": 0, \"to\": 94, \"targets\": 4}]")]
    [InlineData("\"targets\": 3, \"levels\": [{\"from\": 50, \"to\": 60, \"targets\": 4}, {\"from\": 60, \"to\": 70, \"targets\": 2}]")] // 重なり
    [InlineData("\"levels\": [{\"from\": 94, \"to\": 100, \"targets\": 4}]")] // 元の数がない
    public void InvalidTargets_AreRejected(string fields) => Assert.Throws<InvalidDataException>(() => ParseArea(fields));

    [Fact]
    public void ValidLevels_AreAccepted()
    {
        var entry = ParseArea("\"targets\": 3, \"levels\": [{\"from\": 50, \"to\": 59, \"targets\": 4}, {\"from\": 60, \"to\": 70, \"targets\": 2}]").Areas[1];
        Assert.Equal([3, 4, 4, 2, 2, 3], new[] { 49, 50, 59, 60, 70, 71 }.Select(entry.TargetsAt));
        Assert.Equal(4, ParseArea("\"targets\": 4").Areas[1].TargetsAt(1));
    }

    /// <summary>一覧の点の数だけ、実際に赤い丸が描かれる。</summary>
    [Fact]
    public void EveryArea_PaintsItsDots()
    {
        var resolver = new AreaResolver(CorrectionSet.LoadEmbedded());
        Assert.All(Samples, sample =>
        {
            var entry = Data.Areas[sample.Raw.ActionId];
            var canvas = new RedDotCounter();
            foreach (var level in new[] { sample.Level, 100 }.Concat(entry.Levels?.Select(l => l.From) ?? []))
            {
                canvas.Count = 0;
                AreaIcon.Create(resolver.Resolve(sample.Raw, level).Primary, entry.TargetsAt(level))!.Paint(canvas, Vector2.Zero, 44, 1);
                Assert.Equal((entry.Id, level, entry.TargetsAt(level) ?? 0), (entry.Id, level, canvas.Count));
            }
        });
        Assert.Equal([25776u, 44899u], Data.Areas.Values.Where(a => a.Targets == null).Select(a => a.Id).Order());
    }

    /// <summary>Lv50 未満は範囲攻撃ではないので、形が一致せず、公式の表示のままになる。</summary>
    [Theory]
    [InlineData(25805, 49)]
    [InlineData(25806, 49)]
    public void BelowAreaLevel_IsNotShown(uint id, int level)
    {
        var sample = Samples.Single(s => s.Raw.ActionId == id);
        var effect = new AreaResolver(CorrectionSet.LoadEmbedded()).Resolve(sample.Raw, level).Primary;
        Assert.NotEqual(Data.Areas[id].Shape, effect.Shape);
    }

    [Theory]
    [InlineData(9)] // ファストブレード(単体)
    [InlineData(16534)] // ハート・オブ・ラプチャー(範囲回復)
    [InlineData(7535)] // リプライザル(軽減)
    [InlineData(11422)] // 青魔道士の技
    public void OutOfScope_IsNotListed(uint id) => Assert.False(Data.Areas.ContainsKey(id));

    private static ActionDataSet ParseArea(string fields) =>
        ActionDataSet.Parse($$"""{"schemaVersion":1,"gameVersion":"x","areas":[{"id":1,"name":"t","shape":"circle",{{fields}}}],"combos":[]}""");

    private static IReadOnlyList<Sample> LoadSamples()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };
        using var stream = typeof(AreaTargetTests).Assembly.GetManifestResourceStream("area-targets.json")!;
        return JsonSerializer.Deserialize<List<Sample>>(stream, options)!;
    }

    private sealed class RedDotCounter : IFigureCanvas
    {
        public int Count { get; set; }

        public void FillConvex(ReadOnlySpan<Vector2> points, Vector4 color) => Count += color is { X: > 0.9f, Y: < 0.5f, Z: < 0.5f, W: 1 } ? 1 : 0;

        public void Polyline(ReadOnlySpan<Vector2> points, bool closed, Vector4 color, float thickness)
        {
        }
    }

    private sealed record Sample(int Level, AreaShape Shape, EffectOrigin Origin, RawActionData Raw);
}
