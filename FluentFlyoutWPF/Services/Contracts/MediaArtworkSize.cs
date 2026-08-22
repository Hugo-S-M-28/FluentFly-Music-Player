namespace FluentFlyoutWPF.Contracts;

#region Media Artwork Sizing Specifications

/// <summary>
/// Standardized pixel decode widths for media artwork across the application.
/// </summary>
public static class MediaArtworkSize
{
    #region Standard Dimension Constants

    /// <summary> Full original native stream resolution without downscaling (0 px). </summary>
    public const int FullResolution = 0;

    /// <summary> Track items in queue and lists (160 px). </summary>
    public const int TrackItem = 160;

    /// <summary> Album and artist cards (256 px). </summary>
    public const int AlbumCard = 256;

    /// <summary> Main cover view, taskbar widget, and SMTC (400 px). </summary>
    public const int MainCover = 400;

    /// <summary> Full background blur surfaces (540 px max). </summary>
    public const int Backdrop = 540;

    /// <summary> Taskbar background surfaces (240 px max). </summary>
    public const int TaskbarBackdrop = 240;

    /// <summary> Marketing / demo cards (320 px). </summary>
    public const int MarketingCard = 320;

    /// <summary> Visualizer panoramic preview (720 px). </summary>
    public const int VisualizerPanorama = 720;

    #endregion
}

#endregion
