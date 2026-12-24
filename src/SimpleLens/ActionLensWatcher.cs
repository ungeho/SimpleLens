// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 kudryavka

using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using SimpleLens.Core.Tooltip;

namespace SimpleLens;

/// <summary>ActionLens が読み込まれているかを見張る。</summary>
/// <remarks>
/// Dalamud は、プラグイン一覧のロックを持ったまま通知を呼ぶ。一覧の取得も同じロックを使う。
/// 通知の中でほかのスレッドを待ったり、フレームワークのスレッドで一覧を読んだりすると、デッドロックしうる。
/// そのため、通知では印を付けるだけにし、一覧はスレッドプールで読む。
/// </remarks>
internal sealed class ActionLensWatcher : IDisposable
{
    private const string RivalInternalName = "ActionLens";
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);

    private readonly IDalamudPluginInterface pluginInterface;
    private readonly IPluginLog log;
    private readonly CancellationTokenSource cancellation = new();

    public ActionLensWatcher(IDalamudPluginInterface pluginInterface, IPluginLog log)
    {
        this.pluginInterface = pluginInterface;
        this.log = log;
        pluginInterface.ActivePluginsChanged += OnActivePluginsChanged;
        var token = cancellation.Token;
        _ = Task.Run(() => PollAsync(token), CancellationToken.None);
    }

    public RivalGate Gate { get; } = new();

    public void Dispose()
    {
        pluginInterface.ActivePluginsChanged -= OnActivePluginsChanged;
        cancellation.Cancel();
        cancellation.Dispose();
    }

    private void OnActivePluginsChanged(IActivePluginsChangedEventArgs args)
    {
        if (!args.AffectedInternalNames.Contains(RivalInternalName))
        {
            return;
        }

        if (args.Kind == PluginListInvalidationKind.Unloaded)
        {
            Gate.OnUnloaded();
        }
        else
        {
            // 読み込みと更新。更新の結果として読み込まれていなければ、次の確認で再開する。
            Gate.OnLoaded();
        }
    }

    private async Task PollAsync(CancellationToken token)
    {
        try
        {
            using var timer = new PeriodicTimer(PollInterval);
            do
            {
                Gate.OnPolled(pluginInterface.InstalledPlugins.Any(p => p.InternalName == RivalInternalName && p.IsLoaded));
            }
            while (await timer.WaitForNextTickAsync(token));
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            // 見分けられないときは、競合しない側に倒す。
            Gate.OnLoaded();
            log.Error(ex, "ActionLens の確認に失敗したため、表示を止めます。");
        }
    }
}
