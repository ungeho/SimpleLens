// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 kudryavka

namespace SimpleLens.Core.Tooltip;

/// <summary>説明文(SeString のバイト列)を、識別できる置換文に差し替え、あとで元に戻す。</summary>
/// <remarks>
/// <para>
/// ActionLens は読み込みの途中から同じ欄に追記し始めるが、その時点では読み込み済みと分からない。
/// またプラグイン間の呼び出し順は決まっていない。どの順番でも公式の説明文を失わず、追記も二重にしないために、
/// 置換文の部分だけを元の文に戻す。経緯は docs/調査報告_初期設計.md の4章。
/// </para>
/// <para>スレッド安全ではない。ゲームのフレームワークスレッドからだけ呼ぶこと。</para>
/// </remarks>
public sealed class DescriptionReplacer
{
    private byte[]? original;
    private byte[]? written;

    /// <summary>説明文を差し替えているか。</summary>
    public bool IsActive => written != null;

    /// <param name="current">欄の現在の値(終端の NUL を含まない)。</param>
    /// <param name="placeholder">置換文。公式の説明文には現れないバイト列を含むこと。null なら元に戻す。</param>
    /// <returns>書き込むべき値。書き込む必要がなければ null。</returns>
    public byte[]? Apply(ReadOnlySpan<byte> current, byte[]? placeholder)
    {
        if (placeholder is { Length: 0 })
        {
            throw new ArgumentException("置換文が空だと、あとで見分けられない", nameof(placeholder));
        }

        // 置換文がすでに入っていれば、後ろにほかの追記があっても触らない。
        if (placeholder != null && written != null && placeholder.AsSpan().SequenceEqual(written) && current.IndexOf(written) >= 0)
        {
            return null;
        }

        var recovered = Recover(current);
        if (placeholder == null)
        {
            original = written = null;
            return current.SequenceEqual(recovered) ? null : recovered;
        }

        original = recovered;
        written = placeholder;
        return placeholder;
    }

    private byte[] Recover(ReadOnlySpan<byte> current)
    {
        if (written == null || original == null || current.IndexOf(written) is not (>= 0 and var index))
        {
            // ゲームが新しい説明文を書き込んだ。
            return current.ToArray();
        }

        // 差し替える前の文にも同じ追記があったなら、二重に付けない。
        var tail = current[(index + written.Length)..];
        return tail.Length > 0 && original.AsSpan().EndsWith(tail)
            ? [.. current[..index], .. original]
            : [.. current[..index], .. original, .. tail];
    }
}
