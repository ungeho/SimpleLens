// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 kudryavka

using System.Text;
using System.Text.Json;
using Lumina;
using Lumina.Data;
using SimpleLens.Core.Data;
using Action = Lumina.Excel.Sheets.Action;

Console.OutputEncoding = Encoding.UTF8;
if (args.Length != 3)
{
    Console.Error.WriteLine("使い方: ComboReport <game/sqpack> <ActionLens のフォルダー> <SimpleLens のフォルダー>");
    return 1;
}

// 略称 → 表示名と、下の説明を付けるコンボ。青魔道士は対象外。
var jobs = new (string Prefix, string Name)[]
{
    ("pld", "ナイト"), ("war", "戦士"), ("drk", "暗黒騎士"), ("gnb", "ガンブレイカー"), ("drg", "竜騎士"), ("nin", "忍者"), ("sam", "侍"),
    ("rpr", "リーパー"), ("vpr", "ヴァイパー"), ("mch", "機工士"), ("dnc", "踊り子"), ("smn", "召喚士"), ("rdm", "赤魔道士"), ("pct", "ピクトマンサー"), ("bst", "魔獣使い"),
};
var notes = new Dictionary<string, string>
{
    ["pld-atonement"] = "前の技が次の技の実行条件を付与し、ボタンも変わる",
    ["war-primal"] = "プライマルレンドが必ずルイネーターの実行条件を付与し、ボタンも変わる",
    ["drg-single-raiden"] = "竜眼雷電から始まる2周目以降。続きは同じ",
    ["drg-area-fury"] = "竜眼蒼穹から始まる2周目以降。続きは同じ",
    ["sam-setsugekka"] = "乱れ雪月花が必ず燕返しの実行条件を付与する",
    ["sam-goken"] = "天下五剣が必ず燕返しの実行条件を付与する",
    ["sam-tendo-setsugekka"] = "天道雪月花が必ず燕返しの実行条件を付与する",
    ["sam-tendo-goken"] = "天道五剣が必ず燕返しの実行条件を付与する",
    ["sam-namikiri"] = "奥義波切の後、ボタンが返し波切に変わる",
    ["vpr-vicewinder"] = "2手目と3手目は順番を入れ替えられる。見ている技を先に使う場合の順で示す",
    ["vpr-vicepit"] = "2手目と3手目は順番を入れ替えられる。見ている技を先に使う場合の順で示す",
    ["vpr-reawaken"] = "説明文で、直前の技の後に使うと威力が上がる順番。最後の大蛇牙は祖霊降ろしの効果を終わらせる",
    ["mch-chainsaw"] = "Lv96以上では、回転のこぎりが必ずエクスカベーターの実行条件を付与し、ボタンも変わる",
    ["smn-crimson"] = "クリムゾンサイクロンが必ずクリムゾンストライクの実行条件を付与し、ボタンも変わる",
    ["rdm-finisher"] = "ヴァルフレア・ヴァルホーリーの前は、単体と範囲の魔法剣のどちらもあるので示さない",
    ["rdm-sword"] = "3手でマナスタックが3つたまり、ヴァルフレアかヴァルホーリーが使える",
    ["rdm-sword-ranged"] = "上と同名の別の技(ID が違う)",
    ["rdm-sword-base"] = "マナが足りないときの、強化されていない技",
    ["rdm-moulinet"] = "3手でマナスタックが3つたまり、ヴァルフレアかヴァルホーリーが使える",
    ["pct-triad"] = "前の技が次の色の実行条件を付与し、ボタンも変わる",
    ["pct-triad-area"] = "前の技が次の色の実行条件を付与し、ボタンも変わる",
    ["pct-subtractive"] = "前の技が次の色の実行条件を付与し、ボタンも変わる",
    ["pct-subtractive-area"] = "前の技が次の色の実行条件を付与し、ボタンも変わる",
};

var version = "2026.11.25";
var game = new GameData(args[0], new LuminaOptions { PanicOnSheetChecksumMismatch = true });
var sheet = game.GetExcelSheet<Action>(Language.Japanese)!;
var data = ActionDataSet.LoadEmbedded();
using var areas = JsonDocument.Parse(File.ReadAllText(Path.Combine(args[1], $"docs/data/action_areas_{version}.json")));
var players = areas.RootElement.GetProperty("actions").EnumerateArray()
    .Where(a => !a.GetProperty("jobs").EnumerateArray().Select(j => j.GetInt32()).SequenceEqual([36]))
    .Select(a => a.GetProperty("id").GetUInt32()).ToHashSet();
var ids = players.Where(id => sheet.GetRow(id).ActionCombo.RowId != 0).Union(data.ComboActionIds).Order().ToList();
var unknown = data.ComboActionIds.Where(id => !players.Contains(id) || sheet.GetRow(id).IsPvP).ToList();
if (unknown.Count > 0)
{
    Console.Error.WriteLine($"プレイヤーの技ではない: {string.Join(", ", unknown)}");
    return 1;
}

var rows = ids.Select(id => sheet.GetRow(id)).Select(a =>
    $$"""  {"id": {{a.RowId}}, "level": {{a.ClassJobLevel}}, "previous": {{a.ActionCombo.RowId}}, "gcd": {{(a.CooldownGroup == 58 || a.AdditionalCooldownGroup == 58 ? "true" : "false")}}}""");
Write("tests/SimpleLens.Core.Tests/Fixtures/combo-actions.json", $"[\n{string.Join(",\n", rows)}\n]\n");

string Label(uint id) => sheet.GetRow(id) is var a ? $"{a.Name.ExtractText()} (Lv{a.ClassJobLevel}, {id})" : string.Empty;
var doc = new StringBuilder($"""
    # コンボの対象一覧

    `tools/ComboReport` が、`actions.json` とゲームデータ {version} から作る。手で編集しない。

    ## 対象にする条件

    次のどちらかを満たす、GCD の技の決まった順番だけを対象にした。

    1. ゲームデータの「コンボ元」の列で、前の技が決まっている(下の表の「列」)。
    2. 前の技を使うと、必ず次の技が使えるようになる。または、説明文に順番が書かれている(表の「説明文」)。

    条件付きでしか続かない技、途中に自由な選択が入る技、アビリティによる追撃は、対象にしない。

    ## 表示の規則

    - 3手以下なら全体、4手以上なら前・現在・次。「次」が分かれるところまで示し、その先は出さない。
    - 1つの段に「/」で並ぶ技は、習得レベルと習得状態に合わせて1つだけを出す。
    - 使えない段から先は出さない。1手しか残らなければ、公式の説明文のままにする。

    ## 件数

    コンボ {data.Combos.Count} 組、技 {data.ComboActionIds.Count()} 件、{jobs.Length} ジョブ。

    """.Replace("\r\n", "\n"));
foreach (var (prefix, name) in jobs)
{
    doc.Append($"\n## {name}\n\n| 組 | 順番 | 根拠 | 補足 |\n|---|---|---|---|\n");
    foreach (var combo in data.Combos.Where(c => c.Id.StartsWith(prefix + "-", StringComparison.Ordinal)))
    {
        var column = combo.Routes.All(r => r.Skip(1).All(s => s.Any(id => sheet.GetRow(id).ActionCombo.RowId != 0)));
        var anyColumn = combo.Routes.Any(r => r.Skip(1).Any(s => s.Any(id => sheet.GetRow(id).ActionCombo.RowId != 0)));
        doc.Append($"| `{combo.Id}` | {string.Join("<br>", combo.Routes.Select(r => string.Join(" → ", r.Select(s => string.Join(" / ", s.Select(Label))))))} | {(column ? "列" : anyColumn ? "列、説明文" : "説明文")} | {notes.GetValueOrDefault(combo.Id, string.Empty)} |\n");
    }
}

if (data.Combos.FirstOrDefault(c => !jobs.Any(j => c.Id.StartsWith(j.Prefix + "-", StringComparison.Ordinal))) is { } orphan)
{
    Console.Error.WriteLine($"ジョブが分からない: {orphan.Id}");
    return 1;
}

doc.Append("""

    ## 対象にしなかったもの

    コンボは出さない。範囲攻撃なら範囲アイコンだけの表示、それ以外は公式の表示になる。

    | ジョブ | 技 | 理由 |
    |---|---|---|
    | 白魔道士、黒魔道士、学者、占星術師、賢者 | すべて | 決まった順番の攻撃がない |
    | モンク | 型の技 | 型の順番は決まっているが、各段で使う技は強化の状態で選ぶ |
    | 吟遊詩人 | エイペックスアロー → ブラストアロー | ソウルボイスが80以上のときだけ続く |
    | リーパー | コムニオ → ペルフェクティオ | 別の効果があるときだけ続く |
    | リーパー | ジビトゥとギャロウズ、ヴォイドリーパーとクロスリーパー | 交互に使うと強くなるが、始まりも終わりも決まっていない |
    | 忍者 | 忍術、天地人、雷遁の術 → 月影雷獣 | 印の組み合わせが自由。月影雷獣は、ためて後で使える |
    | 踊り子 | リバースカスケードなど | 確率で使えるようになる |
    | 踊り子 | ステップとフィニッシュ | ステップの順番が毎回変わる |
    | 赤魔道士 | 連続魔 | 組み合わせが自由 |
    | 召喚士 | 召喚獣の技(クリムゾンサイクロン以外) | 召喚の順番が自由 |
    | ピクトマンサー | イマジン系 | 間にモチーフを描く必要があり、続けて使えない |
    | 複数のジョブ | ハイジャンプ → ミラージュダイブ、ビートファング → ジャギュラーリップなど | アビリティによる追撃。GCD の順番ではない |
    | 青魔道士 | すべて | 初期版の対象外 |

    """.Replace("\r\n", "\n"));
Write("docs/コンボの対象一覧.md", doc.ToString().TrimEnd() + "\n");
Console.WriteLine($"コンボ {data.Combos.Count} 組、技 {data.ComboActionIds.Count()} 件。コンボ元の列を持つ技 {ids.Count(id => sheet.GetRow(id).ActionCombo.RowId != 0)} 件");
return 0;

void Write(string path, string text) => File.WriteAllText(Path.Combine(args[2], path), text.Replace("\r\n", "\n"));
