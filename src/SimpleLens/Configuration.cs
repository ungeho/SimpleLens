// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 kudryavka

using Dalamud.Configuration;

namespace SimpleLens;

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    public bool Enabled { get; set; } = true;

    public bool ShowAreaIcon { get; set; } = true;

    public bool ShowCombo { get; set; } = true;
}
