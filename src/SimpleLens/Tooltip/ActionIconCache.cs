// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 kudryavka

using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Plugin.Services;
using LuminaAction = Lumina.Excel.Sheets.Action;

namespace SimpleLens.Tooltip;

/// <summary>コンボに使うアイコンを先に読み込み、プラグインが動いている間は保持する。</summary>
/// <remarks>読み込み終わるまで説明文を隠さないために、描画の前に状態を調べられるようにしている。</remarks>
internal sealed class ActionIconCache : IDisposable
{
    private readonly CancellationTokenSource cancellation = new();
    private readonly Dictionary<uint, Task<IDalamudTextureWrap>> icons = [];

    public ActionIconCache(ITextureProvider textures, IDataManager dataManager, IPluginLog log, IEnumerable<uint> actionIds)
    {
        var sheet = dataManager.GetExcelSheet<LuminaAction>();
        foreach (var id in actionIds)
        {
            if (sheet.GetRowOrDefault(id) is { Icon: not 0 } action && textures.TryGetFromGameIcon(new GameIconLookup(action.Icon), out var texture))
            {
                icons[id] = texture.RentAsync(cancellation.Token);
            }
            else
            {
                log.Warning($"アイコンが見つからないので、この技を含むコンボは表示しません: Action {id}");
            }
        }
    }

    /// <summary>読み込みが成功か失敗で終わった数。変わったら、表示を決め直す。</summary>
    public int CompletedCount => icons.Values.Count(t => t.IsCompleted);

    public int Count => icons.Count;

    public IDalamudTextureWrap? Find(uint actionId) => icons.TryGetValue(actionId, out var task) && task.IsCompletedSuccessfully ? task.Result : null;

    public void Dispose()
    {
        cancellation.Cancel();
        foreach (var task in icons.Values)
        {
            task.ContinueWith(
                t =>
                {
                    if (t.IsCompletedSuccessfully)
                    {
                        t.Result.Dispose();
                    }
                    else
                    {
                        _ = t.Exception;
                    }
                },
                TaskScheduler.Default);
        }

        cancellation.Dispose();
    }
}
