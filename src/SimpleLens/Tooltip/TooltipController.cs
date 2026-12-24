// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 kudryavka

using System.Numerics;
using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Interface.Utility;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Enums;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Lumina.Text;
using Lumina.Text.ReadOnly;
using SimpleLens.Core.Areas;
using SimpleLens.Core.Combos;
using SimpleLens.Core.Data;
using SimpleLens.Core.Figures;
using SimpleLens.Core.Tooltip;
using LuminaAction = Lumina.Excel.Sheets.Action;

namespace SimpleLens.Tooltip;

/// <summary>アクション Tooltip の説明文を、範囲アイコンとコンボの順番に置き換える。</summary>
/// <remarks>
/// <para>
/// 描けると分かったときだけ説明文を隠す。描けなくなったら公式の説明文に戻す。
/// 説明文の欄を置換文に差し替え、不要な段を隠すと、高さの計算と余白詰めはゲームが行う。その場所に ImGui で重ねて描く。
/// </para>
/// <para>ゲームのメモリーに触れる処理は、すべてフレームワークのスレッドで行う。</para>
/// </remarks>
internal sealed unsafe class TooltipController : IDisposable
{
    public const string AddonName = "ActionDetail";

    // StringArrayData の欄と、ActionDetail.uld(2026.11.25)のノード。使う前に名前と種類を確かめる。
    private const int NameField = 0;
    private const int DescriptionField = 13;
    private const uint DescriptionNodeId = 19;

    // NumberArrayData の欄。意味は、2026.11.25 の実行ファイルの更新処理で確かめた。
    private const int SectionsField = 0;
    private const int UpdateFlagsField = 7;

    private const float DefaultLineHeight = 17f;

    /// <summary>描画がこのフレーム数だけ呼ばれなければ、Dalamud の UI が隠されているとみなす。</summary>
    private const int StalledFrames = 5;

    /// <summary>図形を置く空きがないと判断するまでのフレーム数。</summary>
    private const int NoSpaceFrames = 3;

    private readonly IAddonLifecycle addonLifecycle;
    private readonly IDataManager dataManager;
    private readonly IClientState clientState;
    private readonly IPlayerState playerState;
    private readonly IUnlockState unlockState;
    private readonly IKeyState keyState;
    private readonly IFramework framework;
    private readonly IGameGui gameGui;
    private readonly IPluginLog log;
    private readonly Configuration configuration;
    private readonly RivalGate gate;
    private readonly ActionIconCache icons;
    private readonly ActionDataSet data;
    private readonly ComboResolver combos;
    private readonly AreaResolver areas;
    private readonly TooltipHeaderLayout header;

    private readonly TooltipUpdate<View> update = new();
    private readonly ImGuiFigureCanvas canvas = new();
    private readonly byte[] marker = CreateMarker();
    private readonly HashSet<uint> failedActions = [];
    private readonly HashSet<uint> noSpaceActions = [];

    private bool isRefreshing;
    private bool isShiftHeld;
    private bool wasSuppressed = true;
    private bool refreshRequested;
    private int completedIcons = -1;
    private int framesSinceDraw = StalledFrames;
    private int framesWithoutSpace;
    private bool loggedUpdateError;

    public TooltipController(
        IAddonLifecycle addonLifecycle, IDataManager dataManager, IClientState clientState, IPlayerState playerState, IUnlockState unlockState,
        IKeyState keyState, IFramework framework, IGameGui gameGui, IPluginLog log, Configuration configuration, RivalGate gate, ActionIconCache icons,
        ActionDataSet data, AreaResolver areas)
    {
        this.addonLifecycle = addonLifecycle;
        this.dataManager = dataManager;
        this.clientState = clientState;
        this.playerState = playerState;
        this.unlockState = unlockState;
        this.keyState = keyState;
        this.framework = framework;
        this.gameGui = gameGui;
        this.log = log;
        this.configuration = configuration;
        this.gate = gate;
        this.icons = icons;
        this.data = data;
        this.areas = areas;
        combos = new ComboResolver(data);

        addonLifecycle.RegisterListener(AddonEvent.PreRequestedUpdate, AddonName, OnPreRequestedUpdate);
        addonLifecycle.RegisterListener(AddonEvent.PostRequestedUpdate, AddonName, OnPostRequestedUpdate);
        addonLifecycle.RegisterListener(AddonEvent.PreFinalize, AddonName, OnFinalize);
        header = new TooltipHeaderLayout(addonLifecycle, gameGui, framework, log, () => update.Shown?.Area != null && !IsSuppressed, () => gate.IsBlocked);
        framework.Update += OnFrameworkUpdate;
    }

    /// <summary>変更を加えてはいけない状態か。</summary>
    private bool IsSuppressed => !configuration.Enabled || gate.IsBlocked || isShiftHeld || framesSinceDraw >= StalledFrames;

    public void Dispose()
    {
        framework.Update -= OnFrameworkUpdate;
        addonLifecycle.UnregisterListener(AddonEvent.PreRequestedUpdate, AddonName, OnPreRequestedUpdate);
        addonLifecycle.UnregisterListener(AddonEvent.PostRequestedUpdate, AddonName, OnPostRequestedUpdate);
        addonLifecycle.UnregisterListener(AddonEvent.PreFinalize, AddonName, OnFinalize);

        // 「距離」「範囲」の位置を戻してから、説明文を戻す。
        header.Dispose();
        try
        {
            if (!framework.RunOnFrameworkThread(() => Refresh(forceOfficial: true)).Wait(TimeSpan.FromSeconds(5)))
            {
                log.Warning("説明文の復元がタイムアウトしました。");
            }
        }
        catch (Exception ex)
        {
            log.Error(ex, "説明文を復元できませんでした。");
        }
    }

    /// <summary>設定を変えたあとに呼ぶ。次のフレームで、表示中の Tooltip に反映する。</summary>
    public void RequestRefresh()
    {
        noSpaceActions.Clear();
        refreshRequested = true;
    }

    /// <summary>UiBuilder.Draw から呼ぶ。</summary>
    public void Draw()
    {
        framesSinceDraw = 0;
        if (update.Shown is not { } current || IsSuppressed || !IsShowing(current))
        {
            return;
        }

        try
        {
            var addon = GetDrawnAddon();
            if (addon == null || !header.HasContent)
            {
                return;
            }

            canvas.DrawList = ImGui.GetBackgroundDrawList(ImGuiHelpers.MainViewport);
            DrawArea(current, addon);
            DrawCombo(current, addon);
        }
        catch (Exception ex)
        {
            log.Error(ex, $"描画できないため、公式の説明文に戻します: Action {current.ActionId}");
            failedActions.Add(current.ActionId);
            refreshRequested = true;
        }
        finally
        {
            canvas.DrawList = default;
        }
    }

    /// <summary>問題を調べるための情報。フレームワークのスレッドで呼ぶ。</summary>
    public IReadOnlyList<string> Describe()
    {
        var lines = new List<string>
        {
            $"suppressed={IsSuppressed} enabled={configuration.Enabled} blocked={gate.IsBlocked} shift={isShiftHeld} framesSinceDraw={framesSinceDraw} icons={icons.CompletedCount}/{icons.Count}",
            $"shown={(update.Shown is { } v ? $"Action {v.ActionId} area={v.Area} combo={(v.Combo is { } c ? $"{c.Width}x{c.Height}" : "なし")}" : "なし")} modified={update.IsModified}",
            $"failed=[{string.Join(", ", failedActions)}] noSpace=[{string.Join(", ", noSpaceActions)}]",
        };
        var addon = gameGui.GetAddonByName<AtkUnitBase>(AddonName);
        if (addon != null && addon->RootNode != null)
        {
            var root = addon->RootNode;
            lines.Add($"addon drawn={GetDrawnAddon() != null} pos=({root->X}, {root->Y}) scale={root->ScaleX} size={root->Width}x{root->Height}");
            var node = GetDescriptionNode(addon);
            lines.Add(node == null
                ? "description node: なし"
                : $"description node: pos=({node->X}, {node->Y}) size={node->Width}x{node->Height} line={node->LineSpacing} visible={node->IsVisible()}");
        }

        var numbers = GetNumberArray();
        if (numbers != null && numbers->Size > UpdateFlagsField)
        {
            lines.Add($"numbers: sections=0x{numbers->IntArray[SectionsField]:X} update=0x{numbers->IntArray[UpdateFlagsField]:X}");
        }

        var array = GetStringArray();
        if (array != null && array->Size > DescriptionField)
        {
            lines.Add($"name: {new ReadOnlySeString(ReadString(array, NameField).ToArray()).ToMacroString()}");
            lines.Add($"description: {new ReadOnlySeString(ReadString(array, DescriptionField).ToArray()).ToMacroString()}");
        }

        return [.. lines, .. header.Describe()];
    }

    private static byte[] CreateMarker() =>

        // 中身のない色指定。画面には何も出ず、公式の説明文にも現れない。
        new SeStringBuilder().PushColorType(504).PopColorType().PushColorType(505).PopColorType().ToArray();

    private byte[] CreatePlaceholder(int lines)
    {
        // 空の行は高さに数えられないおそれがあるので、各行に全角の空白を置く。
        var builder = new SeStringBuilder();
        for (var i = 0; i < lines; i++)
        {
            if (i > 0)
            {
                builder.AppendNewLine();
            }

            builder.Append("\u3000");
        }

        return [.. marker, .. builder.ToArray()];
    }

    private void OnFrameworkUpdate(IFramework _)
    {
        try
        {
            if (framesSinceDraw < StalledFrames)
            {
                framesSinceDraw++;
            }

            isShiftHeld = keyState[VirtualKey.SHIFT];
            var suppressed = IsSuppressed;
            var completed = icons.CompletedCount;
            if (suppressed != wasSuppressed || completed != completedIcons || refreshRequested)
            {
                wasSuppressed = suppressed;
                completedIcons = completed;
                refreshRequested = false;
                if (suppressed)
                {
                    // Tooltip が隠れていると配置の処理が呼ばれないので、ここで戻す。
                    header.RestoreNow();
                }

                Refresh(forceOfficial: false);
            }
        }
        catch (Exception ex)
        {
            LogUpdateError(ex);
        }
    }

    private void OnPreRequestedUpdate(AddonEvent type, AddonArgs args)
    {
        if (isRefreshing)
        {
            return;
        }

        try
        {
            BeforeUpdate((AtkUnitBase*)args.Addon.Address, forceOfficial: false);
        }
        catch (Exception ex)
        {
            LogUpdateError(ex);
        }
    }

    private void OnPostRequestedUpdate(AddonEvent type, AddonArgs args)
    {
        if (isRefreshing)
        {
            return;
        }

        try
        {
            AfterUpdate((AtkUnitBase*)args.Addon.Address);
        }
        catch (Exception ex)
        {
            LogUpdateError(ex);
        }
    }

    private void OnFinalize(AddonEvent type, AddonArgs args)
    {
        noSpaceActions.Clear();
        update.OnAddonFinalized();
    }

    private void LogUpdateError(Exception ex)
    {
        if (!loggedUpdateError)
        {
            loggedUpdateError = true;
            log.Error(ex, "Tooltip の更新中に例外が発生しました。");
        }
    }

    /// <summary>ゲームの更新を待たずに、今の状態を画面へ反映する。</summary>
    /// <remarks>
    /// 文字列配列を書き換えて通知するだけでは、ゲームは文字も配置も作り直さない(<see cref="TooltipUpdate{T}"/>)。
    /// addon の更新処理を直接呼び、配列・画面・描画の状態を同時に切り替える。
    /// </remarks>
    private void Refresh(bool forceOfficial)
    {
        var addon = gameGui.GetAddonByName<AtkUnitBase>(AddonName);
        if (addon != null && (addon->RootNode == null || !addon->IsReady))
        {
            addon = null;
        }

        // addon がなくても、配列に残した置換文は戻す。
        isRefreshing = true;
        try
        {
            if (BeforeUpdate(addon, forceOfficial || addon == null))
            {
                try
                {
                    if (addon != null)
                    {
                        var stage = AtkStage.Instance();
                        addon->OnRequestedUpdate(stage->GetNumberArrayData(), stage->GetStringArrayData());
                    }
                }
                finally
                {
                    AfterUpdate(addon);
                }
            }
        }
        finally
        {
            isRefreshing = false;
        }
    }

    /// <returns>更新処理を呼ぶ必要があるか。</returns>
    private bool BeforeUpdate(AtkUnitBase* addon, bool forceOfficial)
    {
        framesWithoutSpace = 0;
        var strings = GetStringArray();
        var numbers = GetNumberArray();
        if (strings == null || numbers == null || strings->Size <= DescriptionField || numbers->Size <= UpdateFlagsField)
        {
            return false;
        }

        var node = addon == null ? null : GetDescriptionNode(addon);
        SimplifiedTooltip<View>? wanted = null;
        if (!forceOfficial && !IsSuppressed && node != null)
        {
            try
            {
                wanted = CreateView(strings, (TooltipSections)numbers->IntArray[SectionsField]) is { } view ? Simplify(view, node) : null;
            }
            catch (Exception ex)
            {
                // 公式の表示に戻す。
                LogUpdateError(ex);
            }
        }

        if (wanted == null && !update.IsModified)
        {
            return false;
        }

        var input = update.Before(
            ReadString(strings, DescriptionField), numbers->IntArray[SectionsField], numbers->IntArray[UpdateFlagsField], wanted);
        if (input.Description is { } text)
        {
            // SetValue は NUL 終端の文字列として複製する(managed = true)。直後にゲームが読むので、更新の通知は変えない。
            var state = strings->UpdateState;
            strings->SetValue(DescriptionField, [.. text, 0], readBeforeWrite: false, managed: true, suppressUpdates: true);
            strings->UpdateState = state;
        }

        numbers->IntArray[SectionsField] = input.Sections;
        numbers->IntArray[UpdateFlagsField] = input.UpdateFlags;
        return true;
    }

    private void AfterUpdate(AtkUnitBase* addon)
    {
        if (update.After() is { } official && GetNumberArray() is var numbers && numbers != null)
        {
            numbers->IntArray[SectionsField] = official.Sections;
            numbers->IntArray[UpdateFlagsField] = official.UpdateFlags;
        }

        if (addon != null)
        {
            header.Update(addon);
        }
    }

    private SimplifiedTooltip<View> Simplify(View view, AtkTextNode* node)
    {
        byte[]? placeholder = null;
        if (view.Combo is { } combo)
        {
            var lineHeight = node->LineSpacing > 0 ? node->LineSpacing : DefaultLineHeight;
            placeholder = CreatePlaceholder(Math.Max(1, (int)MathF.Ceiling(combo.Height / lineHeight)));
        }

        var cells = view.Combo == null ? string.Empty : string.Join(",", view.Combo.Cells);
        return new((view.ActionId, view.Area, cells), placeholder, view);
    }

    /// <summary>表示中のアクションの、表示する内容を決める。公式の Tooltip のままにするなら null。</summary>
    private View? CreateView(StringArrayData* array, TooltipSections sections)
    {
        var agent = AgentActionDetail.Instance();
        if (agent == null || agent->ActionKind != DetailKind.Action || agent->IsLovmActionDetail || !playerState.IsLoaded || clientState.IsPvPExcludingDen)
        {
            return null;
        }

        // 欄の位置が変わっても誤った場所を書き換えないよう、名前が一致したアクションだけを扱う。
        var name = new ReadOnlySeString(ReadString(array, NameField).ToArray()).ExtractText();
        var sheet = dataManager.GetExcelSheet<LuminaAction>(clientState.ClientLanguage);
        LuminaAction? found = null;
        foreach (var candidate in (ReadOnlySpan<uint>)[agent->AdjustedId, agent->ActionId, agent->OriginalId])
        {
            if (candidate != 0 && sheet.GetRowOrDefault(candidate) is { } row && row.Name.ExtractText() == name)
            {
                found = row;
                break;
            }
        }

        if (found is not { IsPvP: false } action || failedActions.Contains(action.RowId))
        {
            return null;
        }

        var level = playerState.EffectiveLevel;
        var area = configuration.ShowAreaIcon && !noSpaceActions.Contains(action.RowId) ? CreateArea(action, level) : null;
        var combo = configuration.ShowCombo && sections.HasFlag(TooltipSections.Description) ? combos.Resolve(action.RowId, id => CanUse(sheet.GetRowOrDefault(id), level)) : null;

        // アイコンを読み込み終わるまでは、説明文を隠さない。
        var layout = combo != null && combo.ActionIds.All(id => icons.Find(id) != null) ? ComboLayout.Create(combo) : null;
        return area == null && layout == null ? null : new View(action.RowId, agent->ActionId, agent->OriginalId, area, layout);
    }

    private AreaIcon? CreateArea(LuminaAction action, int level)
    {
        if (!data.Areas.TryGetValue(action.RowId, out var entry))
        {
            return null;
        }

        var raw = new RawActionData(
            action.RowId, action.CastType, action.Range, action.EffectRange, action.XAxisModifier,
            action.TargetArea, action.CanTargetSelf, action.CanTargetParty, action.CanTargetHostile, action.IsPvP);
        var effect = areas.Resolve(raw, level).Primary;
        return effect.Shape == entry.Shape ? AreaIcon.Create(effect, entry.TargetsAt(level)) : null;
    }

    private bool CanUse(LuminaAction? action, int level) =>
        action is { } row && row.ClassJobLevel <= level && (row.UnlockLink.RowId == 0 || unlockState.IsActionUnlocked(row));

    /// <summary>内容を決めたあとに、ゲーム側の対象が変わっていないか。</summary>
    private static bool IsShowing(View current)
    {
        var agent = AgentActionDetail.Instance();
        return agent != null && agent->ActionKind == DetailKind.Action && !agent->IsLovmActionDetail
            && agent->ActionId == current.AgentActionId && agent->OriginalId == current.AgentOriginalId;
    }

    private void DrawArea(View current, AtkUnitBase* addon)
    {
        if (current.Area is not { } area)
        {
            return;
        }

        if (header.Figure is not { } place)
        {
            // 置く場所がないまま続くなら、範囲アイコンをあきらめる。コンボもなければ公式の説明文に戻る。
            if (++framesWithoutSpace >= NoSpaceFrames)
            {
                noSpaceActions.Add(current.ActionId);
                refreshRequested = true;
            }

            return;
        }

        framesWithoutSpace = 0;
        var root = addon->RootNode;
        area.Paint(canvas, ToScreen(root, new(place.Left, place.Top)), MathF.Round(place.Size * root->ScaleX), root->Color.A / 255f);
    }

    private void DrawCombo(View current, AtkUnitBase* addon)
    {
        if (current.Combo is not { } combo)
        {
            return;
        }

        var node = GetDescriptionNode(addon);
        if (node == null)
        {
            throw new InvalidOperationException("説明文のノードがない");
        }

        // 説明文の欄の中央に置く。
        var position = new Vector2(MathF.Max(0, (node->Width - combo.Width) / 2), 0);
        var root = addon->RootNode;
        for (var parent = (AtkResNode*)node; parent != root; parent = parent->ParentNode)
        {
            if (parent == null || !parent->IsVisible())
            {
                return;
            }

            position = new(parent->X + (position.X * parent->ScaleX), parent->Y + (position.Y * parent->ScaleY));
        }

        var alpha = root->Color.A / 255f;
        var tint = ImGui.ColorConvertFloat4ToU32(new(1, 1, 1, alpha));
        combo.Paint(canvas, ToScreen(root, position), root->ScaleX, alpha, (cell, at, size) =>
        {
            var icon = icons.Find(cell.ActionId) ?? throw new InvalidOperationException($"アイコンがない: {cell.ActionId}");
            canvas.DrawList.AddImage(icon.Handle, at, at + new Vector2(size), Vector2.Zero, Vector2.One, tint);
        });
    }

    /// <summary>Tooltip の中の座標を画面の座標にする。ぼやけないよう、ピクセルの境界にそろえる。</summary>
    private static Vector2 ToScreen(AtkResNode* root, Vector2 position)
    {
        var origin = ImGuiHelpers.MainViewport.Pos;
        return new(MathF.Round(origin.X + root->X + (position.X * root->ScaleX)), MathF.Round(origin.Y + root->Y + (position.Y * root->ScaleY)));
    }

    private static AtkTextNode* GetDescriptionNode(AtkUnitBase* addon)
    {
        var node = addon->GetNodeById(DescriptionNodeId);
        return node != null && node->Type == NodeType.Text ? (AtkTextNode*)node : null;
    }

    /// <summary>ゲームが実際に描いている Tooltip。IsVisible は、設定で隠されていても真のままなので使わない。</summary>
    private AtkUnitBase* GetDrawnAddon()
    {
        var addon = gameGui.GetAddonByName<AtkUnitBase>(AddonName);
        if (addon == null || addon->RootNode == null || gameGui.GameUiHidden)
        {
            return null;
        }

        var manager = RaptureAtkUnitManager.Instance();
        var state = new TooltipDrawState(
            (byte)addon->VisibilityState, addon->VisibilityFlags, addon->Flags1A0, addon->Flags1A2,
            manager != null && manager->Flags.HasFlag(AtkUnitManagerFlags.UiHidden), addon->IgnoreUIDisplayMode);
        return state.IsDrawn && addon->RootNode->IsVisible() && addon->RootNode->Color.A > 0 ? addon : null;
    }

    private static StringArrayData* GetStringArray()
    {
        var stage = AtkStage.Instance();
        return stage == null ? null : stage->GetStringArrayData(StringArrayType.ActionDetail);
    }

    private static NumberArrayData* GetNumberArray()
    {
        var stage = AtkStage.Instance();
        return stage == null ? null : stage->GetNumberArrayData(NumberArrayType.ActionDetail);
    }

    private static ReadOnlySpan<byte> ReadString(StringArrayData* array, int index)
    {
        var ptr = ((byte**)array->StringArray)[index];
        return ptr == null ? [] : MemoryMarshal.CreateReadOnlySpanFromNullTerminated(ptr);
    }

    private sealed record View(uint ActionId, uint AgentActionId, uint AgentOriginalId, AreaIcon? Area, ComboLayout? Combo);
}
