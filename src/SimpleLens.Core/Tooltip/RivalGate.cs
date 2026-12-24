// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 kudryavka

namespace SimpleLens.Core.Tooltip;

/// <summary>ActionLens が読み込まれている間、SimpleLens を止めるための判定。</summary>
/// <remarks>
/// Dalamud の通知と、定期的な確認の両方を使う。通知は、自分の読み込み中には届かないことがある。
/// 確認の「読み込まれていない」は、相手が後始末をしている途中でも返る。そのため、いったん止めたあとは、
/// アンロードの完了の通知か、続けて <see cref="ReleaseStreak"/> 回の確認があるまで再開しない。
/// どのスレッドから呼んでもよい。
/// </remarks>
public sealed class RivalGate
{
    public const int ReleaseStreak = 3;

    private readonly Lock gate = new();
    private int absentCount;
    private bool unloadedNotified;
    private volatile bool isBlocked = true;

    /// <summary>止めるべきか。最初の確認が終わるまでは真。</summary>
    public bool IsBlocked => isBlocked;

    /// <summary>ActionLens が見つかって止まっているか(最初の確認を待っている間は偽)。</summary>
    public bool IsRivalLoaded { get; private set; }

    public void OnLoaded()
    {
        lock (gate)
        {
            Block();
        }
    }

    /// <summary>アンロードが完了した。別の複製が残っているかもしれないので、次の確認で再開を決める。</summary>
    public void OnUnloaded()
    {
        lock (gate)
        {
            unloadedNotified = true;
        }
    }

    public void OnPolled(bool isRivalLoaded)
    {
        lock (gate)
        {
            if (isRivalLoaded)
            {
                Block();
                return;
            }

            absentCount++;
            if (!IsRivalLoaded || unloadedNotified || absentCount >= ReleaseStreak)
            {
                IsRivalLoaded = false;
                unloadedNotified = false;
                isBlocked = false;
            }
        }
    }

    private void Block()
    {
        IsRivalLoaded = true;
        unloadedNotified = false;
        absentCount = 0;
        isBlocked = true;
    }
}
