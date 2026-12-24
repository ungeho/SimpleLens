// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 kudryavka

using System.Text.Json;
using System.Text.Json.Serialization;
using SimpleLens.Core.Areas;

namespace SimpleLens.Core.Data;

/// <param name="Shape">データを作ったときの形状。ゲームの値から求めた形状と違えば、表示しない。</param>
/// <param name="Targets">この数以上の敵がいれば使う、という目安(1〜4)。判断が難しければ null にし、形状だけを示す。</param>
/// <param name="Levels">目安が <paramref name="Targets"/> と違う有効レベルの区間。低い順で、重ならない。</param>
public sealed record AreaEntry(uint Id, string Name, AreaShape Shape, int? Targets = null, IReadOnlyList<LevelTargets>? Levels = null)
{
    /// <summary>描ける点の数の上限。</summary>
    public const int MaxTargets = 4;

    public int? TargetsAt(int level) => Levels?.FirstOrDefault(l => l.From <= level && level <= l.To)?.Targets ?? Targets;

    internal bool IsValid =>
        Id != 0
        && Targets is null or (>= 1 and <= MaxTargets)
        && Shape is AreaShape.Circle or AreaShape.Cone or AreaShape.Rectangle or AreaShape.Donut
        && (Levels is null || (Targets != null && Levels.Count > 0
            && Levels.All(l => l.From >= 1 && l.From <= l.To && l.Targets is >= 1 and <= MaxTargets && l.Targets != Targets)
            && Levels.Zip(Levels.Skip(1)).All(p => p.First.To < p.Second.From)));
}

/// <summary>有効レベルの区間(両端を含む)と、そこでの対象数の目安。</summary>
public sealed record LevelTargets(int From, int To, int Targets);

/// <summary>コンボの手順。分岐は、分岐ごとに1本の手順を並べて表す。</summary>
/// <param name="Routes">手順 → 段 → アップグレードの系列(習得レベルの低い順)。</param>
public sealed record ComboEntry(string Id, IReadOnlyList<IReadOnlyList<IReadOnlyList<uint>>> Routes);

/// <summary>SimpleLens が表示するアクションの一覧。ここにないものは、公式の Tooltip のままにする。</summary>
public sealed class ActionDataSet
{
    private const string ResourceName = "SimpleLens.Core.Data.actions.json";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    private ActionDataSet(IReadOnlyDictionary<uint, AreaEntry> areas, IReadOnlyList<ComboEntry> combos)
    {
        Areas = areas;
        Combos = combos;
    }

    public IReadOnlyDictionary<uint, AreaEntry> Areas { get; }

    public IReadOnlyList<ComboEntry> Combos { get; }

    /// <summary>コンボの表示に使うアクション。アイコンの先読みに使う。</summary>
    public IEnumerable<uint> ComboActionIds => Combos.SelectMany(c => c.Routes).SelectMany(r => r).SelectMany(s => s).Distinct();

    public static ActionDataSet LoadEmbedded()
    {
        using var stream = typeof(ActionDataSet).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"{ResourceName} がない");
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd());
    }

    /// <exception cref="InvalidDataException">内容が不正。</exception>
    public static ActionDataSet Parse(string json)
    {
        var file = JsonSerializer.Deserialize<DataFile>(json, Options);
        if (file is not { SchemaVersion: 1 })
        {
            throw new InvalidDataException("schemaVersion に対応していない");
        }

        if (file.Areas.FirstOrDefault(a => !a.IsValid) is { } area)
        {
            throw new InvalidDataException($"範囲の指定が不正: {area.Id}");
        }

        if (file.Combos.FirstOrDefault(c => c.Routes.Count == 0 || c.Routes.Any(r => r.Count < 2 || r.Any(s => s.Count == 0 || s.Contains(0u)))) is { } combo)
        {
            throw new InvalidDataException($"コンボの指定が不正: {combo.Id}");
        }

        return new(file.Areas.ToDictionary(a => a.Id), file.Combos);
    }

    private sealed record DataFile(int SchemaVersion, string GameVersion, IReadOnlyList<AreaEntry> Areas, IReadOnlyList<ComboEntry> Combos);
}
