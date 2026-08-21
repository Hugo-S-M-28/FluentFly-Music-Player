using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using FluentFlyoutWPF.Contracts;

namespace FluentFlyoutWPF.Behaviors;

public static class AsyncArtworkBehavior
{
    #region Attached Dependency Properties & Accessors

    public static readonly DependencyProperty SourcePathProperty = DependencyProperty.RegisterAttached(
        "SourcePath",
        typeof(string),
        typeof(AsyncArtworkBehavior),
        new PropertyMetadata(null, OnLoadPropertyChanged));

    public static readonly DependencyProperty DecodeWidthProperty = DependencyProperty.RegisterAttached(
        "DecodeWidth",
        typeof(int),
        typeof(AsyncArtworkBehavior),
        new PropertyMetadata(0, OnLoadPropertyChanged));

    public static readonly DependencyProperty LoaderProperty = DependencyProperty.RegisterAttached(
        "Loader",
        typeof(IMediaArtworkService),
        typeof(AsyncArtworkBehavior),
        new PropertyMetadata(null, OnLoadPropertyChanged));

    private static readonly DependencyProperty StateProperty = DependencyProperty.RegisterAttached(
        "State",
        typeof(LoadState),
        typeof(AsyncArtworkBehavior));

    public static string? GetSourcePath(DependencyObject element) =>
        (string?)element.GetValue(SourcePathProperty);

    public static void SetSourcePath(DependencyObject element, string? value) =>
        element.SetValue(SourcePathProperty, value);

    public static int GetDecodeWidth(DependencyObject element) =>
        (int)element.GetValue(DecodeWidthProperty);

    public static void SetDecodeWidth(DependencyObject element, int value) =>
        element.SetValue(DecodeWidthProperty, value);

    public static IMediaArtworkService? GetLoader(DependencyObject element) =>
        (IMediaArtworkService?)element.GetValue(LoaderProperty);

    public static void SetLoader(DependencyObject element, IMediaArtworkService? value) =>
        element.SetValue(LoaderProperty, value);

    #endregion

    #region Behavior Attachment & Element Lifecycle

    private static void OnLoadPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not Image image)
        {
            return;
        }

        LoadState state = (LoadState?)image.GetValue(StateProperty) ?? new LoadState(image);
        if (image.GetValue(StateProperty) is null)
        {
            image.SetValue(StateProperty, state);
            image.Loaded += OnLoaded;
            image.Unloaded += OnUnloaded;
        }
        state.Restart();
    }

    private static void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is Image image && image.GetValue(StateProperty) is LoadState state)
        {
            state.Restart();
        }
    }

    private static void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (sender is Image image && image.GetValue(StateProperty) is LoadState state)
        {
            state.Cancel(clearImage: true);
        }
    }

    #endregion

    #region Nested LoadState Class

    private sealed class LoadState(Image image)
    {
        #region State Fields

        private readonly Image _image = image;
        private CancellationTokenSource? _cancellation;
        private int _generation;

        #endregion

        #region Loading Lifecycle & Cancellation

        public void Restart()
        {
            Cancel(clearImage: true);
            if (!_image.IsLoaded)
            {
                return;
            }

            string? path = GetSourcePath(_image);
            IMediaArtworkService? loader = GetLoader(_image);
            if (string.IsNullOrWhiteSpace(path) || loader is null)
            {
                return;
            }

            var cancellation = new CancellationTokenSource();
            _cancellation = cancellation;
            int generation = ++_generation;
            _ = LoadAsync(path, Math.Max(0, GetDecodeWidth(_image)), loader, generation, cancellation);
        }

        public void Cancel(bool clearImage)
        {
            CancellationTokenSource? cancellation = Interlocked.Exchange(ref _cancellation, null);
            cancellation?.Cancel();
            cancellation?.Dispose();
            _generation++;
            if (clearImage)
            {
                _image.Source = null;
            }
        }

        #endregion

        #region Asynchronous Artwork Retrieval & Image Binding

        private async Task LoadAsync(
            string path,
            int decodeWidth,
            IMediaArtworkService loader,
            int generation,
            CancellationTokenSource cancellation)
        {
            try
            {
                MediaArtworkResult result = await loader.LoadPathAsync(
                    path,
                    decodeWidth,
                    cancellation.Token).ConfigureAwait(true);
                if (!cancellation.IsCancellationRequested &&
                    generation == _generation &&
                    _image.IsLoaded)
                {
                    _image.Source = result.Image;
                }
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
            }
            catch (Exception)
            {
                if (generation == _generation)
                {
                    _image.Source = null;
                }
            }
            finally
            {
                if (ReferenceEquals(Interlocked.CompareExchange(ref _cancellation, null, cancellation), cancellation))
                {
                    cancellation.Dispose();
                }
            }
        }

        #endregion
    }

    #endregion
}
