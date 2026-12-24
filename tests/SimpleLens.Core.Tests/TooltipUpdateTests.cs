// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 kudryavka

using System.Text;
using SimpleLens.Core.Tests.Fixtures;
using SimpleLens.Core.Tooltip;

namespace SimpleLens.Core.Tests;

/// <summary>画面の文字・段・コンボの描画が、どの順番の操作でも食い違わないこと。</summary>
public class TooltipUpdateTests
{
    private static readonly string[] Operations =
        ["hoverA", "hoverB", "hoverC", "hoverD", "frame", "shift", "alRegister", "alLoaded", "alDispose", "alUnloaded", "slUnload", "slLoad"];

    [Fact]
    public void ReleasingShiftOnAnotherAction_DoesNotOverlapOfficialText()
    {
        // 報告された不具合: Shift を押したまま別の技へ移り、離すと、公式の説明文の上にコンボが重なる。
        var world = new World();
        world.Do("hoverA");
        Assert.Equal(("<M>", 0x20, "A"), world.Screen);
        world.Do("shift");
        Assert.Equal(("OFFICIAL-A", 0xE0, null), world.Screen);
        world.Do("hoverB");
        world.Do("frame");
        Assert.Equal(("OFFICIAL-B", 0xE0, null), world.Screen);
        world.Do("shift");
        Assert.Equal(("<M>", 0x20, "B"), world.Screen);
        world.Do("shift");
        Assert.Equal(("OFFICIAL-B", 0xE0, null), world.Screen);
    }

    [Fact]
    public void GameModel_IgnoresArrayChangesWithoutContentFlag()
    {
        // 上の不具合の原因。実際のゲームと同じく、配列だけを変えても画面は変わらない。
        var game = new Game();
        game.Hover("A");
        game.Tick();
        game.Description = Encoding.UTF8.GetBytes("changed");
        game.Tick();
        Assert.Equal("OFFICIAL-A", game.NodeText);
    }

    [Fact]
    public void AreaOnly_KeepsHeaderOnly_AndNeverTouchesDescription()
    {
        var world = new World();
        world.Do("hoverC");
        Assert.Equal((null, 0, "C"), world.Screen);
        Assert.Equal("OFFICIAL-C", world.ArrayText);
        world.Do("shift");
        Assert.Equal(("OFFICIAL-C", 0xE0, null), world.Screen);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Screen_IsConsistentAfterEveryOrderOfEvents(bool simpleLensFirst)
    {
        var count = 0;
        Explore([], 5);
        Assert.True(count > 20000);

        void Explore(List<string> sequence, int depth)
        {
            var world = new World { SimpleLensFirst = simpleLensFirst };
            foreach (var operation in sequence)
            {
                if (!world.Do(operation))
                {
                    return;
                }
            }

            count++;
            var problem = world.Check();
            Assert.True(problem == null, $"{problem}: {string.Join(", ", sequence)}");
            foreach (var operation in depth > 0 ? Operations : [])
            {
                Explore([.. sequence, operation], depth - 1);
            }
        }
    }

    [Fact]
    public void Before_AfterInterruptedUpdate_RestoresSections()
    {
        var update = new TooltipUpdate<string>();
        var wanted = new SimplifiedTooltip<string>("A", [9], "A");
        var first = update.Before([1], 0xE4, 0, wanted);
        Assert.Equal((0x24, 1), (first.Sections, first.UpdateFlags));

        // After が呼ばれないまま、次の更新が来た。
        update.Before([9], first.Sections, 0, null);
        Assert.Equal((0xE4, 0), update.After());
        Assert.Null(update.After());
        Assert.False(update.IsModified);
    }

    [Fact]
    public void Before_SameLook_DoesNotForceLayout()
    {
        var update = new TooltipUpdate<string>();
        update.Before([1], 0xE0, 3, new("A", [9], "A"));
        update.After();
        var next = update.Before([9], 0xE0, 2, new("A", [9], "A2"));
        Assert.Null(next.Description);
        Assert.Equal(2, next.UpdateFlags);
        update.After();
        Assert.Equal("A2", update.Shown);
    }

    /// <summary>ActionDetail の更新の模型。2026.11.25 の実行ファイルの逆アセンブルに基づく。</summary>
    private sealed class Game
    {
        private bool dirty;

        public string Action { get; private set; } = string.Empty;

        public byte[] Description { get; set; } = [];

        public int Sections { get; set; }

        public int UpdateFlags { get; set; }

        /// <summary>画面の説明文。段が隠れていれば null。</summary>
        public string? NodeText { get; private set; }

        public int NodeSections { get; private set; }

        public Action? Before { get; set; }

        public Action? After { get; set; }

        public void Hover(string action)
        {
            dirty |= action != Action;
            Action = action;
        }

        /// <summary>1フレーム。エージェントが印を下ろし、対象が変わっていれば内容を作り直して印を立てる。</summary>
        public void Tick()
        {
            UpdateFlags = 0;
            if (dirty)
            {
                dirty = false;
                Description = Encoding.UTF8.GetBytes($"OFFICIAL-{Action}");
                Sections = 0xE0;
                UpdateFlags = 1;
            }

            Before?.Invoke();
            Update();
            After?.Invoke();
        }

        public void Update()
        {
            if ((UpdateFlags & 1) != 0)
            {
                NodeSections = Sections;
                NodeText = (Sections & 0x20) != 0 ? Encoding.UTF8.GetString(Description) : null;
            }
        }
    }

    /// <summary>ゲームと2つのプラグイン。A と B はコンボ、C は範囲だけ、D は対象外の技。</summary>
    private sealed class World
    {
        private static readonly byte[] Placeholder = Encoding.UTF8.GetBytes("<M>");

        private readonly Game game = new();
        private ActionLensDescriptionPatcher actionLens = new();
        private bool registered;
        private bool loaded;
        private bool disposing;
        private TooltipUpdate<string> simpleLens = new();
        private bool simpleLensAlive = true;
        private bool blocked;
        private bool shift;
        private bool wasSuppressed;

        public World()
        {
            game.Before = () => CallListeners(simpleLensAlive ? BeforeSimpleLens : null);
            game.After = () =>
            {
                if (simpleLensAlive)
                {
                    AfterSimpleLens();
                }
            };
            Do("hoverD");
        }

        public bool SimpleLensFirst { get; init; } = true;

        public string ArrayText => Encoding.UTF8.GetString(game.Description);

        /// <summary>画面の説明文、表示中の段、コンボや範囲を描く対象。</summary>
        public (string? Text, int Sections, string? Drawn) Screen =>
            (game.NodeText, game.NodeSections, simpleLensAlive && !(blocked || shift) && simpleLens.Shown == game.Action ? simpleLens.Shown : null);

        /// <returns>起こりえない操作なら false。</returns>
        public bool Do(string operation)
        {
            switch (operation)
            {
                case "hoverA" or "hoverB" or "hoverC" or "hoverD":
                    game.Hover(operation[^1..]);
                    break;
                case "frame":
                    break;
                case "shift" when simpleLensAlive:
                    shift = !shift;
                    break;
                case "alRegister" when !registered && !disposing:
                    (actionLens, registered) = (new(), true);
                    break;
                case "alLoaded" when registered && !loaded:
                    (loaded, blocked) = (true, true);
                    break;
                case "alDispose" when loaded:
                    (registered, loaded, disposing) = (false, false, true);
                    game.Description = actionLens.Apply(game.Description, null) ?? game.Description;
                    break;
                case "alUnloaded" when disposing:
                    (disposing, blocked) = (false, false);
                    break;
                case "slUnload" when simpleLensAlive:
                    simpleLensAlive = false;
                    Refresh(official: true);
                    break;
                case "slLoad" when !simpleLensAlive:
                    (simpleLens, simpleLensAlive, shift, blocked, wasSuppressed) = (new(), true, false, loaded || disposing, true);
                    break;
                default:
                    return false;
            }

            // Framework.Update は、ゲームのその回の処理より先に呼ばれる。
            if (simpleLensAlive && wasSuppressed != (blocked || shift))
            {
                wasSuppressed = !wasSuppressed;
                Refresh(official: false);
            }

            game.Tick();
            return true;
        }

        public string? Check()
        {
            var (text, sections, drawn) = Screen;
            var official = $"OFFICIAL-{game.Action}";
            if (game.Sections != 0xE0)
            {
                return $"段の値が配列に残っている 0x{game.Sections:X}";
            }

            if (!ArrayText.Contains(official) && !ArrayText.Contains("<M>"))
            {
                return $"公式の説明文が失われた \"{ArrayText}\"";
            }

            if (registered || disposing)
            {
                // 切り替えの途中。停止を知るまでは簡易表示のままでよいが、停止したあとは残さない。
                return blocked && (drawn != null || sections != 0xE0 || ArrayText.Contains("<M>")) ? $"停止後も残っている {Screen}"
                    : loaded && ArrayText != official + Block ? $"補足が正しくない \"{ArrayText}\""
                    : null;
            }

            var expected = !simpleLensAlive || shift || game.Action == "D" ? (official, 0xE0, null)
                : game.Action == "C" ? ((string?)null, 0, (string?)"C")
                : ("<M>", 0x20, game.Action);

            // ActionLens は、終了時に配列だけを直す。画面の補足は、次に技が変わるまで残ることがある(ActionLens の既存の動作)。
            return Screen == expected || (Screen.Text == official + Block && drawn == null && ArrayText == official)
                ? null
                : $"{expected} のはずが {Screen}";
        }

        private string Block => $"[ActionLens {game.Action}]";

        private void Refresh(bool official)
        {
            if (BeforeSimpleLens(official))
            {
                CallListeners(null);
                game.Update();
                AfterSimpleLens();
            }
        }

        private void CallListeners(Action? beforeSimpleLens)
        {
            if (SimpleLensFirst)
            {
                beforeSimpleLens?.Invoke();
            }

            if (registered)
            {
                game.Description = actionLens.Apply(game.Description, Encoding.UTF8.GetBytes(Block)) ?? game.Description;
            }

            if (!SimpleLensFirst)
            {
                beforeSimpleLens?.Invoke();
            }
        }

        private void BeforeSimpleLens() => BeforeSimpleLens(official: false);

        private bool BeforeSimpleLens(bool official)
        {
            // Refresh は、対象が変わった直後で配列がまだ前の技のときにも呼ばれる。実装と同じく、名前が合わなければ公式にする。
            var matches = game.Sections != 0 && (ArrayText.Contains("<M>") || ArrayText.Contains($"OFFICIAL-{game.Action}"));
            var wanted = official || blocked || shift || !matches || game.Action == "D"
                ? null
                : new SimplifiedTooltip<string>(game.Action, game.Action == "C" ? null : Placeholder, game.Action);
            if (wanted == null && !simpleLens.IsModified)
            {
                return false;
            }

            var input = simpleLens.Before(game.Description, game.Sections, game.UpdateFlags, wanted);
            game.Description = input.Description ?? game.Description;
            (game.Sections, game.UpdateFlags) = (input.Sections, input.UpdateFlags);
            return true;
        }

        private void AfterSimpleLens()
        {
            if (simpleLens.After() is { } values)
            {
                (game.Sections, game.UpdateFlags) = values;
            }
        }
    }
}
