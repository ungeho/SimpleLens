# SPDX-License-Identifier: AGPL-3.0-or-later
# Copyright (C) 2026 kudryavka
"""公開するファイルと配布物に、公式の説明文が残っていないかを調べる。

使い方: python tools/check_official_text.py <official_texts.txt> [zip のパス]

official_texts.txt は、手元のゲームデータから作った公式の説明文の一覧(1行に1文。リポジトリには入れない)。
ActionLens の tools/PublicTestData の手順で作り、local-data/<版>/ にできる。
続けて一致する部分が、日本語は16文字、英語は8語以上なら表示し、失敗にする。アクションの名前は数えない。
"""
import json
import re
import subprocess
import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
CHARACTERS, WORDS = 16, 8
JAPANESE = re.compile(r"[\u3040-\u30ff\u4e00-\u9fff]")


def words(text):
    return re.findall(r"[A-Za-z][A-Za-z'’-]*|\d+", text.lower())


def grams(items, size):
    return (tuple(items[i:i + size]) if isinstance(items, list) else items[i:i + size] for i in range(len(items) - size + 1))


def main():
    if len(sys.argv) not in (2, 3):
        sys.exit(__doc__)
    japanese, english = set(), set()
    for line in Path(sys.argv[1]).read_text(encoding="utf-8").splitlines():
        if JAPANESE.search(line):
            japanese.update(grams(line, CHARACTERS))
        else:
            english.update(grams(words(line), WORDS))
    if not japanese or not english:
        sys.exit("公式の説明文の一覧に、日本語か英語の文がありません")

    data = json.loads((ROOT / "src/SimpleLens.Core/Data/actions.json").read_text(encoding="utf-8"))
    names = re.compile("|".join(sorted({re.escape(a["name"]) for a in data["areas"]}, key=len, reverse=True)))

    # 公開対象は、Git で管理するファイルと、まだ加えていない(無視されない)ファイル。
    listed = subprocess.run(["git", "ls-files", "-co", "--exclude-standard", "-z"], cwd=ROOT, capture_output=True, check=True).stdout.decode("utf-8")
    sources = [(name, (ROOT / name).read_bytes()) for name in sorted(set(listed.split("\0")) - {""}) if (ROOT / name).exists()]
    if len(sys.argv) == 3:
        with zipfile.ZipFile(sys.argv[2]) as archive:
            sources += [(f"zip:{n}", archive.read(n)) for n in archive.namelist()]
    found = 0
    for name, data in sources:
        # DLL の文字列は UTF-16 で、奇数の位置から始まることもある。埋め込みデータは UTF-8。
        texts = [data.decode("utf-8", "replace")]
        if name.startswith("zip:"):
            texts += [data.decode("utf-16-le", "replace"), data[1:].decode("utf-16-le", "replace")]
        for text in (names.sub("\0", t) for t in texts):
            hits = {g for g in grams(text, CHARACTERS) if g in japanese}
            hits |= {" ".join(g) for g in grams(words(text), WORDS) if g in english}
            for hit in sorted(hits):
                found += 1
                print(f"{name}: {hit}")
    print(f"{len(sources)} ファイル、一致 {found} 件")
    sys.exit(1 if found else 0)


main()
