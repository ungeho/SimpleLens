# SPDX-License-Identifier: AGPL-3.0-or-later
# Copyright (C) 2026 kudryavka
"""ActionLens の構造化データと decisions.json から、範囲攻撃の対象一覧を作る。

使い方: python tools/AreaTargets/generate.py <ActionLens のフォルダー> [--check]

ActionLens のフォルダーは読むだけで、書き換えない。--check は、書き出さずに今のファイルとの違いだけを調べる。
書き出すもの:
  src/SimpleLens.Core/Data/actions.json の areas(ほかの項目は変えない)
  docs/範囲攻撃の対象一覧.md
  tests/SimpleLens.Core.Tests/Fixtures/area-targets.json(形状の検査に使うゲームデータの値)
"""
import json
import re
import sys
from pathlib import Path

VERSION = "2026.11.25"
ROOT = Path(__file__).resolve().parents[2]
SHAPES = {"circle": "円", "cone": "扇", "rectangle": "直線", "donut": "ドーナツ"}
ORIGINS = {
    "self": "自分", "target": "敵", "selfTowardTarget": "自分から敵の方向", "selfFront": "自分の正面",
    "selfPlaced": "自分の足元に設置", "ground": "指定した地面", "petOrObject": "召喚獣・設置物など",
}
JOBS = {
    19: "ナイト", 20: "モンク", 21: "戦士", 22: "竜騎士", 23: "吟遊詩人", 24: "白魔道士", 25: "黒魔道士", 27: "召喚士",
    28: "学者", 30: "忍者", 31: "機工士", 32: "暗黒騎士", 33: "占星術師", 34: "侍", 35: "赤魔道士", 37: "ガンブレイカー",
    38: "踊り子", 39: "リーパー", 40: "賢者", 41: "ヴァイパー", 42: "ピクトマンサー", 43: "魔獣使い",
}
BLUE_MAGE = 36
MAX_TARGETS = 4  # AreaEntry.MaxTargets と同じ


def load(path):
    return json.loads(path.read_text(encoding="utf-8"))


def level_rows(path):
    """「レベルごとの変化」の表の行を (規則, 下限Lv, 上限Lv, 単体, 範囲, 範囲が上回る対象数) で返す。"""
    text = path.read_text(encoding="utf-8").split("\n## レベルごとの変化")[1].split("\n## ")[0]
    for line in text.splitlines():
        cells = [c.strip() for c in line.split("|")[1:-1]]
        if cells and cells[0].startswith("`"):
            low, high = map(int, cells[1].split("〜"))
            yield cells[0].strip("`"), low, high, cells[2], cells[3], cells[5]


def series_ids(node):
    if isinstance(node, dict):
        for key, value in node.items():
            yield from (x for x in value if isinstance(x, int)) if key == "series" else series_ids(value)
    elif isinstance(node, list):
        for value in node:
            yield from series_ids(value)


def compare(lens, names):
    """技 → 有効レベルの区間ごとの (下限, 上限, 規則, 単体側の威力, 範囲側の1体目の威力, 2体目以降の威力)。値は比を取るためだけに使う。"""
    data, rules = lens / "docs/data", lens / "src/ActionLens.Core/Data"
    result = {}
    owners = {r["id"]: {i for step in r["candidate"] for i in step["series"]} for r in load(rules / "comparison-rules.json")["rules"] if r["kind"] == "targetCount"}
    for rule, low, high, single, area, wins in level_rows(data / f"comparison_summary_{VERSION}.md"):
        # 威力が1つずつ書かれた均一威力の組だけを使う。減衰どうしや、威力のない技を含む組は使わない。
        pattern = r"(.+?) (\d+)(?:\(\d+回の合計\))?"
        s, a = re.fullmatch(pattern, single), re.fullmatch(pattern, area)
        fall = re.fullmatch(r"(.+?) (\d+)\(2体目以降(\d+)%\)", area)
        if not s or not (a or fall):
            continue
        name, value = (a or fall)[1], int((a or fall)[2])
        rest = value if a else value * int(fall[3]) / 100
        ids = [i for i in owners[rule] if names.get(i) == name]
        assert len(ids) == 1, (rule, name)
        result.setdefault(ids[0], []).append(checked((low, high, rule, int(s[2]), value, rest), wins))
    combos = {r["id"]: r for r in load(rules / "combo-rules.json")["rules"]}
    for rule, low, high, single, area, wins in level_rows(data / f"combo_summary_{VERSION}.md"):
        def average(cell):
            return max(int(t) / int(n) for t, n in re.findall(r"= (\d+)/(\d+)=", cell))
        for i in set(series_ids(combos[rule]["area"])):
            result.setdefault(i, []).append(checked((low, high, rule, average(single), average(area), average(area)), wins))
    return result


def ratio(band, targets=2):
    return (band[4] + band[5] * (targets - 1)) / band[3]


def break_even(band):
    """範囲の側が初めて上回る対象数。"""
    return next(n for n in range(1, 100) if ratio(band, n) > 1 + 1e-9)


def checked(band, wins):
    """ここで計算した対象数が、ActionLens の表の値と同じことを確かめる。"""
    # 単体の手順が2通りある行は、値も2つ並ぶ。威力の高いほうと比べるので、多いほうを使う。
    assert break_even(band) == max(map(int, re.findall(r"(\d+)体以上", wins))), (band, wins)
    return band


# ActionLens と同じ「僅差」。差が、大きいほうの2%以下。
CLOSE = 0.98


def is_clear(band):
    """1体少ないと下回り、その数から上回る。どちらも僅差や同値ではない。"""
    n = break_even(band)
    return ratio(band, n - 1) < CLOSE and 1 / ratio(band, n) < CLOSE


def raised(bands, level, conditional):
    """有効レベルごとの、4体以上の目安。区間 [下限, 上限, 対象数] で返す。"""
    result = []
    for at in range(level, 101):
        here = [b for b in bands if b[0] <= at <= b[1]]
        counts = {break_even(b) for b in here}
        if len(counts) != 1 or (n := counts.pop()) < 4 or not all(is_clear(b) for b in here) or any(b[2] in conditional for b in here):
            continue
        assert n <= MAX_TARGETS, f"{n}点の配置がない。AreaIcon に加える: {here}"
        if result and result[-1][1] == at - 1 and result[-1][2] == n:
            result[-1][1] = at
        else:
            result.append([at, at, n])
    return result


def main():
    args = [a for a in sys.argv[1:] if a != "--check"]
    if len(args) != 1:
        sys.exit(__doc__)
    lens = Path(args[0])
    decisions = load(Path(__file__).with_name("decisions.json"))
    areas = {a["id"]: a for a in load(lens / f"docs/data/action_areas_{VERSION}.json")["actions"]}
    effects = {a["id"]: a for a in load(lens / f"docs/data/action_effects_{VERSION}.json")["actions"]}
    potency = {a["id"]: a for a in load(lens / f"docs/data/action_potency_{VERSION}.json")["actions"]}

    # 敵にダメージを与える、面の形をした範囲を持つ技。
    found = {}
    for i, action in areas.items():
        kinds = {r["key"]: r["effects"] for r in effects[i]["ranges"]}
        for effect in action["effects"]:
            if effect["shape"] in SHAPES and any(k["kind"] in ("damage", "damageOverTime") and k["recipient"] == "enemy" for k in kinds.get(effect["key"], [])):
                assert effect["key"] == "primary", f"{i}: 主な範囲以外が攻撃"
                found[i] = effect
    blue = [i for i in found if areas[i]["jobs"] == [BLUE_MAGE]]
    targets_of = {i: e for i, e in found.items() if i not in blue}

    names = {i: a["nameJa"] for i, a in areas.items()}
    bands = compare(lens, names)
    ones = [i for ids in decisions["targets1"].values() for i in ids]
    individual = {d["id"]: d for d in decisions["individual"]}
    listed = ones + list(individual)
    assert len(listed) == len(set(listed)), "decisions.json に重複がある"
    unknown = (set(listed) | {int(i) for i in decisions["notes"]}) - set(targets_of)
    assert not unknown, f"対象にない技がある: {unknown}"

    def usable(i):
        return sorted(b for b in bands.get(i, []) if b[1] >= areas[i]["classJobLevel"])

    conditional = decisions["conditional"]
    decided, basis, levels = {}, {}, {}
    for i in targets_of:
        used = usable(i)
        if i in individual:
            decided[i], basis[i] = individual[i]["targets"], "個別"
        elif i in ones:
            decided[i], basis[i] = 1, "単体でも使う"
        else:
            assert used, f"比較の資料がない。decisions.json に加える: {i} {names[i]}"
            worst = min(used, key=ratio)
            decided[i] = 2 if ratio(worst) >= 1.1 - 1e-9 else 3
            last = min((b for b in used if b[1] == max(x[1] for x in used)), key=ratio)
            basis[i] = f"比較 {last[2]}: 2体で{ratio(last) * 100 - 100:+.0f}%(Lv{last[0]}〜{last[1]})"
            if decided[i] == 3 and (up := raised(used, areas[i]["classJobLevel"], conditional)):
                levels[i] = up
    stale = set(conditional) - {b[2] for i in targets_of for b in usable(i) if break_even(b) >= 4}
    assert not stale, f"4体以上にならない比較が conditional にある: {stale}"

    # actions.json。形式を保つため、areas の部分だけを差し替える。
    path = ROOT / "src/SimpleLens.Core/Data/actions.json"
    text = path.read_text(encoding="utf-8")
    rows = []
    for i in sorted(targets_of):
        row = {"id": i, "name": names[i], "shape": targets_of[i]["shape"]}
        if decided[i] is not None:
            row["targets"] = decided[i]
        if i in levels:
            row["levels"] = [{"from": a, "to": b, "targets": n} for a, b, n in levels[i]]
        rows.append("    " + json.dumps(row, ensure_ascii=False))
    replaced, count = re.subn(r'("areas": \[\n).*?(\n  \])', lambda m: m[1] + ",\n".join(rows) + m[2], text, count=1, flags=re.S)
    assert count == 1
    outputs = {path: replaced}

    # 補正が途中のレベルから始まる技は、それより下では公式の表示のままになる。
    corrected = {c["actionId"]: next((e.get("minLevel") or 0 for e in c["effects"] if e["key"] == "primary"), 0) for c in load(ROOT / "src/SimpleLens.Core/Data/action-area-corrections.json")["actions"]}
    late = [i for i in targets_of if corrected.get(i, 0) > areas[i]["classJobLevel"]]
    assert all(str(i) in decisions["notes"] for i in late), f"レベルの注意を decisions.json に加える: {late}"
    fixture = [json.dumps({"level": max(areas[i]["classJobLevel"], corrected.get(i, 0)), "shape": targets_of[i]["shape"], "origin": targets_of[i]["origin"], "raw": areas[i]["raw"]}) for i in sorted(targets_of)]
    outputs[ROOT / "tests/SimpleLens.Core.Tests/Fixtures/area-targets.json"] = "[\n" + ",\n".join(fixture) + "\n]\n"

    def job(i):
        advanced = [j for j in areas[i]["jobs"] if j in JOBS]
        return " / ".join(JOBS[j] for j in advanced)

    def dots(i):
        if decided[i] is None:
            return "なし"
        return str(decided[i]) + "".join(f"(Lv{a}〜{b} は{n})" for a, b, n in levels.get(i, []))

    def label(i):
        return f"{names[i]} ({i})"

    def note(i):
        return individual[i]["note"] if i in individual else decisions["notes"].get(str(i), "")

    def falloff(i):
        return "あり" if any(c["remainingRatio"] is not None for c in potency[i]["components"]) else ""

    def kept(i, rule, part):
        if rule in conditional:
            return conditional[rule]
        if note(i) and "効果中" in note(i):
            return note(i)
        others = sorted({b[2] for b in usable(i) for p in part if b[2] != rule and b[0] <= p[1] and b[1] >= p[0] and break_even(b) != break_even(p)})
        if others:
            return "ほかの比較(" + "、".join(f"`{o}`" for o in others) + ")では対象数が違う"
        assert all(abs(ratio(b, 3) - 1) < 1e-9 for b in part), (i, rule)
        return "3体で同じ威力"

    order = sorted(targets_of, key=lambda i: (list(JOBS.values()).index(job(i).split(" / ")[0]), areas[i]["classJobLevel"], i))
    doc = [
        "# 範囲攻撃の対象一覧", "",
        f"`tools/AreaTargets/generate.py` が作る。手で編集しない。対象数の判断は `tools/AreaTargets/decisions.json` を直して作り直す。ゲームバージョン {VERSION}、数値の元は ActionLens の調査データ。新しい計測はしていない。", "",
        "## 分類の規則", "",
        "| 赤い点 | 意味 | 決め方 |", "|---|---|---|",
        "| 1 | 単体戦でも普段使う | 選び分ける単体技がないか、単体戦でも使う目的がある。1件ずつ指定した |",
        "| 2 | 2体から明確に有利 | 使えるすべてのレベルで、2体に当てた威力が単体側より10%以上高い |",
        "| 3 | その他の範囲攻撃 | 上のどちらでもない。理論上は4体以上でも、同じ威力、僅差、条件で変わる技を含む |",
        "| 4 | 4体から明確に有利 | 3 の技のうち、現在の有効レベルで、3体では単体側を下回り、4体から上回る。どちらも差が2%を超え、条件に左右されない |",
        "| なし | 判断が難しい | 形だけを出す |", "",
        "「比較」は、説明文の威力による理論値(コンボは1GCDあたりの平均)。「個別」は、規則だけで決めず1件ずつ判断した技。",
        "「単体でも使う」は、比較の資料と技の性質からの判断で、実戦の記録では確かめていない。",
        "2 と 3 の判定は、ActionLens の外部資料照合(The Balance、2026-12-22 取得)とおおむね一致する。主な違いは下の注意に書いた。", "",
        "## 件数", "",
        "| | 件数 |", "|---|---:|", f"| 対象 | {len(targets_of)} |",
    ]
    for value in (1, 2, 3, None):
        doc.append(f"| 赤い点 {'なし' if value is None else value} | {sum(d == value for d in decided.values())} |")
    doc.append(f"| 赤い点 3 のうち、レベルによって4になる | {len(levels)} |")
    for shape, name in SHAPES.items():
        doc.append(f"| {name} | {sum(e['shape'] == shape for e in targets_of.values())} |")
    for origin, name in ORIGINS.items():
        doc.append(f"| 発生位置: {name} | {sum(e['origin'] == origin for e in targets_of.values())} |")
    doc += ["", "## 赤い点4つになる技", "",
            "差は、説明文の威力(コンボは1GCDあたりの平均)による、範囲側と単体側の比較。表にないレベルでは3点のまま。", "",
            "| ジョブ | 技 | 4点のレベル | 比較 | 3体での差 | 4体での差 | ほかのレベル(上回る対象数) |", "|---|---|---|---|---|---|---|"]
    for i in order:
        for low, high, n in levels.get(i, []):
            inside = [b for b in usable(i) if b[0] <= high and b[1] >= low]
            outside = [b for b in usable(i) if b not in inside]
            doc.append(f"| {job(i)} | {label(i)} | {low}〜{high} | {'、'.join(f'`{b[2]}`' for b in inside)} | "
                       + " | ".join("、".join(f"{ratio(b, k) * 100 - 100:+.0f}%" for b in inside) for k in (n - 1, n)) + " | "
                       + ("、".join(f"Lv{max(b[0], areas[i]['classJobLevel'])}〜{b[1]}({break_even(b)}体)" for b in outside) or "—") + " |")
    doc += ["", "5体以上から明確に有利な技はなかった。理論値で5体以上になる比較は、次の表のとおり、どれも条件で対象数が変わる。",
            "", "## 例外と注意", "", "### 個別に判断した技", "", "| ジョブ | 技 | 点 | 理由 |", "|---|---|---|---|"]
    doc += [f"| {job(i)} | {label(i)} | {dots(i)} | {note(i)} |" for i in order if i in individual]
    doc += ["", "### 条件やレベルで目安が変わる技など", "", "点の数は状態では変えない。レベルで変えるのは、上の4点の技だけ。", "", "| ジョブ | 技 | 点 | 注意 |", "|---|---|---|---|"]
    doc += [f"| {job(i)} | {label(i)} | {dots(i)} | {note(i)} |" for i in order if i not in individual and note(i)]
    doc += ["", "### 赤い点3つのうち、2体でも単体側を上回るレベルがある技", "",
            "差が10%未満か、ほかのレベルでは10%に届かないので3にした。", "", "| ジョブ | 技 | 2体で上回るレベル(差) | それ以外 |", "|---|---|---|---|"]

    def ranges(items):
        return "、".join(f"Lv{b[0]}〜{b[1]}({ratio(b) * 100 - 100:+.0f}%)" for b in items) or "—"

    for i in order:
        used = usable(i)
        if decided[i] == 3 and any(ratio(b) > 1 for b in used):
            rules = sorted({b[2] for b in used})
            for rule in rules:
                part = [b for b in used if b[2] == rule]
                if any(ratio(b) > 1 for b in part):
                    doc.append(f"| {job(i)} | {label(i)} `{rule}` | {ranges([b for b in part if ratio(b) > 1])} | {ranges([b for b in part if ratio(b) <= 1])} |")
    doc += ["", "### 3体でも単体側を上回らないレベルがある技", "", "理論値では、もう少し多い敵が必要になるが、4点の条件を満たさないので3にした。", "",
            "| ジョブ | 技 | 上回らないレベル(3体での差、上回る対象数) | 3にした理由 |", "|---|---|---|---|"]
    for i in order:
        for rule in sorted({b[2] for b in usable(i)}):
            part = [b for b in usable(i) if b[2] == rule and break_even(b) >= 4 and not any(low <= b[1] and high >= b[0] for low, high, _ in levels.get(i, []))]
            if decided[i] == 3 and part:
                doc.append(f"| {job(i)} | {label(i)} `{rule}` | " + "、".join(f"Lv{b[0]}〜{b[1]}({ratio(b, 3) * 100 - 100:+.0f}%、{break_even(b)}体)" for b in part) + f" | {kept(i, rule, part)} |")
    doc += ["", "### 形状・発生位置を補正した技", "", "ゲームデータの値だけでは決まらず、ActionLens の補正データを使う技。ゲームデータが変わって補正が合わなくなれば、アイコンは出ず公式の表示になる。", "",
            "| ジョブ | 技 | 形状 | 発生位置 | 未確認の項目 |", "|---|---|---|---|---|"]
    unverified = {"shape": "形状", "radius": "半径", "width": "幅"}
    doc += [f"| {job(i)} | {label(i)} | {SHAPES[targets_of[i]['shape']]} | {ORIGINS[targets_of[i]['origin']]} | {'、'.join(unverified[u] for u in targets_of[i]['unverified']) or '—'} |"
            for i in order if areas[i]["correctionState"] == "applied"]
    doc += ["", "扇の角度は多くの技で不明。アイコンは記号なので、角度や大きさは実際の寸法を表さない。", "", "## 全対象技", ""]
    current = None
    for i in order:
        if job(i) != current:
            current = job(i)
            doc += ["", f"### {current}", "", "| Lv | 技 | 形状 | 発生位置 | 点 | 減衰 | 根拠 |", "|---:|---|---|---|---|---|---|"]
        effect = targets_of[i]
        doc.append(f"| {areas[i]['classJobLevel']} | {label(i)} | {SHAPES[effect['shape']]} | {ORIGINS[effect['origin']]} | {dots(i)} | {falloff(i)} | {basis[i]} |")
    doc += ["", "## 対象外", "",
            "- 回復・軽減・強化だけの範囲技と、単体攻撃。PvP の技。",
            f"- 青魔道士の範囲攻撃 {len(blue)} 件。習得する技を自分で集めるジョブで、単体と範囲の使い分けを決められないため、初期版には含めない。公式の表示のままになる: " + "、".join(names[i] for i in sorted(blue)) + "。", ""]
    outputs[ROOT / "docs/範囲攻撃の対象一覧.md"] = re.sub(r"\n{3,}", "\n\n", "\n".join(doc))

    changed = [p for p, t in outputs.items() if not p.exists() or p.read_text(encoding="utf-8") != t]
    if "--check" in sys.argv:
        print("差分あり: " + ", ".join(str(p.relative_to(ROOT)) for p in changed) if changed else "差分なし")
        sys.exit(1 if changed else 0)
    for p in changed:
        p.write_text(outputs[p], encoding="utf-8", newline="\n")
    print(f"対象 {len(targets_of)} 件、青魔道士 {len(blue)} 件を除外。書き換え {len(changed)} ファイル")


main()
