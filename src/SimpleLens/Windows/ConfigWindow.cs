// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 kudryavka

using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using SimpleLens.Core.Localization;

namespace SimpleLens.Windows;

internal sealed class ConfigWindow : Window
{
    private readonly Configuration configuration;
    private readonly UiText text;
    private readonly Func<bool> isRivalLoaded;
    private readonly System.Action onChanged;

    public ConfigWindow(Configuration configuration, UiText text, Func<bool> isRivalLoaded, System.Action onChanged)
        : base("SimpleLens", ImGuiWindowFlags.AlwaysAutoResize)
    {
        this.configuration = configuration;
        this.text = text;
        this.isRivalLoaded = isRivalLoaded;
        this.onChanged = onChanged;
    }

    public override void Draw()
    {
        if (isRivalLoaded())
        {
            ImGui.TextUnformatted(text.RivalLoaded);
            ImGui.Separator();
        }

        var enabled = configuration.Enabled;
        var area = configuration.ShowAreaIcon;
        var combo = configuration.ShowCombo;
        var changed = ImGui.Checkbox(text.Enabled, ref enabled);
        ImGui.BeginDisabled(!enabled);
        changed |= ImGui.Checkbox(text.AreaIcon, ref area);
        changed |= ImGui.Checkbox(text.Combo, ref combo);
        ImGui.EndDisabled();

        // 補足だと分かるよう少し抑えつつ、無効な文字の色より明るくする。
        var colors = ImGui.GetStyle().Colors;
        ImGui.TextColored(Vector4.Lerp(colors[(int)ImGuiCol.TextDisabled], colors[(int)ImGuiCol.Text], 0.6f), text.ShiftHint);
        if (changed)
        {
            (configuration.Enabled, configuration.ShowAreaIcon, configuration.ShowCombo) = (enabled, area, combo);
            onChanged();
        }
    }
}
