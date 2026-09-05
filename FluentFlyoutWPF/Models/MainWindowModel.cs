namespace FluentFlyoutWPF.Models;

#region MainWindow Layout Model

/// <summary>
/// Modelo principal para el cálculo del layout de la ventana del flyout.
/// Contiene las dimensiones base, constantes de altura y métodos de cálculo.
/// </summary>
public sealed record MainWindowModel(
    string WindowTitle = "FluentFlyout",
    double CompactBaseHeight = 64,
    double NormalBaseHeight = 112,
    double MaxExtraTitleHeightCompact = 18,
    double MaxExtraTitleHeightNormal = 36)
{
    #region Window Height

    /// <summary>
    /// Calcula la altura deseada de la ventana según el modo (compacto/normal),
    /// la altura extra (seekbar) y el alto real del título.
    /// </summary>
    public double CalculateDesiredHeight(
        bool isCompact,
        int extraHeight,
        double actualTitleHeight,
        double singleLineTitleHeight = 18)
    {
        double additionalTitleHeight =
            Math.Max(
                0,
                actualTitleHeight - singleLineTitleHeight);

        if (isCompact)
        {
            return CompactBaseHeight +
                   extraHeight +
                   Math.Min(
                       MaxExtraTitleHeightCompact,
                       Math.Ceiling(additionalTitleHeight));
        }

        return NormalBaseHeight +
               extraHeight +
               Math.Min(
                   MaxExtraTitleHeightNormal,
                   Math.Ceiling(additionalTitleHeight));
    }

    #endregion

    #region Control Width

    /// <summary>
    /// Calcula el ancho del cuerpo (área de información y controles) en modo normal.
    /// </summary>
    public static int CalculateNormalBodyWidth(
        bool showRepeat,
        bool showShuffle,
        bool showPlayerInfo)
    {
        int controlsWidth = 126;

        if (showRepeat)
        {
            controlsWidth += 40;
        }

        if (showShuffle)
        {
            controlsWidth += 40;
        }

        if (showPlayerInfo)
        {
            controlsWidth += 72;
        }

        return Math.Max(
            248,
            Math.Max(180, controlsWidth));
    }

    #endregion

    #region Seekbar Interaction

    /// <summary>
    /// Calcula el valor objetivo del seekbar a partir de la posición del puntero.
    /// </summary>
    public static double CalculateSeekTarget(
        double pointerX,
        double sliderWidth,
        double thumbWidth,
        double maximum)
    {
        if (!double.IsFinite(pointerX) ||
            !double.IsFinite(sliderWidth) ||
            !double.IsFinite(thumbWidth) ||
            !double.IsFinite(maximum) ||
            sliderWidth <= thumbWidth ||
            maximum <= 0)
        {
            return 0;
        }

        double ratio =
            (pointerX - (thumbWidth / 2)) /
            (sliderWidth - thumbWidth);

        return Math.Clamp(
            ratio,
            0,
            1) * maximum;
    }

    #endregion

    #region Complete Layout State

    /// <summary>
    /// Calcula el estado completo del layout en una sola pasada.
    /// Todos los valores que cambian entre layouts compacto y normal
    /// se derivan de <see cref="FlyoutLayoutOptions"/>.
    /// </summary>
    public MainWindowLayoutState CalculateLayoutState(
        bool isCompact,
        bool repeatEnabled,
        bool shuffleEnabled,
        bool playerInfoEnabled,
        bool centerTitleArtist,
        bool seekbarEnabled,
        bool mediaSessionSupportsSeekbar,
        bool isInternalPlayerActive,
        bool alwaysDisplay = false,
        double actualTitleHeight = 18)
    {
        FlyoutLayoutOptions options =
            FlyoutLayoutOptions.For(
                isCompact,
                repeatEnabled,
                shuffleEnabled,
                playerInfoEnabled,
                centerTitleArtist);

        int compactWindowWidth =
            48 + 12 + 156 + 140 + 36;

        int compactBodyWidth =
            compactWindowWidth - 96;

        int normalBodyWidth =
            CalculateNormalBodyWidth(
                options.ShowRepeatButton,
                options.ShowShuffleButton,
                options.ShowPlayerName);

        bool isSeekbarVisible =
            seekbarEnabled &&
            (isInternalPlayerActive || mediaSessionSupportsSeekbar);

        int extraHeight =
            isSeekbarVisible
                ? 36
                : 0;

        double windowHeight =
            CalculateDesiredHeight(
                isCompact,
                extraHeight,
                actualTitleHeight);

        int closeButtonAllowance =
            alwaysDisplay && !isCompact
                ? 28
                : 0;

        double windowWidth =
            isCompact
                ? compactWindowWidth
                : normalBodyWidth + 126;

        double songInfoMaxWidth =
            isCompact
                ? 152
                : Math.Max(
                    160,
                    normalBodyWidth -
                    12 -
                    closeButtonAllowance);

        return new MainWindowLayoutState(
            IsCompact: isCompact,
            CenterTitleArtist: centerTitleArtist,
            WindowWidth: windowWidth,
            BodyWidth: isCompact
                ? compactBodyWidth
                : normalBodyWidth,
            WindowHeight: windowHeight,
            SongInfoMaxWidth: songInfoMaxWidth,
            ExtraHeight: extraHeight,
            IsSeekbarVisible: isSeekbarVisible,
            AlwaysDisplay: alwaysDisplay,
            Options: options);
    }

    #endregion
}

#endregion


#region MainWindow Layout State

/// <summary>
/// Valores de layout agregados para la ventana principal del flyout.
/// Proporciona valores calculados y propiedades de presentación listas para la vista.
/// </summary>
public sealed record MainWindowLayoutState(
    bool IsCompact,
    bool CenterTitleArtist,
    double WindowWidth,
    double BodyWidth,
    double WindowHeight,
    double SongInfoMaxWidth,
    int ExtraHeight,
    bool IsSeekbarVisible,
    bool AlwaysDisplay,
    FlyoutLayoutOptions Options)
{
    #region Close Button Visibility

    /// <summary>
    /// Botón de cierre visible en la esquina superior derecha (solo modo normal y siempre visible).
    /// </summary>
    public bool IsPrimaryCloseVisible =>
        AlwaysDisplay && !IsCompact;

    /// <summary>
    /// Botón de cierre compacto visible (solo modo compacto y siempre visible).
    /// </summary>
    public bool IsCompactCloseVisible =>
        AlwaysDisplay && IsCompact;

    #endregion

    #region Panel Margins

    /// <summary>
    /// Margen exterior del panel principal.
    /// </summary>
    public System.Windows.Thickness OuterPanelMargin =>
        new(
            Options.OuterPanelMargin.Left,
            Options.OuterPanelMargin.Top,
            Options.OuterPanelMargin.Right,
            Options.OuterPanelMargin.Bottom);

    /// <summary>
    /// Margen del cuerpo (título y controles).
    /// </summary>
    public System.Windows.Thickness BodyMargin =>
        new(
            Options.BodyMargin.Left,
            Options.BodyMargin.Top,
            Options.BodyMargin.Right,
            Options.BodyMargin.Bottom);

    /// <summary>
    /// Margen del panel de controles.
    /// </summary>
    public System.Windows.Thickness ControlsMargin =>
        new(
            Options.ControlsMargin.Left,
            Options.ControlsMargin.Top,
            Options.ControlsMargin.Right,
            Options.ControlsMargin.Bottom);

    #endregion

    #region Media Dimensions

    /// <summary>
    /// Altura máxima del título de la canción.
    /// </summary>
    public double SongTitleMaxHeight =>
        Options.SongTitleMaxHeight;

    /// <summary>
    /// Tamaño de la portada del álbum.
    /// </summary>
    public double AlbumArtSize =>
        Options.AlbumArtSize;

    #endregion

    #region Grid Placement

    /// <summary>
    /// Número de columnas que ocupa el título en el grid.
    /// </summary>
    public int SongTitleColumnSpan =>
        Options.SongTitleColumnSpan;

    /// <summary>
    /// Fila donde se colocan los controles de reproducción.
    /// </summary>
    public int ControlsRow =>
        Options.ControlsRow;

    /// <summary>
    /// Columna donde se colocan los controles de reproducción.
    /// </summary>
    public int ControlsColumn =>
        Options.ControlsColumn;

    /// <summary>
    /// Número de columnas que ocupan los controles de reproducción.
    /// </summary>
    public int ControlsColumnSpan =>
        Options.ControlsColumnSpan;

    #endregion

    #region Control Alignment

    /// <summary>
    /// Alineación vertical de los controles.
    /// </summary>
    public System.Windows.VerticalAlignment ControlsVerticalAlignment =>
        Options.ControlsVerticalAlignment switch
        {
            LayoutVerticalAlignment.Top =>
                System.Windows.VerticalAlignment.Top,

            LayoutVerticalAlignment.Center =>
                System.Windows.VerticalAlignment.Center,

            LayoutVerticalAlignment.Bottom =>
                System.Windows.VerticalAlignment.Bottom,

            _ =>
                System.Windows.VerticalAlignment.Stretch
        };

    /// <summary>
    /// Alineación horizontal de los controles.
    /// </summary>
    public System.Windows.HorizontalAlignment ControlsHorizontalAlignment =>
        Options.ControlsHorizontalAlignment switch
        {
            LayoutHorizontalAlignment.Left =>
                System.Windows.HorizontalAlignment.Left,

            LayoutHorizontalAlignment.Center =>
                System.Windows.HorizontalAlignment.Center,

            LayoutHorizontalAlignment.Right =>
                System.Windows.HorizontalAlignment.Right,

            _ =>
                System.Windows.HorizontalAlignment.Stretch
        };

    /// <summary>
    /// Alineación horizontal de la información de la canción (título y artista).
    /// </summary>
    public System.Windows.HorizontalAlignment SongInfoHorizontalAlignment =>
        CenterTitleArtist
            ? System.Windows.HorizontalAlignment.Stretch
            : System.Windows.HorizontalAlignment.Left;

    /// <summary>
    /// Alineación del texto de la información de la canción.
    /// </summary>
    public System.Windows.TextAlignment SongInfoTextAlignment =>
        CenterTitleArtist
            ? System.Windows.TextAlignment.Center
            : System.Windows.TextAlignment.Left;

    #endregion
}

#endregion


#region Flyout Layout Options

/// <summary>
/// Instantánea de las opciones visuales que difieren entre los layouts compacto y normal.
/// </summary>
public sealed record FlyoutLayoutOptions
{
    #region Dimensions

    /// <summary>
    /// Altura base del flyout.
    /// </summary>
    public double BaseHeight { get; init; }

    /// <summary>
    /// Tamaño de la portada del álbum.
    /// </summary>
    public double AlbumArtSize { get; init; }

    /// <summary>
    /// Altura máxima del título de la canción.
    /// </summary>
    public double SongTitleMaxHeight { get; init; }

    #endregion

    #region Margins

    /// <summary>
    /// Margen exterior del panel principal.
    /// </summary>
    public LayoutInsets OuterPanelMargin { get; init; }

    /// <summary>
    /// Margen del cuerpo (título y controles).
    /// </summary>
    public LayoutInsets BodyMargin { get; init; }

    /// <summary>
    /// Margen del panel de controles.
    /// </summary>
    public LayoutInsets ControlsMargin { get; init; }

    #endregion

    #region Grid Placement

    /// <summary>
    /// Número de columnas que ocupa el título.
    /// </summary>
    public int SongTitleColumnSpan { get; init; }

    /// <summary>
    /// Fila de los controles.
    /// </summary>
    public int ControlsRow { get; init; }

    /// <summary>
    /// Columna de los controles.
    /// </summary>
    public int ControlsColumn { get; init; }

    /// <summary>
    /// Número de columnas que ocupan los controles.
    /// </summary>
    public int ControlsColumnSpan { get; init; }

    #endregion

    #region Alignment

    /// <summary>
    /// Alineación vertical de los controles.
    /// </summary>
    public LayoutVerticalAlignment ControlsVerticalAlignment { get; init; }

    /// <summary>
    /// Alineación horizontal de los controles.
    /// </summary>
    public LayoutHorizontalAlignment ControlsHorizontalAlignment { get; init; }

    #endregion

    #region Control Visibility

    /// <summary>
    /// Indica si se muestra el botón de repetición.
    /// </summary>
    public bool ShowRepeatButton { get; init; }

    /// <summary>
    /// Indica si se muestra el botón de aleatorio.
    /// </summary>
    public bool ShowShuffleButton { get; init; }

    /// <summary>
    /// Indica si se muestra el nombre del reproductor o la fuente.
    /// </summary>
    public bool ShowPlayerName { get; init; }

    #endregion

    #region Normal Layout Preset

    /// <summary>
    /// Layout normal con portada grande, controles debajo del título
    /// y el conjunto completo de controles de transporte.
    /// </summary>
    public static FlyoutLayoutOptions Normal(
        bool repeatEnabled,
        bool shuffleEnabled,
        bool playerInfoEnabled,
        bool centerTitleArtist = false)
    {
        return new FlyoutLayoutOptions
        {
            BaseHeight = 112,

            OuterPanelMargin =
                new LayoutInsets(12),

            AlbumArtSize = 78,

            BodyMargin =
                new LayoutInsets(12, 0, 0, 0),

            SongTitleMaxHeight = 54,
            SongTitleColumnSpan = 2,

            ControlsRow = 1,
            ControlsColumn = 0,
            ControlsColumnSpan = 2,

            ControlsMargin =
                new LayoutInsets(0, 8, 0, 0),

            ControlsVerticalAlignment =
                LayoutVerticalAlignment.Top,

            ControlsHorizontalAlignment =
                LayoutHorizontalAlignment.Right,

            ShowRepeatButton = repeatEnabled,
            ShowShuffleButton = shuffleEnabled,
            ShowPlayerName = playerInfoEnabled
        };
    }

    #endregion

    #region Compact Layout Preset

    /// <summary>
    /// Layout compacto con portada más pequeña y controles en línea.
    /// Los botones de repetición, aleatorio y nombre del reproductor se eliminan.
    /// </summary>
    public static FlyoutLayoutOptions Compact(
        bool repeatEnabled,
        bool shuffleEnabled,
        bool playerInfoEnabled)
    {
        return new FlyoutLayoutOptions
        {
            BaseHeight = 64,

            OuterPanelMargin =
                new LayoutInsets(12, 4, 12, 4),

            AlbumArtSize = 48,

            BodyMargin =
                new LayoutInsets(12, 0, 0, 0),

            SongTitleMaxHeight = 36,
            SongTitleColumnSpan = 1,

            ControlsRow = 0,
            ControlsColumn = 1,
            ControlsColumnSpan = 1,

            ControlsMargin =
                new LayoutInsets(12, 0, 0, 0),

            ControlsVerticalAlignment =
                LayoutVerticalAlignment.Center,

            ControlsHorizontalAlignment =
                LayoutHorizontalAlignment.Stretch,

            ShowRepeatButton = false,
            ShowShuffleButton = false,
            ShowPlayerName = false
        };
    }

    #endregion

    #region Layout Preset Selection

    /// <summary>
    /// Selecciona el preset apropiado para el modo de layout actual.
    /// </summary>
    public static FlyoutLayoutOptions For(
        bool isCompact,
        bool repeatEnabled,
        bool shuffleEnabled,
        bool playerInfoEnabled,
        bool centerTitleArtist = false)
    {
        return isCompact
            ? Compact(
                repeatEnabled,
                shuffleEnabled,
                playerInfoEnabled)
            : Normal(
                repeatEnabled,
                shuffleEnabled,
                playerInfoEnabled,
                centerTitleArtist);
    }

    #endregion
}

#endregion
