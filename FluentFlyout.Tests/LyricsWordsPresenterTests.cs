// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.Helpers.Lyrics;
using Xunit;

namespace FluentFlyout.Tests;

public class LyricsWordsPresenterTests
{
    [Fact]
    public void ResolveActiveWordIndex_ReturnsMinusOne_WhenLineIsNotActive()
    {
        var words = new List<LyricWord>
        {
            new() { Time = TimeSpan.FromSeconds(1), Text = "Hello" },
            new() { Time = TimeSpan.FromSeconds(2), Text = "World" }
        };

        int result = LyricsWordsPresenter.ResolveActiveWordIndex(words, TimeSpan.FromSeconds(1.5), isLineActive: false);

        Assert.Equal(-1, result);
    }

    [Fact]
    public void ResolveActiveWordIndex_ReturnsMinusOne_WhenWordsListIsNullOrEmpty()
    {
        Assert.Equal(-1, LyricsWordsPresenter.ResolveActiveWordIndex(null, TimeSpan.FromSeconds(5), isLineActive: true));
        Assert.Equal(-1, LyricsWordsPresenter.ResolveActiveWordIndex(new List<LyricWord>(), TimeSpan.FromSeconds(5), isLineActive: true));
    }

    [Fact]
    public void ResolveActiveWordIndex_ReturnsMinusOne_WhenPositionIsBeforeFirstWord()
    {
        var words = new List<LyricWord>
        {
            new() { Time = TimeSpan.FromSeconds(3), Text = "First" },
            new() { Time = TimeSpan.FromSeconds(5), Text = "Second" }
        };

        int result = LyricsWordsPresenter.ResolveActiveWordIndex(words, TimeSpan.FromSeconds(2.9), isLineActive: true);

        Assert.Equal(-1, result);
    }

    [Fact]
    public void ResolveActiveWordIndex_ReturnsCorrectIndex_AtExactAndBetweenTimestamps()
    {
        var words = new List<LyricWord>
        {
            new() { Time = TimeSpan.FromSeconds(1), Text = "One" },
            new() { Time = TimeSpan.FromSeconds(3), Text = "Two" },
            new() { Time = TimeSpan.FromSeconds(5), Text = "Three" },
            new() { Time = TimeSpan.FromSeconds(7), Text = "Four" }
        };

        Assert.Equal(0, LyricsWordsPresenter.ResolveActiveWordIndex(words, TimeSpan.FromSeconds(1.0), isLineActive: true));
        Assert.Equal(0, LyricsWordsPresenter.ResolveActiveWordIndex(words, TimeSpan.FromSeconds(2.5), isLineActive: true));
        Assert.Equal(1, LyricsWordsPresenter.ResolveActiveWordIndex(words, TimeSpan.FromSeconds(3.0), isLineActive: true));
        Assert.Equal(1, LyricsWordsPresenter.ResolveActiveWordIndex(words, TimeSpan.FromSeconds(4.9), isLineActive: true));
        Assert.Equal(2, LyricsWordsPresenter.ResolveActiveWordIndex(words, TimeSpan.FromSeconds(5.0), isLineActive: true));
        Assert.Equal(3, LyricsWordsPresenter.ResolveActiveWordIndex(words, TimeSpan.FromSeconds(7.0), isLineActive: true));
        Assert.Equal(3, LyricsWordsPresenter.ResolveActiveWordIndex(words, TimeSpan.FromSeconds(12.0), isLineActive: true));
    }

    [Fact]
    public void ResolveActiveWordIndex_SingleWordList_HandlesBoundaries()
    {
        var words = new List<LyricWord>
        {
            new() { Time = TimeSpan.FromSeconds(4), Text = "Single" }
        };

        Assert.Equal(-1, LyricsWordsPresenter.ResolveActiveWordIndex(words, TimeSpan.FromSeconds(3.99), isLineActive: true));
        Assert.Equal(0, LyricsWordsPresenter.ResolveActiveWordIndex(words, TimeSpan.FromSeconds(4.0), isLineActive: true));
        Assert.Equal(0, LyricsWordsPresenter.ResolveActiveWordIndex(words, TimeSpan.FromSeconds(10.0), isLineActive: true));
    }
}
