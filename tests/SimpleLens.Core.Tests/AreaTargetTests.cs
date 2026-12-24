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
    [InlineData(25776, AreaShape.Circle, null, false)] // 幻影野槌(形だけ)
    public void Representative_HasExpectedIcon(uint id, AreaShape shape, int? targets, bool showSelf)
    {
        var sample = Samples.Single(s => s.Raw.ActionId == id);
        var effect = new AreaResolver(CorrectionSet.LoadEmbedded()).Resolve(sample.Raw, 100).Primary;
        Assert.Equal(new AreaIcon(shape, targets, showSelf), AreaIcon.Create(effect, Data.Areas[id].Targets));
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
            AreaIcon.Create(resolver.Resolve(sample.Raw, 100).Primary, entry.Targets)!.Paint(canvas, Vector2.Zero, 44, 1);
            Assert.Equal((entry.Id, entry.Targets ?? 0), (entry.Id, canvas.Count));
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

    private static IReadOnlyList<Sample> LoadSamples()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };
        using var stream = typeof(AreaTargetTests).Assembly.GetManifestResourceStream("area-targets.json")!;
        return JsonSerializer.Deserialize<List<Sample>>(stream, options)!;
    }

    private sealed class RedDotCounter : IFigureCanvas
    {
        public int Count { get; private set; }

        public void FillConvex(ReadOnlySpan<Vector2> points, Vector4 color) => Count += color is { X: > 0.9f, Y: < 0.5f, Z: < 0.5f, W: 1 } ? 1 : 0;

        public void Polyline(ReadOnlySpan<Vector2> points, bool closed, Vector4 color, float thickness)
        {
        }
    }

    private sealed record Sample(int Level, AreaShape Shape, EffectOrigin Origin, RawActionData Raw);
}
