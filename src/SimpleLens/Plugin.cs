// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 kudryavka

using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using SimpleLens.Core.Areas;
using SimpleLens.Core.Data;
using SimpleLens.Core.Localization;
using SimpleLens.Tooltip;
using SimpleLens.Windows;

namespace SimpleLens;

public sealed class Plugin : IDalamudPlugin
{
    private const string CommandName = "/simplelens";

    private readonly IDalamudPluginInterface pluginInterface;
    private readonly ICommandManager commandManager;
    private readonly IFramework framework;
    private readonly IChatGui chatGui;
    private readonly IPluginLog log;
    private readonly Configuration configuration;
    private readonly UiText text;
    private readonly WindowSystem windowSystem = new("SimpleLens");
    private readonly ConfigWindow configWindow;
    private readonly ActionLensWatcher watcher;
    private readonly ActionIconCache icons;
    private readonly TooltipController tooltip;

    public Plugin(
        IDalamudPluginInterface pluginInterface, ICommandManager commandManager, IAddonLifecycle addonLifecycle, IDataManager dataManager,
        IClientState clientState, IPlayerState playerState, IUnlockState unlockState, IKeyState keyState, IFramework framework, IGameGui gameGui,
        IChatGui chatGui, ITextureProvider textures, IPluginLog log)
    {
        this.pluginInterface = pluginInterface;
        this.commandManager = commandManager;
        this.framework = framework;
        this.chatGui = chatGui;
        this.log = log;
        configuration = pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        text = UiText.For(clientState.ClientLanguage.ToString());

        var data = ActionDataSet.LoadEmbedded();
        var corrections = CorrectionSet.LoadEmbedded();
        foreach (var issue in corrections.Issues)
        {
            log.Warning($"範囲の補正データに問題があります: {issue}");
        }

        watcher = new ActionLensWatcher(pluginInterface, log);
        icons = new ActionIconCache(textures, dataManager, log, data.ComboActionIds);
        tooltip = new TooltipController(
            addonLifecycle, dataManager, clientState, playerState, unlockState, keyState, framework, gameGui, log, configuration, watcher.Gate, icons,
            data, new AreaResolver(corrections));
        configWindow = new ConfigWindow(configuration, text, () => watcher.Gate.IsRivalLoaded, OnConfigurationChanged);
        windowSystem.AddWindow(configWindow);
        commandManager.AddHandler(CommandName, new CommandInfo(OnCommand) { HelpMessage = text.CommandHelp });
        pluginInterface.UiBuilder.Draw += Draw;
        pluginInterface.UiBuilder.OpenConfigUi += configWindow.Toggle;
    }

    public void Dispose()
    {
        pluginInterface.UiBuilder.OpenConfigUi -= configWindow.Toggle;
        pluginInterface.UiBuilder.Draw -= Draw;
        commandManager.RemoveHandler(CommandName);
        windowSystem.RemoveAllWindows();

        // 説明文を戻してから、描画に使うものを片付ける。
        tooltip.Dispose();
        icons.Dispose();
        watcher.Dispose();
    }

    private void Draw()
    {
        windowSystem.Draw();
        tooltip.Draw();
    }

    private void OnConfigurationChanged()
    {
        pluginInterface.SavePluginConfig(configuration);
        tooltip.RequestRefresh();
    }

    private void OnCommand(string command, string arguments)
    {
        if (!arguments.Trim().Equals("dump", StringComparison.OrdinalIgnoreCase))
        {
            configWindow.Toggle();
            return;
        }

        _ = framework.RunOnFrameworkThread(() =>
        {
            foreach (var line in tooltip.Describe())
            {
                log.Information(line);
            }

            chatGui.Print(text.StateLogged);
        });
    }
}
