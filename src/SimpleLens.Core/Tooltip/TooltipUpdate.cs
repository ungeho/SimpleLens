// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 kudryavka

namespace SimpleLens.Core.Tooltip;

/// <summary>Tooltip の段。ゲームが数値配列の0番に入れる値で、立っている段だけを上から詰めて並べる。</summary>
[Flags]
public enum TooltipSections
{
    None = 0,
    Description = 0x20,
    Level = 0x40,
    ClassJob = 0x80,
}

/// <summary>簡易表示の内容。</summary>
/// <param name="Look">見た目を決める値。これが同じなら、配置をやり直さない。</param>
/// <param name="Placeholder">説明文の代わりに置く、コンボの高さの分の置換文。コンボがなければ null にし、説明文の段ごと隠す。</param>
/// <param name="Content">描画に使う内容。</param>
public sealed record SimplifiedTooltip<T>(object Look, byte[]? Placeholder, T Content)
    where T : class
{
    public TooltipSections HiddenSections =>
        TooltipSections.Level | TooltipSections.ClassJob | (Placeholder == null ? TooltipSections.Description : TooltipSections.None);
}

/// <summary>ゲームの更新処理に渡す値。</summary>
/// <param name="Description">書き込むべき説明文。書き込む必要がなければ null。</param>
public readonly record struct TooltipUpdateInput(byte[]? Description, int Sections, int UpdateFlags);

/// <summary>ゲームの更新処理の直前と直後に呼び、簡易表示と公式表示を切り替える。</summary>
/// <remarks>
/// <para>
/// ゲームは、数値配列の7番の1ビット目(<see cref="ContentUpdate"/>)が立っているときだけ、文字と配置を作り直す。
/// このビットが立つのは、アクションが変わったフレームだけ。文字列配列を書き換えて更新を通知しても、画面の文字は変わらない。
/// そこで、表示を変える必要があれば、ここでビットを立てる。描画には、更新処理を通って実際に反映された内容
/// (<see cref="Shown"/>)だけを使う。
/// </para>
/// <para>段を隠す値は、更新処理の間だけ渡し、直後にゲームの値へ戻す。配列には、ほかから見える変更を残さない。</para>
/// <para>スレッド安全ではない。ゲームのフレームワークスレッドからだけ呼ぶこと。</para>
/// </remarks>
public sealed class TooltipUpdate<T>
    where T : class
{
    public const int ContentUpdate = 1;

    private const TooltipSections AllHidden = TooltipSections.Description | TooltipSections.Level | TooltipSections.ClassJob;

    private readonly DescriptionReplacer replacer = new();
    private SimplifiedTooltip<T>? applied;
    private SimplifiedTooltip<T>? pending;
    private (int Sections, int UpdateFlags)? official;

    /// <summary>画面に反映されている簡易表示。公式表示なら null。</summary>
    public T? Shown => applied?.Content;

    /// <summary>簡易表示が画面か配列に残っているか。</summary>
    public bool IsModified => applied != null || replacer.IsActive || official != null;

    /// <param name="description">説明文の欄の現在の値(終端の NUL を含まない)。</param>
    /// <param name="wanted">出したい簡易表示。公式表示にするなら null。</param>
    public TooltipUpdateInput Before(ReadOnlySpan<byte> description, int sections, int updateFlags, SimplifiedTooltip<T>? wanted)
    {
        // 前回の After が呼ばれていなければ、段の値がまだ隠したままになっている。
        var interrupted = official != null;
        if (official is { } left)
        {
            sections |= left.Sections & (int)AllHidden;
        }

        official = (sections, updateFlags);
        var text = replacer.Apply(description, wanted?.Placeholder);
        var changed = interrupted || text != null || !Equals(wanted?.Look, applied?.Look);
        pending = wanted;
        return new(
            text,
            wanted == null ? sections : sections & ~(int)wanted.HiddenSections,
            changed ? updateFlags | ContentUpdate : updateFlags);
    }

    /// <summary>更新処理のあと、数値配列に戻す値。<see cref="Before"/> と対になっていなければ null。</summary>
    public (int Sections, int UpdateFlags)? After()
    {
        if (official is not { } values)
        {
            return null;
        }

        applied = pending;
        pending = null;
        official = null;
        return values;
    }

    /// <summary>addon が破棄された。画面の内容だけを忘れる(配列は残るので、説明文の控えは持ち続ける)。</summary>
    public void OnAddonFinalized() => applied = pending = null;
}
