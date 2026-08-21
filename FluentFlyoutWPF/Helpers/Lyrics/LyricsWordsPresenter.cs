// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Services;

namespace FluentFlyoutWPF.Helpers.Lyrics;

/// <summary>
/// High-performance presenter for synchronized word-by-word lyrics.
/// Performs O(log N) temporal lookup for the active word and only animates
/// the two affected visual elements (previous and new word) on transition,
/// avoiding per-word MultiBindings and per-frame storyboard allocations.
/// </summary>
public class LyricsWordsPresenter : Panel
{
    #region Dependency Properties & Visual Styling Accessors

    private static readonly CubicEase OutEase = new() { EasingMode = EasingMode.EaseOut };

    public static readonly DependencyProperty WordsProperty = DependencyProperty.Register(
        nameof(Words),
        typeof(IList<LyricWord>),
        typeof(LyricsWordsPresenter),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure, OnWordsChanged));

    public static readonly DependencyProperty CurrentPositionProperty = DependencyProperty.Register(
        nameof(CurrentPosition),
        typeof(TimeSpan),
        typeof(LyricsWordsPresenter),
        new PropertyMetadata(TimeSpan.Zero, OnPlaybackStateChanged));

    public static readonly DependencyProperty IsLineActiveProperty = DependencyProperty.Register(
        nameof(IsLineActive),
        typeof(bool),
        typeof(LyricsWordsPresenter),
        new PropertyMetadata(false, OnPlaybackStateChanged));

    public static readonly DependencyProperty FontSizeProperty = DependencyProperty.Register(
        nameof(FontSize),
        typeof(double),
        typeof(LyricsWordsPresenter),
        new FrameworkPropertyMetadata(36.0, FrameworkPropertyMetadataOptions.AffectsMeasure, OnTextStyleChanged));

    public static readonly DependencyProperty FontWeightProperty = DependencyProperty.Register(
        nameof(FontWeight),
        typeof(FontWeight),
        typeof(LyricsWordsPresenter),
        new FrameworkPropertyMetadata(FontWeights.Bold, FrameworkPropertyMetadataOptions.AffectsMeasure, OnTextStyleChanged));

    public static readonly DependencyProperty ForegroundProperty = DependencyProperty.Register(
        nameof(Foreground),
        typeof(Brush),
        typeof(LyricsWordsPresenter),
        new PropertyMetadata(null, OnForegroundChanged));

    public static readonly DependencyProperty InactiveOpacityProperty = DependencyProperty.Register(
        nameof(InactiveOpacity),
        typeof(double),
        typeof(LyricsWordsPresenter),
        new PropertyMetadata(0.38, OnAppearanceChanged));

    public static readonly DependencyProperty ActiveOpacityProperty = DependencyProperty.Register(
        nameof(ActiveOpacity),
        typeof(double),
        typeof(LyricsWordsPresenter),
        new PropertyMetadata(1.0, OnAppearanceChanged));

    public static readonly DependencyProperty WordMarginProperty = DependencyProperty.Register(
        nameof(WordMargin),
        typeof(Thickness),
        typeof(LyricsWordsPresenter),
        new FrameworkPropertyMetadata(new Thickness(4, 0, 4, 0), FrameworkPropertyMetadataOptions.AffectsMeasure, OnTextStyleChanged));

    public IList<LyricWord>? Words
    {
        get => (IList<LyricWord>?)GetValue(WordsProperty);
        set => SetValue(WordsProperty, value);
    }

    public TimeSpan CurrentPosition
    {
        get => (TimeSpan)GetValue(CurrentPositionProperty);
        set => SetValue(CurrentPositionProperty, value);
    }

    public bool IsLineActive
    {
        get => (bool)GetValue(IsLineActiveProperty);
        set => SetValue(IsLineActiveProperty, value);
    }

    public double FontSize
    {
        get => (double)GetValue(FontSizeProperty);
        set => SetValue(FontSizeProperty, value);
    }

    public FontWeight FontWeight
    {
        get => (FontWeight)GetValue(FontWeightProperty);
        set => SetValue(FontWeightProperty, value);
    }

    public Brush? Foreground
    {
        get => (Brush?)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    public double InactiveOpacity
    {
        get => (double)GetValue(InactiveOpacityProperty);
        set => SetValue(InactiveOpacityProperty, value);
    }

    public double ActiveOpacity
    {
        get => (double)GetValue(ActiveOpacityProperty);
        set => SetValue(ActiveOpacityProperty, value);
    }

    public Thickness WordMargin
    {
        get => (Thickness)GetValue(WordMarginProperty);
        set => SetValue(WordMarginProperty, value);
    }

    private int _activeWordIndex = -1;

    #endregion

    #region Visual Tree Rebuilding & Child Element Synchronization

    private static void OnWordsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is LyricsWordsPresenter presenter)
        {
            presenter.RebuildChildren();
        }
    }

    private static void OnPlaybackStateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is LyricsWordsPresenter presenter)
        {
            presenter.UpdateActiveWord(animate: true);
        }
    }

    private static void OnTextStyleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is LyricsWordsPresenter presenter)
        {
            presenter.UpdateChildStyles();
        }
    }

    private static void OnForegroundChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is LyricsWordsPresenter presenter)
        {
            presenter.UpdateChildForeground();
        }
    }

    private static void OnAppearanceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is LyricsWordsPresenter presenter)
        {
            presenter.UpdateActiveWord(animate: false);
        }
    }

    private void RebuildChildren()
    {
        InternalChildren.Clear();
        _activeWordIndex = -1;

        var words = Words;
        if (words == null || words.Count == 0)
        {
            return;
        }

        var fg = Foreground;
        var fs = FontSize;
        var fw = FontWeight;
        var margin = WordMargin;
        var inactiveOpacity = InactiveOpacity;

        for (int i = 0; i < words.Count; i++)
        {
            var word = words[i];
            var tb = new TextBlock
            {
                Text = word.Text,
                FontSize = fs,
                FontWeight = fw,
                Margin = margin,
                Opacity = inactiveOpacity,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new ScaleTransform(1.0, 1.0),
                DataContext = word
            };

            if (fg != null)
            {
                tb.Foreground = fg;
            }

            InternalChildren.Add(tb);
        }

        UpdateActiveWord(animate: false);
    }

    private void UpdateChildStyles()
    {
        var fs = FontSize;
        var fw = FontWeight;
        var margin = WordMargin;

        foreach (UIElement child in InternalChildren)
        {
            if (child is TextBlock tb)
            {
                tb.FontSize = fs;
                tb.FontWeight = fw;
                tb.Margin = margin;
            }
        }
    }

    private void UpdateChildForeground()
    {
        var fg = Foreground;
        foreach (UIElement child in InternalChildren)
        {
            if (child is TextBlock tb)
            {
                if (fg != null)
                {
                    tb.Foreground = fg;
                }
                else
                {
                    tb.ClearValue(TextBlock.ForegroundProperty);
                }
            }
        }
    }

    #endregion

    #region Fast Binary Temporal Word Lookup Engine

    public static int ResolveActiveWordIndex(IList<LyricWord>? words, TimeSpan currentPosition, bool isLineActive)
    {
        if (!isLineActive || words == null || words.Count == 0)
        {
            return -1;
        }

        // Fast temporal lookup: find highest index where words[i].Time <= currentPosition
        int low = 0;
        int high = words.Count - 1;
        int best = -1;

        while (low <= high)
        {
            int mid = low + ((high - low) >> 1);
            if (words[mid].Time <= currentPosition)
            {
                best = mid;
                low = mid + 1;
            }
            else
            {
                high = mid - 1;
            }
        }

        return best;
    }

    #endregion

    #region Word Transition & Scale Animation Engine

    private void UpdateActiveWord(bool animate)
    {
        var words = Words;
        int targetIndex = ResolveActiveWordIndex(words, CurrentPosition, IsLineActive);

        if (targetIndex == _activeWordIndex)
        {
            return; // Zero work if active word has not changed
        }

        int previousIndex = _activeWordIndex;
        _activeWordIndex = targetIndex;

        // Transition previous word back to inactive
        if (previousIndex >= 0 && previousIndex < InternalChildren.Count)
        {
            var prevElement = InternalChildren[previousIndex];
            AnimateWordState(prevElement, InactiveOpacity, 1.0, isPop: false, animate, durationSeconds: 0.25);
        }

        // Transition target word to active
        if (targetIndex >= 0 && targetIndex < InternalChildren.Count)
        {
            var targetElement = InternalChildren[targetIndex];
            AnimateWordState(targetElement, ActiveOpacity, 1.12, isPop: true, animate, durationSeconds: 0.18);
        }
    }

    private static void AnimateWordState(
        UIElement element,
        double targetOpacity,
        double targetScale,
        bool isPop,
        bool animate,
        double durationSeconds)
    {
        if (!animate)
        {
            element.BeginAnimation(OpacityProperty, null);
            element.Opacity = targetOpacity;
            if (element.RenderTransform is ScaleTransform st)
            {
                st.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                st.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                st.ScaleX = 1.0;
                st.ScaleY = 1.0;
            }
            return;
        }

        // Opacity animation
        var opacityAnim = new DoubleAnimation
        {
            To = targetOpacity,
            Duration = TimeSpan.FromSeconds(durationSeconds),
            EasingFunction = OutEase
        };
        AnimationHelper.ApplyDesiredFrameRate(opacityAnim);
        element.BeginAnimation(OpacityProperty, opacityAnim);

        // Scale animation
        if (element.RenderTransform is ScaleTransform scaleTransform)
        {
            if (isPop)
            {
                var scaleAnim = new DoubleAnimation
                {
                    To = targetScale,
                    Duration = TimeSpan.FromSeconds(0.12),
                    AutoReverse = true,
                    EasingFunction = OutEase
                };
                AnimationHelper.ApplyDesiredFrameRate(scaleAnim);
                scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, scaleAnim);
                scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, scaleAnim);
            }
            else
            {
                var scaleAnim = new DoubleAnimation
                {
                    To = 1.0,
                    Duration = TimeSpan.FromSeconds(durationSeconds),
                    EasingFunction = OutEase
                };
                AnimationHelper.ApplyDesiredFrameRate(scaleAnim);
                scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, scaleAnim);
                scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, scaleAnim);
            }
        }
    }

    #endregion

    #region Centered Flow Wrap Layout Lifecycle (Measure & Arrange)

    protected override Size MeasureOverride(Size availableSize)
    {
        double currentLineWidth = 0;
        double currentLineHeight = 0;
        double maxLineWidth = 0;
        double totalHeight = 0;

        for (int i = 0; i < InternalChildren.Count; i++)
        {
            UIElement child = InternalChildren[i];
            child.Measure(availableSize);
            Size childSize = child.DesiredSize;

            if (currentLineWidth + childSize.Width > availableSize.Width && currentLineWidth > 0)
            {
                maxLineWidth = Math.Max(maxLineWidth, currentLineWidth);
                totalHeight += currentLineHeight;
                currentLineWidth = childSize.Width;
                currentLineHeight = childSize.Height;
            }
            else
            {
                currentLineWidth += childSize.Width;
                currentLineHeight = Math.Max(currentLineHeight, childSize.Height);
            }
        }

        maxLineWidth = Math.Max(maxLineWidth, currentLineWidth);
        totalHeight += currentLineHeight;

        double finalWidth = double.IsPositiveInfinity(availableSize.Width) ? maxLineWidth : Math.Min(maxLineWidth, availableSize.Width);
        double finalHeight = double.IsPositiveInfinity(availableSize.Height) ? totalHeight : Math.Min(totalHeight, availableSize.Height);

        return new Size(finalWidth, finalHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        int count = InternalChildren.Count;
        if (count == 0) return finalSize;

        int lineStartIndex = 0;
        double currentLineWidth = 0;
        double currentLineHeight = 0;
        double currentY = 0;

        for (int i = 0; i < count; i++)
        {
            UIElement child = InternalChildren[i];
            Size childSize = child.DesiredSize;

            if (currentLineWidth + childSize.Width > finalSize.Width && currentLineWidth > 0)
            {
                ArrangeLine(lineStartIndex, i - 1, finalSize.Width, currentLineWidth, currentY, currentLineHeight);
                currentY += currentLineHeight;
                lineStartIndex = i;
                currentLineWidth = childSize.Width;
                currentLineHeight = childSize.Height;
            }
            else
            {
                currentLineWidth += childSize.Width;
                currentLineHeight = Math.Max(currentLineHeight, childSize.Height);
            }
        }

        if (lineStartIndex < count)
        {
            ArrangeLine(lineStartIndex, count - 1, finalSize.Width, currentLineWidth, currentY, currentLineHeight);
        }

        return finalSize;
    }

    private void ArrangeLine(
        int startIndex,
        int endIndex,
        double availableWidth,
        double lineWidth,
        double lineY,
        double lineHeight)
    {
        double startX = Math.Max(0, (availableWidth - lineWidth) / 2.0);

        for (int i = startIndex; i <= endIndex; i++)
        {
            UIElement child = InternalChildren[i];
            Size childSize = child.DesiredSize;
            double childY = lineY + ((lineHeight - childSize.Height) / 2.0);

            child.Arrange(new Rect(startX, childY, childSize.Width, childSize.Height));
            startX += childSize.Width;
        }
    }

    #endregion
}
