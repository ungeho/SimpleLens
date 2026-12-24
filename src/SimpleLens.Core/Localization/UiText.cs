// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 kudryavka

namespace SimpleLens.Core.Localization;

/// <summary>設定画面、通知、コマンドの説明の文言。ログは開発者向けなので含めない。</summary>
public sealed record UiText
{
    public static UiText Japanese { get; } = new()
    {
        RivalLoaded = "ActionLens が有効なため、SimpleLens の表示を停止しています。",
        Enabled = "簡易表示を使う",
        AreaIcon = "範囲アイコン",
        Combo = "コンボの順番",
        ShiftHint = "Shift キーを押している間は、公式の Tooltip を表示します。",
        CommandHelp = "SimpleLens の設定を開きます。",
        StateLogged = "SimpleLens の状態をログに出しました。/xllog で確認できます。",
    };

    public static UiText English { get; } = new()
    {
        RivalLoaded = "SimpleLens has stopped its display because ActionLens is enabled.",
        Enabled = "Use the simplified display",
        AreaIcon = "Area icon",
        Combo = "Combo order",
        ShiftHint = "Hold Shift to show the official tooltip.",
        CommandHelp = "Opens the SimpleLens settings.",
        StateLogged = "The state of SimpleLens has been written to the log. Type /xllog to view it.",
    };

    public required string RivalLoaded { get; init; }

    public required string Enabled { get; init; }

    public required string AreaIcon { get; init; }

    public required string Combo { get; init; }

    public required string ShiftHint { get; init; }

    public required string CommandHelp { get; init; }

    public required string StateLogged { get; init; }

    /// <summary>ゲームのクライアント言語に合わせる。日本語以外は、すべて英語にする。</summary>
    /// <param name="clientLanguage">Dalamud の ClientLanguage の名前。</param>
    public static UiText For(string clientLanguage) => clientLanguage == "Japanese" ? Japanese : English;
}
