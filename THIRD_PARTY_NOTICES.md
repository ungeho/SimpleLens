# 第三者のソフトウェアと参考資料

SimpleLens は AGPL-3.0-or-later で配布する([LICENSE](LICENSE))。

## 複製して使っているもの(配布物に含まれる)

| 名称 | ライセンス | 複製した箇所 |
|---|---|---|
| [ActionLens](https://github.com/ungeho/ActionLens)(コミット d91e070、作者は同じ kudryavka) | AGPL-3.0-or-later | 範囲の分類と補正データ、Tooltip の表示判定、配置の計算、「距離」「範囲」の移動。複製したファイルの先頭に書いた。テストには、競合の試験用に説明文の追記処理を複製した |

対象数とコンボのデータは、ActionLens の調査データをもとに、SimpleLens 用に分類し直した。

## 実行時に利用するもの(SimpleLens には同梱しない)

以下は Dalamud が実行時に提供する。SimpleLens の配布物(zip)には含まれない。

| 名称 | ライセンス | 用途 |
|---|---|---|
| [Dalamud](https://github.com/goatcorp/Dalamud) | AGPL-3.0 | プラグイン基盤、各種サービス |
| [FFXIVClientStructs](https://github.com/aers/FFXIVClientStructs) | MIT | ゲーム内部構造体(AgentActionDetail、StringArrayData 等) |
| [Lumina](https://github.com/NotAdam/Lumina) / [Lumina.Excel](https://github.com/NotAdam/Lumina.Excel) | WTFPL | ゲームデータ(Excel シート)の読み取り |
| Dalamud.Bindings.ImGui | Dalamud に同梱 | 描画と設定画面 |

## ビルドに利用するもの

| 名称 | ライセンス | 用途 |
|---|---|---|
| [Dalamud.NET.Sdk](https://github.com/goatcorp/Dalamud.NET.Sdk) | MIT | プラグインのビルド |
| [DalamudPackager](https://github.com/goatcorp/DalamudPackager) | EUPL-1.2 | マニフェストと配布物(zip)の生成(配布物には含まれない) |
| [DotNet.ReproducibleBuilds](https://github.com/dotnet/reproducible-builds) | MIT | 再現可能なビルドの設定(配布物には含まれない) |
| xUnit、Microsoft.NET.Test.Sdk | Apache-2.0 / MIT | 自動テスト(配布物には含まれない) |

## 構成を参考にしたもの(ActionLens を通じて。コードの直接の複製はしていない)

| 名称 | ライセンス | 参考にした箇所 |
|---|---|---|
| [goatcorp/SamplePlugin](https://github.com/goatcorp/SamplePlugin) | AGPL-3.0 | プロジェクト構成、Plugin / Configuration / ConfigWindow の構造 |
| [Caraxi/SimpleTweaksPlugin](https://github.com/Caraxi/SimpleTweaksPlugin) | AGPL-3.0 | ActionDetail の StringArrayData の欄の位置 |

## ゲームに由来する情報

FINAL FANTASY XIV © SQUARE ENIX。SimpleLens の AGPL は、以下には及ばない。

- **収録しているもの**: アクションの名前と ID、習得レベル、範囲の区分などの数値。
- **収録していないもの**: 公式の説明文、アイコンなどの画像、音声、ゲームのファイル。コンボのアイコンは、利用者のゲームから実行時に読む。プラグインのアイコンと見本の画像は自作。
