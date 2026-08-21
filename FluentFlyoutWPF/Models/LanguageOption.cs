namespace FluentFlyoutWPF.Models;

#region Language Option Definition

/// <summary>
/// Represents a selectable UI language option.
/// </summary>
/// <param name="DisplayName">The localized language display title.</param>
/// <param name="Tag">The IETF BCP 47 culture tag (e.g. 'en-US', 'es-ES').</param>
public sealed record LanguageOption(
    string DisplayName,
    string Tag);

#endregion
