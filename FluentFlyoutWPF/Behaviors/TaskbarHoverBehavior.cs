using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace FluentFlyoutWPF.Behaviors;

/// <summary>
/// Proporciona lógica de animación para el hover de los elementos de la barra de tareas.
/// Gestiona el cambio de color y opacidad del fondo y del borde de un <see cref="Border"/>
/// de forma suave y eficiente.
/// </summary>
internal static class TaskbarHoverAnimator
{
    #region Pinceles de reserva estáticos

    // Pinceles congelados que se usan si no se encuentran los recursos dinámicos.
    private static readonly SolidColorBrush FallbackBackground = CreateFrozenBrush(
        Color.FromArgb(197, 255, 255, 255),
        0.075);
    private static readonly SolidColorBrush FallbackBorder = CreateFrozenBrush(
        Color.FromArgb(93, 255, 255, 255),
        0.25);

    #endregion

    #region Método principal de aplicación de animación

    /// <summary>
    /// Aplica o anima el estado visual (fondo y borde) de un elemento <see cref="Border"/>
    /// según si el puntero está sobre él y si se permite animación.
    /// </summary>
    /// <param name="backgroundTarget">Border cuyo fondo se modificará.</param>
    /// <param name="borderTarget">Border cuyo borde se modificará.</param>
    /// <param name="isPointerOver">Indica si el puntero está sobre el elemento.</param>
    /// <param name="animated">Si es true, las propiedades se animan; si no, se aplican directamente.</param>
    public static void Apply(
        Border backgroundTarget,
        Border borderTarget,
        bool isPointerOver,
        bool animated)
    {
        // 1. Obtener los pinceles de destino desde los recursos de la aplicación,
        //    con valores de reserva si no están disponibles.
        var targetBackground = Application.Current?.TryFindResource(
            "ControlFillColorSecondaryBrush") as SolidColorBrush ?? FallbackBackground;
        Brush targetBorder = Application.Current?.TryFindResource(
            "SurfaceStrokeColorDefaultBrush") as Brush ?? FallbackBorder;

        // 2. Garantizar que el fondo del Border sea un SolidColorBrush mutable
        //    para poder animarlo correctamente.
        EnsureMutableBackground(backgroundTarget);
        var background = (SolidColorBrush)backgroundTarget.Background;

        // 3. Calcular color y opacidad objetivo según el estado del puntero.
        Color targetColor = isPointerOver ? targetBackground.Color : Colors.Transparent;
        double targetOpacity = isPointerOver ? targetBackground.Opacity : 0;

        // 4. Determinar si el borde actual es un borde de acento (no estándar).
        bool isAccentBorder = borderTarget.BorderBrush != null &&
                              borderTarget.BorderBrush != Brushes.Transparent &&
                              borderTarget.BorderBrush != targetBorder &&
                              borderTarget.BorderBrush != FallbackBorder;

        // 5. Actualizar el borde solo si no es de acento.
        if (!isAccentBorder)
        {
            if (isPointerOver)
            {
                borderTarget.BorderBrush = targetBorder;
            }
            else
            {
                borderTarget.ClearValue(Border.BorderBrushProperty);
            }
        }

        // 6. Detener cualquier animación previa en las propiedades de color y opacidad.
        background.BeginAnimation(SolidColorBrush.ColorProperty, null);
        background.BeginAnimation(SolidColorBrush.OpacityProperty, null);

        // 7. Si no se desea animación, aplicar valores directamente y salir.
        if (!animated)
        {
            background.Color = targetColor;
            background.Opacity = targetOpacity;
            return;
        }

        // 8. Configurar y lanzar las animaciones de color y opacidad.
        var easing = new CubicEase
        {
            EasingMode = isPointerOver ? EasingMode.EaseOut : EasingMode.EaseInOut
        };
        var duration = TimeSpan.FromMilliseconds(200);
        var colorAnim = new ColorAnimation(targetColor, duration) { EasingFunction = easing };
        var opacityAnim = new DoubleAnimation(targetOpacity, duration) { EasingFunction = easing };

        FluentFlyoutWPF.Helpers.Utils.AnimationHelper.ApplyDesiredFrameRate(colorAnim);
        FluentFlyoutWPF.Helpers.Utils.AnimationHelper.ApplyDesiredFrameRate(opacityAnim);

        background.BeginAnimation(SolidColorBrush.ColorProperty, colorAnim);
        background.BeginAnimation(SolidColorBrush.OpacityProperty, opacityAnim);
    }

    #endregion

    #region Fábrica de pinceles y utilidades de mutabilidad

    /// <summary>
    /// Asegura que el fondo de un <see cref="Border"/> sea un <see cref="SolidColorBrush"/>
    /// mutable, necesario para animar sus propiedades.
    /// </summary>
    /// <param name="target">El Border cuyo fondo se debe comprobar.</param>
    private static void EnsureMutableBackground(Border target)
    {
        // Si ya es un SolidColorBrush mutable, no se hace nada.
        if (target.Background is SolidColorBrush brush && !brush.IsFrozen)
        {
            return;
        }

        // Crear una copia mutable del pincel actual (o transparente si no hay).
        var current = target.Background as SolidColorBrush;
        target.Background = new SolidColorBrush(current?.Color ?? Colors.Transparent)
        {
            Opacity = current?.Opacity ?? 0
        };
    }

    /// <summary>
    /// Crea y congela un <see cref="SolidColorBrush"/> para usarlo como valor de reserva.
    /// </summary>
    /// <param name="color">Color del pincel.</param>
    /// <param name="opacity">Opacidad inicial.</param>
    /// <returns>Un pincel congelado.</returns>
    private static SolidColorBrush CreateFrozenBrush(Color color, double opacity)
    {
        var brush = new SolidColorBrush(color) { Opacity = opacity };
        brush.Freeze();
        return brush;
    }

    #endregion
}
