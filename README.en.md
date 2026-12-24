<p align="center"><img src="images/icon.png" width="160" alt="SimpleLens icon"></p>

# SimpleLens

[日本語](README.md) | English

A [Dalamud](https://github.com/goatcorp/Dalamud) plugin for FINAL FANTASY XIV. It replaces the long description in action tooltips with **icons that show the shape of an area attack, roughly how many enemies it is for, and the order of a combo**. It is for players who want to see at a glance which action to use, in what order, and on how many enemies.

It does not automate anything, and it does not show enemy attack areas or telegraphs.

![Sample of the display](docs/images/sample.png)

> This sample was drawn with the plugin's own drawing code. In game, action icons appear in place of the numbered squares.

## Features

### Area shape and suggested number of targets

For area attacks, the top right of the tooltip shows the shape: circle, cone, line and so on. Red dots are enemies and the green dot is you. The number of red dots suggests how many enemies it takes to start using the action.

| Red dots | Suggestion |
|---|---|
| 1 | Used normally even against a single enemy |
| 2 | From 2 enemies |
| 3 | From about 3 enemies (for groups) |
| 4 | From 4 enemies (at 3, it does not reach the single-target option) |
| None | Hard to give a number |

> [!IMPORTANT]
> The number of targets is **a simple guideline, not the result of strict optimization**. It is based on the potencies in the descriptions and does not change with buffs or other circumstances. Only eight actions, such as the Warrior's Decimate (Lv. 94 and above), show four dots, and they switch between three and four with your current level, including level sync. Actions whose number depends on conditions stay at three, even if they sometimes need four or more enemies. The size of the shape and the angle of a cone do not represent actual dimensions.

### Combo order

Combos with a fixed order are shown with icons and arrows. The action you are looking at has a gold frame.

- Combos of up to 3 steps are shown in full. Longer ones show the previous, current and next steps.
- When the next step branches, the options are stacked vertically.
- The display follows level sync and what you have learned. Actions you cannot use are left out.
- Actions without a fixed order, or that become available by chance or under a condition, are not shown as combos.

### Hold Shift for the official tooltip

**While you hold Shift, the official tooltip comes back.** Use it to check what is left out, such as additional effects and requirements. Actions that are neither area attacks nor part of a fixed combo always keep the official tooltip.

### No conflict with ActionLens

[ActionLens](https://github.com/ungeho/ActionLens) uses the same tooltip. **While ActionLens is enabled, SimpleLens stops its own display automatically**, and it resumes when ActionLens is disabled. You can keep both installed.

| | SimpleLens | ActionLens |
|---|---|---|
| For | Checking how to use an action quickly | Studying potency and area in detail |
| Description | Replaced with icons | Kept, with analysis added |

## Installation

Custom plugin repository URL:

```
https://raw.githubusercontent.com/ungeho/MyDalamudPlugins/master/pluginmaster.json
```

1. Start the game with [XIVLauncher](https://goatcorp.github.io/) and type `/xlsettings` in chat.
2. Open the Experimental tab, paste the URL above under Custom Plugin Repositories, press "+" and save. Skip this if you already added it, for example for ActionLens.
3. Open `/xlplugins`, search for "SimpleLens" and install it.
4. Hover over an action.

Updates appear in `/xlplugins`. Disabling or removing the plugin restores the official tooltip.

## Settings

Type `/simplelens` to open the settings. The language follows your game client: Japanese on the Japanese client, and English on all others.

| Option | Meaning |
|---|---|
| Use the simplified display | Turns everything on or off |
| Area icon | Shape and suggested number of targets |
| Combo order | The order of a combo |

`/simplelens dump` writes the display state to the log (`/xllog`) for bug reports. Log messages are in Japanese.

## Coverage and limitations

- 292 area attacks, and 163 combo actions across 15 jobs. Full lists (in Japanese): [area attacks](docs/範囲攻撃の対象一覧.md), [combos](docs/コンボの対象一覧.md).
- Blue Mage and PvP actions are not supported.
- The simplified display also hides additional effects, requirements, the level an action is learned at, and which jobs can use it. Hold Shift to see them.
- Only representative actions have been checked in game, on the Japanese client. Other client languages (including the English settings window), some UI scales and combinations with other plugins that change tooltips have not been tested.
- Right after a game update, data may be outdated or the plugin may not work. This version targets game version 2026.11.25.0000.0000 and Dalamud API 15.

## Reporting problems

Please use [Issues](https://github.com/ungeho/SimpleLens/issues), in Japanese or English, and include the following. Do not report problems to the Dalamud or XIVLauncher developers.

- The SimpleLens version (shown in `/xlplugins`), your job and level, and the action name
- What you expected and what you saw

Before attaching images or logs, check that they do not show character names or chat.

## Development

You need the .NET 10 SDK and Dalamud (API 15) as installed by XIVLauncher. The tests alone need neither the game nor Dalamud.

```powershell
dotnet build SimpleLens.slnx
dotnet test tests/SimpleLens.Core.Tests
```

The documents in [docs](docs) are in Japanese. Distribution data is managed in [MyDalamudPlugins](https://github.com/ungeho/MyDalamudPlugins).

## License

Copyright (C) 2026 kudryavka

You may redistribute and modify SimpleLens under the terms of the [GNU Affero General Public License](LICENSE), version 3 or (at your option) any later version. It is distributed in the hope that it will be useful, but **without any warranty**. Third-party software and references are listed in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) (in Japanese).

The license covers the code, documents, images and original classification data of SimpleLens. Rights to information that comes from the game, such as action names and numbers, belong to SQUARE ENIX CO., LTD. Official descriptions and in-game images are not included in the repository or the package.

FINAL FANTASY XIV is a registered trademark of SQUARE ENIX CO., LTD. SimpleLens is an unofficial plugin and is not affiliated with the company.
