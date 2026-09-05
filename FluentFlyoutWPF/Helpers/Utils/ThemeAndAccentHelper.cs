using System;
using System.Windows;
using System.Windows.Media;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.ViewModels;
using Wpf.Ui.Appearance;

namespace FluentFlyoutWPF.Helpers.Utils;

#region Utilidades de recursos de tema y cálculos de contraste

/// <summary>
/// Proporciona métodos para acceder a recursos de tema, calcular luminancia
/// y obtener pinceles de contraste adecuados según el fondo.
/// </summary>
public static class ThemeResourceHelper
{
    /// <summary>
    /// Indica si el tema actual de la aplicación es oscuro.
    /// </summary>
    public static bool IsDarkTheme()
        => ApplicationThemeManager.GetAppTheme() == ApplicationTheme.Dark;

    /// <summary>
    /// Obtiene el pincel de texto primario desde los recursos o un fallback del sistema.
    /// </summary>
    public static Brush GetPrimaryTextBrush()
        => GetBrush("TextFillColorPrimaryBrush", SystemColors.ControlTextBrush);

    /// <summary>
    /// Obtiene el pincel sólido de texto primario desde los recursos o un fallback del sistema.
    /// </summary>
    public static SolidColorBrush GetPrimaryTextSolidBrush()
        => GetSolidColorBrush("TextFillColorPrimaryBrush", SystemColors.ControlTextBrush);

    /// <summary>
    /// Obtiene el pincel sólido de texto secundario desde los recursos o un fallback del sistema.
    /// </summary>
    public static SolidColorBrush GetSecondaryTextSolidBrush()
        => GetSolidColorBrush("TextFillColorSecondaryBrush", SystemColors.GrayTextBrush);

    /// <summary>
    /// Obtiene el pincel sólido de relleno de control secundario desde los recursos o un fallback.
    /// </summary>
    public static SolidColorBrush GetControlFillSecondarySolidBrush()
        => GetSolidColorBrush("ControlFillColorSecondaryBrush", SystemColors.ControlLightBrush);

    /// <summary>
    /// Obtiene el pincel sólido de relleno de control terciario desde los recursos o un fallback.
    /// </summary>
    public static SolidColorBrush GetControlFillTertiarySolidBrush()
        => GetSolidColorBrush("ControlFillColorTertiaryBrush", SystemColors.ControlBrush);

    /// <summary>
    /// Obtiene el pincel sólido de trazo de control desde los recursos o un fallback.
    /// </summary>
    public static SolidColorBrush GetControlStrokeSolidBrush()
        => GetSolidColorBrush("ControlStrongStrokeColorDefaultBrush", SystemColors.ActiveBorderBrush);

    /// <summary>
    /// Obtiene el pincel sólido de acento predeterminado desde los recursos o un fallback.
    /// </summary>
    public static SolidColorBrush GetAccentDefaultSolidBrush()
        => GetSolidColorBrush("AccentFillColorDefaultBrush", SystemColors.HighlightBrush);

    // Pinceles de contraste predefinidos para texto sobre fondos claros/oscuros.
    public static readonly SolidColorBrush DarkContrastBrush = CreateFrozenBrush(Color.FromRgb(18, 18, 18));
    public static readonly SolidColorBrush LightContrastBrush = CreateFrozenBrush(Colors.White);

    /// <summary>
    /// Crea y congela un <see cref="SolidColorBrush"/> a partir de un color.
    /// </summary>
    private static SolidColorBrush CreateFrozenBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    /// <summary>
    /// Calcula la luminancia relativa de un color RGB (0.0 a 1.0).
    /// </summary>
    public static double GetLuminance(Color color)
        => GetLuminance(color.R, color.G, color.B);

    /// <summary>
    /// Calcula la luminancia relativa a partir de componentes RGB (0-255).
    /// </summary>
    public static double GetLuminance(byte r, byte g, byte b)
        => ((0.2126 * r) + (0.7152 * g) + (0.0722 * b)) / 255d;

    /// <summary>
    /// Analiza un color y devuelve su croma y luminosidad normalizadas (0-1).
    /// </summary>
    public static (float Chroma, float Lightness) AnalyzeColor(byte rByte, byte gByte, byte bByte)
    {
        float r = rByte / 255f;
        float g = gByte / 255f;
        float b = bByte / 255f;
        float max = MathF.Max(r, MathF.Max(g, b));
        float min = MathF.Min(r, MathF.Min(g, b));
        return (max - min, (max + min) / 2f);
    }

    /// <summary>
    /// Devuelve un pincel de contraste (claro u oscuro) según la luminancia del color dado.
    /// </summary>
    public static SolidColorBrush GetContrastBrush(Color color)
    {
        double luminance = GetLuminance(color);
        return luminance > 0.62
            ? DarkContrastBrush
            : LightContrastBrush;
    }

    /// <summary>
    /// Obtiene un <see cref="Brush"/> desde los recursos de la aplicación o devuelve un fallback.
    /// </summary>
    private static Brush GetBrush(string key, Brush fallback)
        => Application.Current?.TryFindResource(key) as Brush ?? fallback;

    /// <summary>
    /// Obtiene un <see cref="SolidColorBrush"/> desde los recursos o devuelve un fallback.
    /// </summary>
    private static SolidColorBrush GetSolidColorBrush(string key, Brush fallback)
    {
        if (Application.Current?.TryFindResource(key) is SolidColorBrush brush)
            return brush;

        if (fallback is SolidColorBrush fallbackBrush)
            return fallbackBrush;

        return new SolidColorBrush(Colors.Gray);
    }
}

#endregion

#region Resolución de paleta de acento y adaptación de color

/// <summary>
/// Resuelve la paleta de colores de acento basada en la configuración del usuario,
/// el color de la portada y el tema actual.
/// </summary>
public static class AccentColorResolver
{
    /// <summary>
    /// Resuelve la paleta de acento usando la configuración y un pincel de portada opcional.
    /// </summary>
    public static AccentColorPalette ResolvePalette(
        UserSettings settings,
        SolidColorBrush? albumArtBrush = null)
    {
        var resolvedAlbumArtBrush =
            albumArtBrush ?? AccentColorState.AlbumArtAccentBrush;

        return ResolvePalette(
            settings,
            resolvedAlbumArtBrush,
            AccentColorState.HasReliableAlbumArtAccent);
    }

    /// <summary>
    /// Resuelve la paleta de acento con parámetros explícitos.
    /// </summary>
    public static AccentColorPalette ResolvePalette(
        UserSettings settings,
        SolidColorBrush? albumArtBrush,
        bool hasReliableAlbumArt)
    {
        return ResolvePalette(
            settings.UseAlbumArtAsAccentColor,
            settings.UseCustomAccentColor,
            settings.CustomAccentColorHex,
            hasReliableAlbumArt,
            albumArtBrush,
            ThemeResourceHelper.IsDarkTheme(),
            ThemeResourceHelper.GetPrimaryTextSolidBrush(),
            ThemeResourceHelper.GetSecondaryTextSolidBrush());
    }

    /// <summary>
    /// Resuelve la paleta de acento de forma completamente parametrizada.
    /// </summary>
    public static AccentColorPalette ResolvePalette(
        bool useAlbumArtAsAccentColor,
        bool useCustomAccentColor,
        string? customAccentColorHex,
        bool hasAlbumArt,
        SolidColorBrush? albumArtBrush,
        bool isDarkTheme,
        SolidColorBrush? neutralPrimaryBrush = null,
        SolidColorBrush? neutralSecondaryBrush = null)
    {
        // Preparar pinceles neutrales (texto primario y secundario).
        var neutralPrimary = CloneFrozen(
            neutralPrimaryBrush ??
            (isDarkTheme
                ? new SolidColorBrush(Colors.White)
                : new SolidColorBrush(Color.FromRgb(18, 18, 18))));
        var neutralSecondary = CloneFrozen(
            neutralSecondaryBrush ?? new SolidColorBrush(Colors.Gray));

        // Determinar la fuente del color de acento.
        AccentColorSource source = ResolveAccentSource(
            useAlbumArtAsAccentColor,
            useCustomAccentColor,
            customAccentColorHex,
            hasAlbumArt,
            albumArtBrush);

        // Obtener el pincel de acento según la fuente.
        SolidColorBrush accent = source switch
        {
            AccentColorSource.AlbumArt when albumArtBrush is not null =>
                CloneFrozen(albumArtBrush),
            AccentColorSource.Custom
                when TryParseCustomAccent(customAccentColorHex, out var customBrush) &&
                     customBrush is not null =>
                CloneFrozen(customBrush),
            _ => neutralSecondary
        };

        bool isAccentActive = source != AccentColorSource.Neutral;
        var readableAccent = isAccentActive
            ? EnsureReadableBrush(accent, isDarkTheme)
            : neutralPrimary;
        var readableSecondary = isAccentActive
            ? CreateVariant(readableAccent.Color, 0.78)
            : neutralSecondary;
        var onAccent = CloneFrozen(
            ThemeResourceHelper.GetContrastBrush(accent.Color));
        var onReadableAccent = CloneFrozen(
            ThemeResourceHelper.GetContrastBrush(readableAccent.Color));

        return new AccentColorPalette(
            Source: source,
            IsAccentActive: isAccentActive,
            IsDarkTheme: isDarkTheme,
            AccentBrush: accent,
            ReadableAccentBrush: CloneFrozen(readableAccent),
            SecondaryAccentBrush: CreateVariant(
                accent.Color,
                isAccentActive ? 0.32 : 0.18),
            TertiaryAccentBrush: CreateVariant(
                accent.Color,
                isAccentActive ? 0.18 : 0.10),
            DisabledAccentBrush: CreateVariant(
                accent.Color,
                isAccentActive ? 0.45 : 0.35),
            OnAccentBrush: onAccent,
            OnReadableAccentBrush: onReadableAccent,
            OnAccentSecondaryBrush: CreateVariant(onAccent.Color, 0.78),
            OnAccentDisabledBrush: CreateVariant(onAccent.Color, 0.55),
            ReadableSecondaryBrush: readableSecondary,
            NeutralPrimaryBrush: neutralPrimary,
            NeutralSecondaryBrush: neutralSecondary);
    }
    
    /// <summary>
    /// Determina la fuente del color de acento según la configuración.
    /// </summary>
    public static AccentColorSource ResolveAccentSource(
        UserSettings settings,
        SolidColorBrush? albumArtBrush = null)
    {
        var resolvedAlbumArtBrush =
            albumArtBrush ?? AccentColorState.AlbumArtAccentBrush;

        return ResolveAccentSource(
            settings.UseAlbumArtAsAccentColor,
            settings.UseCustomAccentColor,
            settings.CustomAccentColorHex,
            AccentColorState.HasReliableAlbumArtAccent,
            resolvedAlbumArtBrush);
    }

    /// <summary>
    /// Determina la fuente del color de acento con parámetros explícitos.
    /// </summary>
    public static AccentColorSource ResolveAccentSource(
        bool useAlbumArtAsAccentColor,
        bool useCustomAccentColor,
        string? customAccentColorHex,
        bool hasAlbumArt,
        SolidColorBrush? albumArtBrush = null)
    {
        if (useAlbumArtAsAccentColor && hasAlbumArt && albumArtBrush is not null)
        {
            return AccentColorSource.AlbumArt;
        }

        if (useCustomAccentColor && TryParseCustomAccent(customAccentColorHex, out _))
        {
            return AccentColorSource.Custom;
        }

        return AccentColorSource.Neutral;
    }

    /// <summary>
    /// Obtiene el pincel de acento resuelto para la configuración actual.
    /// </summary>
    public static SolidColorBrush ResolveAccentBrush(
        UserSettings settings,
        SolidColorBrush? albumArtBrush = null)
        => ResolvePalette(settings, albumArtBrush).AccentBrush;

    /// <summary>
    /// Intenta parsear un color hexadecimal en formato #RRGGBB o #AARRGGBB.
    /// </summary>
    public static bool TryParseCustomAccent(string? hex, out SolidColorBrush? brush)
    {
        brush = null;
        if (!FluentFlyoutWPF.Models.ControlsModels.ColorPickerControlModel.TryParseHex(hex, out var rgba))
        {
            return false;
        }

        var color = Color.FromArgb(rgba.A, rgba.R, rgba.G, rgba.B);
        brush = new SolidColorBrush(color);
        brush.Freeze();
        return true;
    }

    /// <summary>
    /// Resuelve un pincel de acento legible (con contraste adecuado) para un tema dado.
    /// </summary>
    public static SolidColorBrush ResolveReadableAccentBrush(
        UserSettings settings,
        SolidColorBrush? brush,
        bool isDarkTheme)
        => ResolvePalette(
            settings.UseAlbumArtAsAccentColor,
            settings.UseCustomAccentColor,
            settings.CustomAccentColorHex,
            AccentColorState.HasReliableAlbumArtAccent,
            brush ?? AccentColorState.AlbumArtAccentBrush,
            isDarkTheme,
            ThemeResourceHelper.GetPrimaryTextSolidBrush(),
            ThemeResourceHelper.GetSecondaryTextSolidBrush()).ReadableAccentBrush;

    /// <summary>
    /// Ajusta la luminancia del color de acento para asegurar legibilidad sobre el fondo.
    /// </summary>
    private static SolidColorBrush EnsureReadableBrush(SolidColorBrush inputBrush, bool isDarkTheme)
    {
        var color = inputBrush.Color;
        double luminance = GetLuminance(color);

        if (isDarkTheme && luminance < 0.12)
        {
            return CreateLuminanceAdjustedBrush(color, luminance, 0.32);
        }

        if (!isDarkTheme && luminance > 0.23)
        {
            return CreateLuminanceAdjustedBrush(color, luminance, 0.23);
        }

        return CloneFrozen(inputBrush);
    }

    /// <summary>
    /// Crea un pincel ajustando la luminancia del color hacia un objetivo.
    /// </summary>
    private static SolidColorBrush CreateLuminanceAdjustedBrush(
        Color color,
        double currentLuminance,
        double targetLuminance)
    {
        Color adjusted;

        if (currentLuminance > targetLuminance)
        {
            double scale = currentLuminance <= 0
                ? 0
                : targetLuminance / currentLuminance;
            adjusted = Color.FromArgb(
                color.A,
                ScaleChannel(color.R, scale),
                ScaleChannel(color.G, scale),
                ScaleChannel(color.B, scale));
        }
        else
        {
            double blend = currentLuminance >= 1
                ? 0
                : (targetLuminance - currentLuminance) /
                  (1 - currentLuminance);
            adjusted = Color.FromArgb(
                color.A,
                BlendChannelTowardWhite(color.R, blend),
                BlendChannelTowardWhite(color.G, blend),
                BlendChannelTowardWhite(color.B, blend));
        }

        var brush = new SolidColorBrush(adjusted);
        brush.Freeze();
        return brush;
    }

    private static double GetLuminance(Color color)
        => ThemeResourceHelper.GetLuminance(color);

    private static byte ScaleChannel(byte channel, double scale)
        => (byte)Math.Clamp(
            (int)Math.Round(channel * scale),
            byte.MinValue,
            byte.MaxValue);

    private static byte BlendChannelTowardWhite(byte channel, double blend)
        => (byte)Math.Clamp(
            (int)Math.Round(channel + ((byte.MaxValue - channel) * blend)),
            byte.MinValue,
            byte.MaxValue);

    /// <summary>
    /// Crea una variante de un color con una opacidad específica.
    /// </summary>
    private static SolidColorBrush CreateVariant(Color color, double opacity)
    {
        var brush = new SolidColorBrush(color)
        {
            Opacity = opacity
        };
        brush.Freeze();
        return brush;
    }

    /// <summary>
    /// Clona y congela un pincel sólido.
    /// </summary>
    private static SolidColorBrush CloneFrozen(SolidColorBrush brush)
    {
        if (brush.IsFrozen)
        {
            return brush;
        }

        var clone = brush.CloneCurrentValue();
        clone.Freeze();
        return clone;
    }
}

#endregion

#region Sincronización de recursos de acento de la aplicación

/// <summary>
/// Aplica los colores de acento resueltos a los recursos de la aplicación.
/// </summary>
internal static class AccentResourceHelper
{
    /// <summary>
    /// Refresca los recursos de acento en la aplicación según la configuración.
    /// </summary>
    public static void RefreshAccentResources(UserSettings settings)
    {
        if (Application.Current == null)
            return;

        var palette = AccentColorResolver.ResolvePalette(settings);
        ApplyPaletteResources(Application.Current.Resources, palette);
    }

    /// <summary>
    /// Aplica una paleta de acento personalizada a un diccionario de recursos.
    /// </summary>
    internal static void ApplyAccentResources(
        ResourceDictionary resources,
        SolidColorBrush accentBrush,
        bool useAccent)
    {
        var palette = AccentColorResolver.ResolvePalette(
            useAlbumArtAsAccentColor: useAccent,
            useCustomAccentColor: false,
            customAccentColorHex: null,
            hasAlbumArt: useAccent,
            albumArtBrush: accentBrush,
            isDarkTheme: ThemeResourceHelper.IsDarkTheme(),
            neutralPrimaryBrush: ThemeResourceHelper.GetPrimaryTextSolidBrush(),
            neutralSecondaryBrush: accentBrush);
        ApplyPaletteResources(resources, palette);
    }

    /// <summary>
    /// Asigna todos los colores de la paleta a las claves de recursos correspondientes.
    /// </summary>
    internal static void ApplyPaletteResources(
        ResourceDictionary resources,
        AccentColorPalette palette)
    {
        Set(resources, "AccentFillColorDefaultBrush", palette.AccentBrush);
        Set(resources, "AccentFillColorSecondaryBrush", palette.SecondaryAccentBrush);
        Set(resources, "AccentFillColorTertiaryBrush", palette.TertiaryAccentBrush);
        Set(resources, "AccentFillColorDisabledBrush", palette.DisabledAccentBrush);
        Set(
            resources,
            "AccentFillColorSelectedTextBackgroundBrush",
            palette.SecondaryAccentBrush);
        Set(resources, "AccentTextFillColorPrimaryBrush", palette.ReadableAccentBrush);
        Set(resources, "AccentTextFillColorSecondaryBrush", palette.ReadableSecondaryBrush);
        Set(resources, "TextOnAccentFillColorPrimaryBrush", palette.OnAccentBrush);
        Set(
            resources,
            "TextOnAccentFillColorSecondaryBrush",
            palette.OnAccentSecondaryBrush);
        Set(
            resources,
            "TextOnAccentFillColorDisabledBrush",
            palette.OnAccentDisabledBrush);
        Set(resources, "SystemAccentColorPrimaryBrush", palette.AccentBrush);
        Set(resources, "SystemAccentColorSecondaryBrush", palette.SecondaryAccentBrush);
        Set(resources, "SystemAccentColorTertiaryBrush", palette.TertiaryAccentBrush);
        Set(resources, "SystemAccentColorPrimary", palette.AccentBrush.Color);
        Set(resources, "SystemAccentColorSecondary", palette.SecondaryAccentBrush.Color);
        Set(resources, "SystemAccentColorTertiary", palette.TertiaryAccentBrush.Color);
        Set(resources, "SystemAccentColor", palette.AccentBrush.Color);
        Set(
            resources,
            "NavigationViewSelectionIndicatorForeground",
            palette.ReadableAccentBrush);
        Set(
            resources,
            "NavigationViewItemBackgroundSelectedLeftFluent",
            palette.TertiaryAccentBrush);
        Set(resources, "AccentButtonBackground", palette.AccentBrush);
        Set(resources, "AccentButtonBackgroundPointerOver", palette.SecondaryAccentBrush);
        Set(resources, "AccentButtonBackgroundPressed", palette.TertiaryAccentBrush);
        Set(resources, "AccentButtonBackgroundDisabled", palette.DisabledAccentBrush);
        Set(resources, "AccentButtonForeground", palette.OnAccentBrush);
        Set(resources, "AccentButtonForegroundPointerOver", palette.OnAccentSecondaryBrush);
        Set(resources, "AccentButtonForegroundPressed", palette.OnAccentBrush);
        Set(resources, "AccentButtonForegroundDisabled", palette.OnAccentDisabledBrush);
        Set(resources, "AccentButtonBorderBrush", palette.SecondaryAccentBrush);
        Set(resources, "AccentButtonBorderBrushPointerOver", palette.TertiaryAccentBrush);
        Set(resources, "AccentButtonBorderBrushPressed", Brushes.Transparent);
    }

    private static void Set(ResourceDictionary resources, object key, object value)
    {
        resources[key] = value;
    }
}

#endregion

#region Arranque de recursos de respaldo

/// <summary>
/// Garantiza que los recursos de tema base estén disponibles.
/// Actualmente es un no-op porque Wpf.Ui suministra estos recursos de forma nativa.
/// </summary>
internal static class ThemeResourceBootstrapper
{
    /// <summary>
    /// No realiza ninguna acción. Los recursos de texto los suministra nativamente
    /// ThemesDictionary y SharedThemeResources; copiarlos aquí causaba sombreado
    /// y rompía las transiciones de tema claro/oscuro.
    /// </summary>
    public static void Refresh()
    {
        // No-op: Wpf.Ui ThemesDictionary and SharedThemeResources natively supply text fill brushes.
        // Copying them into Application.Current.Resources caused Resource Shadowing which broke Dark/Light theme transitions.
    }
}

#endregion

#region Aplicador dinámico de color de acento en MainWindow

/// <summary>
/// Aplica la paleta de colores de acento a los recursos de la aplicación
/// desde la ventana principal, notificando opcionalmente a otros componentes.
/// </summary>
public class MainWindowAccentColorApplier
{
    private readonly MainWindow _mainWindow;
    private readonly Action _notifyAccentChanged;
    private readonly UserSettings _settings;

    public MainWindowAccentColorApplier(
        MainWindow mainWindow,
        UserSettings settings,
        Action notifyAccentChanged,
        Action? updateNowPlayingForegrounds = null)
    {
        _mainWindow = mainWindow;
        _settings = settings;
        _notifyAccentChanged = notifyAccentChanged;
    }

    /// <summary>
    /// Aplica el color de acento a los recursos de la aplicación.
    /// </summary>
    /// <param name="brush">Pincel de acento (puede ser null para usar el neutral).</param>
    /// <param name="notifyOthers">Si es true, notifica a otros componentes del cambio.</param>
    public void ApplyAccentColor(SolidColorBrush? brush, bool notifyOthers = false)
    {
        var palette = AccentColorResolver.ResolvePalette(
            _settings,
            brush,
            hasReliableAlbumArt: brush is not null);

        Action action = () =>
        {
            if (Application.Current?.Resources != null)
            {
                AccentResourceHelper.ApplyPaletteResources(Application.Current.Resources, palette);
            }

            if (notifyOthers)
            {
                _notifyAccentChanged();
            }
        };

        if (_mainWindow.Dispatcher.CheckAccess())
        {
            action();
        }
        else
        {
            _ = _mainWindow.Dispatcher.InvokeAsync(action);
        }
    }
}

#endregion

#region API pública de fachada

/// <summary>
/// Proporciona una interfaz simplificada para acceder a las funcionalidades
/// de tema y acento desde otras partes de la aplicación.
/// </summary>
public static class ThemeAndAccentHelper
{
    public static bool IsDarkTheme() => ThemeResourceHelper.IsDarkTheme();
    public static SolidColorBrush GetPrimaryTextSolidBrush() => ThemeResourceHelper.GetPrimaryTextSolidBrush();
    public static SolidColorBrush GetSecondaryTextSolidBrush() => ThemeResourceHelper.GetSecondaryTextSolidBrush();
    public static void RefreshAccentResources(UserSettings settings) => AccentResourceHelper.RefreshAccentResources(settings);
}

#endregion
