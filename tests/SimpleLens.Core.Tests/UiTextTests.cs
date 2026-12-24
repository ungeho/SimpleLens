// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 kudryavka

using SimpleLens.Core.Localization;

namespace SimpleLens.Core.Tests;

public class UiTextTests
{
    [Fact]
    public void JapaneseClient_UsesJapanese() => Assert.Same(UiText.Japanese, UiText.For("Japanese"));

    [Theory]
    [InlineData("English")]
    [InlineData("German")]
    [InlineData("French")]
    [InlineData("4")] // 今の Dalamud にない言語
    public void OtherClients_FallBackToEnglish(string language) => Assert.Same(UiText.English, UiText.For(language));

    /// <summary>訳し忘れや、言語の取り違えがない。</summary>
    [Fact]
    public void EveryText_IsTranslated()
    {
        var properties = typeof(UiText).GetProperties().Where(p => p.PropertyType == typeof(string)).ToList();
        Assert.Equal(7, properties.Count);
        Assert.All(properties, p =>
        {
            Assert.Contains((string)p.GetValue(UiText.Japanese)!, c => c > 0x3000);
            var english = (string)p.GetValue(UiText.English)!;
            Assert.False(string.IsNullOrWhiteSpace(english));
            Assert.All(english, c => Assert.InRange(c, ' ', '~'));
        });
    }
}
