## 日本語

SimpleLens の最初の公開版です。アクションの Tooltip の長い説明文を、アイコンに置き換えます。

### 機能

- **範囲の形と対象数の目安**: 範囲攻撃292件の右上に、円・扇・直線などの形を出します。赤い点の数が、使い始める敵の数の目安です。
- **コンボの順番**: 15ジョブ163件の固定コンボを、アイコンと矢印で出します。今見ている技には金色の枠が付き、次の技が分かれるときは候補を並べます。レベルシンクと習得状態にも合わせます。
- **Shift キーで公式の Tooltip**: 押している間は、公式の表示に戻ります。
- **ActionLens との競合回避**: ActionLens が有効な間は、自動で表示を止めます。
- **日本語と英語の設定画面**: ゲームのクライアントの言語に合わせます。日本語以外では英語になります。

> [!IMPORTANT]
> - 対象数は、**厳密な最適化の結果ではなく、簡易的な目安**です。レベルや状況では変わりません。
> - 簡易表示では、付与効果や使用条件も隠れます。Shift キーで確かめてください。
> - ゲーム内で確かめたのは、日本語のクライアントでの代表的な技だけです。
> - 青魔道士と PvP のアクションは対象外です。

導入方法は [README](https://github.com/ungeho/SimpleLens#導入方法) にあります。設定は `/simplelens` で開きます。

## English

The first release of SimpleLens. It replaces the long description in action tooltips with icons.

### Features

- **Area shape and suggested number of targets**: 292 area attacks show their shape (circle, cone, line and so on) at the top right. The number of red dots suggests how many enemies it takes to start using the action.
- **Combo order**: 163 actions in fixed combos across 15 jobs are shown with icons and arrows. The current action has a gold frame, and branches list the options. Level sync and learned actions are taken into account.
- **Hold Shift for the official tooltip**: the official display comes back while you hold the key.
- **No conflict with ActionLens**: SimpleLens stops its display automatically while ActionLens is enabled.
- **Settings in Japanese and English**: the language follows your game client. Clients other than Japanese use English.

> [!IMPORTANT]
> - The number of targets is **a simple guideline, not the result of strict optimization**. It does not change with level or situation.
> - The simplified display also hides additional effects and requirements. Hold Shift to see them.
> - Only representative actions have been checked in game, on the Japanese client.
> - Blue Mage and PvP actions are not supported.

See the [README](https://github.com/ungeho/SimpleLens/blob/main/README.en.md#installation) for installation. Type `/simplelens` to open the settings.
