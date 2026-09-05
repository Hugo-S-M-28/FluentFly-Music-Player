using System;
using System.Buffers;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FluentFlyoutWPF.Services;

internal static class AlchemyBackdropRenderer
{
    private static readonly uint[] FallbackCoverPixels = [0xFF406090u];
    private static (
        WeakReference<ImageSource>? SourceRef,
        uint[]? Pixels,
        int Width,
        int Height) _extractedPixelsCache;

    internal static ImageSource CreateAlchemyFractalImageSource(
        ImageSource imageSource,
        MediaBackdropSurface surface,
        int width,
        int height)
    {
        var colors = MediaBackdropStyleService.ExtractBackdropColors(imageSource);

        double aspect = (width > 0 && height > 0) ? (double)width / height : 1.7777777;
        int canvasW, canvasH;
        if (surface == MediaBackdropSurface.Taskbar)
        {
            canvasW = Math.Clamp(width, 180, 360);
            canvasH = Math.Clamp(height, 40, 100);
        }
        else
        {
            const int ReferenceDim = 720;
            if (width >= height)
            {
                canvasW = Math.Min(Math.Max(width, 160), ReferenceDim);
                canvasH = Math.Clamp((int)Math.Round(canvasW / aspect), 90, ReferenceDim);
            }
            else
            {
                canvasH = Math.Min(Math.Max(height, 160), ReferenceDim);
                canvasW = Math.Clamp((int)Math.Round(canvasH * aspect), 90, ReferenceDim);
            }
        }

        var bounds = new Rect(0, 0, canvasW, canvasH);
        var center = new Point(canvasW * 0.5, canvasH * 0.5);
        double radius = Math.Sqrt(
            Math.Pow(canvasW * 0.5, 2) +
            Math.Pow(canvasH * 0.5, 2)) * 1.08;

        int segmentCount = surface == MediaBackdropSurface.Taskbar ? 8 : 12;

        var clip = new RectangleGeometry(bounds);
        clip.Freeze();

        var root = new DrawingGroup
        {
            ClipGeometry = clip
        };

        // Layer 0: Cover-Art Julia Set Background
        int targetW, targetH;
        if (surface == MediaBackdropSurface.Taskbar)
        {
            targetW = Math.Clamp(canvasW, 180, 360);
            targetH = Math.Clamp(canvasH, 40, 100);
        }
        else
        {
            const int MaxFractalDim = 360;
            if (canvasW >= canvasH)
            {
                targetW = Math.Min(canvasW, MaxFractalDim);
                targetH = Math.Clamp((int)Math.Round(targetW / aspect), 90, MaxFractalDim);
            }
            else
            {
                targetH = Math.Min(canvasH, MaxFractalDim);
                targetW = Math.Clamp((int)Math.Round(targetH * aspect), 90, MaxFractalDim);
            }
        }

        var bgBitmap = new WriteableBitmap(
            targetW,
            targetH,
            96,
            96,
            PixelFormats.Bgra32,
            null);

        var coverPixels = ExtractBitmapPixels(imageSource, out int artW, out int artH);
        int bgSegments = surface == MediaBackdropSurface.Taskbar ? 6 : 8;
        if (coverPixels.Length > 0 && targetW > 0 && targetH > 0)
        {
            int bgLen = targetW * targetH;
            uint[] initPixels = ArrayPool<uint>.Shared.Rent(bgLen);
            try
            {
                ComputeCoverArtJuliaFractalTunnelFrame(
                    targetW,
                    targetH,
                    coverPixels,
                    artW,
                    artH,
                    0.0,
                    0.0,
                    0f,
                    0f,
                    0f,
                    bgSegments,
                    initPixels);
                bgBitmap.WritePixels(new Int32Rect(0, 0, targetW, targetH), initPixels, targetW * 4, 0);
            }
            finally
            {
                ArrayPool<uint>.Shared.Return(initPixels);
            }
        }

        var fractalLayer = new DrawingGroup();
        using (DrawingContext dc = fractalLayer.Open())
        {
            dc.DrawImage(bgBitmap, bounds);
        }
        root.Children.Add(fractalLayer);

        // Layer 1: Radial Ambient Glow Overlay
        var ambientLayer = new DrawingGroup();
        using (DrawingContext dc = ambientLayer.Open())
        {
            DrawRadialGlow(
                dc,
                center,
                canvasW * 0.58,
                canvasH * 0.68,
                colors.Primary,
                95,
                32);
        }
        ambientLayer.Freeze();
        root.Children.Add(ambientLayer);

        // Layer 2: Album Cover Art Real-time Julia Set Fractal Star & Mandala Geometry Layer
        var patternTransform = new TransformGroup();
        var patternScale = new ScaleTransform(1.0, 1.0, center.X, center.Y);
        var patternRotate = new RotateTransform(0.0, center.X, center.Y);
        patternTransform.Children.Add(patternScale);
        patternTransform.Children.Add(patternRotate);

        var animatedPattern = new DrawingGroup
        {
            Transform = patternTransform
        };

        var coverJuliaBitmap = new WriteableBitmap(
            targetW,
            targetH,
            96,
            96,
            PixelFormats.Bgra32,
            null);

        var coverJuliaRotate = new RotateTransform(0.0, center.X, center.Y);
        var coverJuliaLayer = new DrawingGroup
        {
            Transform = coverJuliaRotate
        };
        using (DrawingContext dc = coverJuliaLayer.Open())
        {
            dc.DrawImage(coverJuliaBitmap, bounds);
        }
        animatedPattern.Children.Add(coverJuliaLayer);

        var geometryLayer = new DrawingGroup();
        using (DrawingContext dc = geometryLayer.Open())
        {
            DrawAlchemyGeometry(
                dc,
                center,
                radius,
                segmentCount,
                colors,
                surface);
        }
        geometryLayer.Freeze();
        animatedPattern.Children.Add(geometryLayer);
        root.Children.Add(animatedPattern);

        // Layer 3: Dynamic Direct3D Attractor Ribbons & Particle System Layer
        var ribbonParticleLayer = new DrawingGroup();
        root.Children.Add(ribbonParticleLayer);
        return new DrawingImage(root);
    }

    internal static uint[] ExtractBitmapPixels(ImageSource? imageSource, out int width, out int height)
    {
        width = 1;
        height = 1;
        if (imageSource is not BitmapSource bitmapSource)
        {
            return FallbackCoverPixels;
        }

        if (_extractedPixelsCache.SourceRef != null &&
            _extractedPixelsCache.SourceRef.TryGetTarget(out var cachedSource) &&
            ReferenceEquals(cachedSource, imageSource) &&
            _extractedPixelsCache.Pixels != null)
        {
            width = _extractedPixelsCache.Width;
            height = _extractedPixelsCache.Height;
            return _extractedPixelsCache.Pixels;
        }

        try
        {
            const int TextureSize = 256;
            var resized = new TransformedBitmap(bitmapSource, new ScaleTransform(
                (double)TextureSize / bitmapSource.PixelWidth,
                (double)TextureSize / bitmapSource.PixelHeight));

            int stride = TextureSize * 4;
            var formatConverted = new FormatConvertedBitmap(resized, PixelFormats.Bgra32, null, 0);
            uint[] pixels = new uint[TextureSize * TextureSize];
            formatConverted.CopyPixels(pixels, stride, 0);

            _extractedPixelsCache = (
                new WeakReference<ImageSource>(imageSource),
                pixels,
                TextureSize,
                TextureSize);
            width = TextureSize;
            height = TextureSize;
            return pixels;
        }
        catch
        {
            return FallbackCoverPixels;
        }
    }

    internal static void ComputeCoverArtJuliaFractalFrame(
        int width,
        int height,
        uint[] coverPixels,
        int artW,
        int artH,
        double time,
        double rotationAngle,
        float bass,
        float mid,
        float treble,
        int segmentCount,
        uint[] pixels,
        CancellationToken cancellationToken = default)
    {
        if (coverPixels.Length == 0 || width <= 0 || height <= 0 ||
            pixels.Length < width * height)
        {
            return;
        }

        float timeF = (float)time;
        float wave1 = MathF.Cos(0.50f * timeF + bass * 1.6f);
        float wave2 = MathF.Sin(0.83f * timeF + mid * 2.1f);
        float wave3 = MathF.Cos(1.21f * timeF + treble * 2.6f);

        float cr = -0.745f + 0.045f * wave1 + (mid * 0.04f) * wave2;
        float ci = 0.186f + 0.045f * wave2 + (treble * 0.04f) * wave3;
        float zoom = 1.25f / (1.0f + (bass * 0.23f));
        float segmentAngle = (2.0f * MathF.PI) / segmentCount;
        float rotRad = (float)(-rotationAngle * Math.PI / 180.0);
        float invHalfW = 1.0f / (width * 0.5f);
        float invHalfH = 1.0f / (height * 0.5f);

        float distortionStrength = 0.13f + (bass * 0.11f) + (mid * 0.06f);
        float vibrance = 1.15f + (mid * 0.21f) + (treble * 0.16f);
        float alphaFactor = 0.58f * (0.85f + bass * 0.26f);

        float invSegmentAngle = 1.0f / segmentAngle;
        float halfSegCount = segmentCount * 0.5f;
        float spiralBase = 0.24f * timeF;
        float spiralAmp = 0.10f * (1.0f + mid * 0.53f);
        float uScroll = timeF * 0.06f;

        int artWm1 = artW - 1;
        int artHm1 = artH - 1;

        Parallel.For(0, height, (y, loopState) =>
        {
            if (cancellationToken.IsCancellationRequested)
            {
                loopState.Stop();
                return;
            }

            float ny = (y - height * 0.5f) * invHalfH;
            float nySq = ny * ny;
            int rowOffset = y * width;

            for (int x = 0; x < width; x++)
            {
                if ((x & 63) == 0 && cancellationToken.IsCancellationRequested)
                {
                    loopState.Stop();
                    return;
                }

                float nx = (x - width * 0.5f) * invHalfW;
                float nxAspect = (x - width * 0.5f) * invHalfH;

                float radius = MathF.Sqrt(nx * nx + nySq);
                float angle = MathF.Atan2(ny, nxAspect) + rotRad;

                float spiralShift = spiralAmp * MathF.Sin(spiralBase + radius * 1.2f);
                float rawFold = (angle + spiralShift) * invSegmentAngle;
                rawFold -= MathF.Floor(rawFold);
                float foldedAngle = MathF.Abs(rawFold - 0.5f) * segmentAngle;

                float zr0 = radius * MathF.Cos(foldedAngle) * zoom;
                float zi0 = radius * MathF.Sin(foldedAngle) * zoom;

                float zr1 = zr0 * zr0 - zi0 * zi0 + cr;
                float zi1 = 2.0f * zr0 * zi0 + ci;

                float finalZr = zr0 + distortionStrength * (zr1 - zr0);
                float finalZi = zi0 + distortionStrength * (zi1 - zi0);

                float distFractal = MathF.Sqrt(finalZr * finalZr + finalZi * finalZi);
                float angleFractal = MathF.Atan2(finalZi, finalZr);

                float rawU = MathF.Abs(angleFractal / (MathF.PI * 0.5f)) + uScroll;
                int uInt = (int)rawU;
                float u = (uInt & 1) == 0 ? rawU - uInt : 1.0f - (rawU - uInt);

                float rawV = distFractal * 0.60f + 0.10f * MathF.Sin(angle * halfSegCount);
                float absV = MathF.Abs(rawV);
                int vInt = (int)absV;
                float v = (vInt & 1) == 0 ? absV - vInt : 1.0f - (absV - vInt);

                u = Math.Clamp(u, 0.001f, 0.999f);
                v = Math.Clamp(v, 0.001f, 0.999f);

                float fx = u * artW - 0.5f;
                float fy = v * artH - 0.5f;
                int tx0 = Math.Clamp((int)MathF.Floor(fx), 0, artWm1);
                int ty0 = Math.Clamp((int)MathF.Floor(fy), 0, artHm1);
                int tx1 = Math.Min(tx0 + 1, artWm1);
                int ty1 = Math.Min(ty0 + 1, artHm1);
                float wx = fx - tx0;
                float wy = fy - ty0;

                uint c00 = coverPixels[ty0 * artW + tx0];
                uint c10 = coverPixels[ty0 * artW + tx1];
                uint c01 = coverPixels[ty1 * artW + tx0];
                uint c11 = coverPixels[ty1 * artW + tx1];

                float mWx = 1.0f - wx, mWy = 1.0f - wy;
                float w00 = mWx * mWy, w10 = wx * mWy, w01 = mWx * wy, w11 = wx * wy;

                float sampA = w00 * ((c00 >> 24) & 0xFF) + w10 * ((c10 >> 24) & 0xFF)
                            + w01 * ((c01 >> 24) & 0xFF) + w11 * ((c11 >> 24) & 0xFF);
                float sampR = w00 * ((c00 >> 16) & 0xFF) + w10 * ((c10 >> 16) & 0xFF)
                            + w01 * ((c01 >> 16) & 0xFF) + w11 * ((c11 >> 16) & 0xFF);
                float sampG = w00 * ((c00 >> 8) & 0xFF) + w10 * ((c10 >> 8) & 0xFF)
                            + w01 * ((c01 >> 8) & 0xFF) + w11 * ((c11 >> 8) & 0xFF);
                float sampB = w00 * (c00 & 0xFF) + w10 * (c10 & 0xFF)
                            + w01 * (c01 & 0xFF) + w11 * (c11 & 0xFF);

                float tFade = Math.Clamp((0.95f - radius) / 0.30f, 0.0f, 1.0f);
                float edgeFade = tFade * tFade * (3.0f - 2.0f * tFade);

                float luminance = 0.299f * sampR + 0.587f * sampG + 0.114f * sampB;
                byte a = (byte)Math.Clamp(sampA * alphaFactor * edgeFade, 0f, 255f);
                byte r = (byte)Math.Clamp((luminance + (sampR - luminance) * vibrance) * 1.05f, 0f, 255f);
                byte g = (byte)Math.Clamp((luminance + (sampG - luminance) * vibrance) * 1.05f, 0f, 255f);
                byte b = (byte)Math.Clamp((luminance + (sampB - luminance) * vibrance) * 1.05f, 0f, 255f);
                pixels[rowOffset + x] = ((uint)a << 24) | ((uint)r << 16) | ((uint)g << 8) | b;
            }
        });
    }

    internal static void ComputeCoverArtJuliaFractalTunnelFrame(
        int width,
        int height,
        uint[] coverPixels,
        int artW,
        int artH,
        double time,
        double rotationAngle,
        float bass,
        float mid,
        float treble,
        int segmentCount,
        uint[] pixels,
        CancellationToken cancellationToken = default)
    {
        if (coverPixels.Length == 0 || width <= 0 || height <= 0 ||
            pixels.Length < width * height)
        {
            return;
        }

        float timeF = (float)time;
        float tunnelSpeed = 0.46f + bass * 0.37f;
        float tunnelDepthOffset = timeF * tunnelSpeed;

        float wave1 = MathF.Cos(0.39f * timeF + bass * 1.26f);
        float wave2 = MathF.Sin(0.61f * timeF + mid * 1.58f);
        float cr = -0.735f + 0.012f * wave1;
        float ci = 0.210f + 0.012f * wave2;

        float segmentAngle = (2.0f * MathF.PI) / Math.Max(2, segmentCount);
        float invSegmentAngle = 1.0f / segmentAngle;
        float rotRad = (float)(rotationAngle * Math.PI / 180.0);
        float invHalfW = 1.0f / (width * 0.5f);
        float invHalfH = 1.0f / (height * 0.5f);

        const float distortionStrength = 0.055f;
        float vibrance = 1.10f + mid * 0.16f;
        float alphaFactor = 0.48f * (0.85f + bass * 0.21f);

        Parallel.For(0, height, (y, loopState) =>
        {
            if (cancellationToken.IsCancellationRequested)
            {
                loopState.Stop();
                return;
            }

            float ny = (y - height * 0.5f) * invHalfH;
            float nySq = ny * ny;
            int rowOffset = y * width;

            for (int x = 0; x < width; x++)
            {
                if ((x & 63) == 0 && cancellationToken.IsCancellationRequested)
                {
                    loopState.Stop();
                    return;
                }

                float nx = (x - width * 0.5f) * invHalfW;
                float nxAspect = (x - width * 0.5f) * invHalfH;

                float radius = MathF.Sqrt(nx * nx + nySq);
                float angle = MathF.Atan2(ny, nxAspect) + rotRad;

                float rawFold = angle * invSegmentAngle;
                rawFold -= MathF.Floor(rawFold);
                float foldedAngle = MathF.Abs(rawFold - 0.5f) * segmentAngle;

                float tunnelDepth = 1.0f / (radius + 0.075f) + tunnelDepthOffset;

                float zr0 = (tunnelDepth * MathF.Cos(foldedAngle)) * 0.30f;
                float zi0 = (tunnelDepth * MathF.Sin(foldedAngle)) * 0.30f;

                float zr1 = zr0 * zr0 - zi0 * zi0 + cr;
                float zi1 = 2.0f * zr0 * zi0 + ci;

                float finalZr = zr0 + distortionStrength * (zr1 - zr0);
                float finalZi = zi0 + distortionStrength * (zi1 - zi0);

                float distFractal = MathF.Sqrt(finalZr * finalZr + finalZi * finalZi);
                float angleFractal = MathF.Atan2(finalZi, finalZr);

                float rawU = MathF.Abs((angleFractal / (MathF.PI * 0.5f)) + (timeF * 0.06f));
                int uInt = (int)rawU;
                float u = (uInt & 1) == 0 ? rawU - uInt : 1.0f - (rawU - uInt);

                float rawV = distFractal * 0.35f - tunnelDepthOffset * 0.45f;
                float absV = MathF.Abs(rawV);
                int vInt = (int)absV;
                float v = (vInt & 1) == 0 ? absV - vInt : 1.0f - (absV - vInt);

                u = Math.Clamp(u, 0.001f, 0.999f);
                v = Math.Clamp(v, 0.001f, 0.999f);

                int texX = (int)(u * artW);
                int texY = (int)(v * artH);
                int texIdx = Math.Clamp(texY * artW + texX, 0, coverPixels.Length - 1);

                uint sampledColor = coverPixels[texIdx];

                float edgeFade = 1.0f;
                if (radius > 0.60f)
                {
                    float tFade = Math.Clamp((0.95f - radius) / (0.95f - 0.60f), 0.0f, 1.0f);
                    edgeFade = tFade * tFade * (3.0f - 2.0f * tFade);
                }

                float centerFade = Math.Clamp(radius / 0.08f, 0.25f, 1.0f);

                byte origA = (byte)((sampledColor >> 24) & 0xFF);
                byte origR = (byte)((sampledColor >> 16) & 0xFF);
                byte origG = (byte)((sampledColor >> 8) & 0xFF);
                byte origB = (byte)(sampledColor & 0xFF);

                float luminance = 0.299f * origR + 0.587f * origG + 0.114f * origB;
                byte r = (byte)Math.Clamp(luminance + (origR - luminance) * vibrance, 0f, 255f);
                byte g = (byte)Math.Clamp(luminance + (origG - luminance) * vibrance, 0f, 255f);
                byte b = (byte)Math.Clamp(luminance + (origB - luminance) * vibrance, 0f, 255f);

                byte a = (byte)(origA * alphaFactor * edgeFade * centerFade);
                pixels[rowOffset + x] = ((uint)a << 24) | ((uint)r << 16) | ((uint)g << 8) | b;
            }
        });
    }

    private static void DrawAlchemyGeometry(
        DrawingContext dc,
        Point center,
        double radius,
        int segmentCount,
        MediaBackdropStyleService.BackdropColors colors,
        MediaBackdropSurface surface)
    {
        double segmentAngle = 360.0 / segmentCount;
        double minimumDimension = Math.Min(
            Math.Max(1, center.X * 2),
            Math.Max(1, center.Y * 2));
        double rayThickness = Math.Max(
            surface == MediaBackdropSurface.Taskbar ? 0.6 : 0.8,
            minimumDimension / 420.0);
        double ringThickness = Math.Max(0.5, rayThickness * 0.7);

        for (int index = 0; index < segmentCount; index++)
        {
            double mainAngle = -90 + (index * segmentAngle);
            Color startColor = (index & 1) == 0 ? colors.Accent : colors.Secondary;
            Color endColor = (index & 1) == 0 ? colors.Secondary : colors.Accent;

            var rayBrush = new LinearGradientBrush(
                WithAlpha(startColor, 119),
                WithAlpha(endColor, 17),
                mainAngle);
            rayBrush.Freeze();
            var rayPen = new Pen(rayBrush, rayThickness);
            rayPen.Freeze();

            dc.DrawLine(
                rayPen,
                center,
                PointOnCircle(center, radius * 0.96, mainAngle));

            double halfAngle = mainAngle + (segmentAngle * 0.5);
            var subRayBrush = new LinearGradientBrush(
                WithAlpha(colors.Primary, 70),
                WithAlpha(colors.Accent, 9),
                halfAngle);
            subRayBrush.Freeze();
            var subRayPen = new Pen(subRayBrush, rayThickness * 0.65);
            subRayPen.Freeze();

            dc.DrawLine(
                subRayPen,
                PointOnCircle(center, radius * 0.15, halfAngle),
                PointOnCircle(center, radius * 0.88, halfAngle));
        }

        double[] ringScales = [0.18, 0.34, 0.56, 0.82];
        for (int ringIndex = 0; ringIndex < ringScales.Length; ringIndex++)
        {
            Color color = (ringIndex & 1) == 0 ? colors.Secondary : colors.Accent;
            var ringBrush = new SolidColorBrush(WithAlpha(
                color,
                (byte)(95 - (ringIndex * 14))));
            ringBrush.Freeze();
            var ringPen = new Pen(ringBrush, ringThickness);
            ringPen.Freeze();

            bool isStarRing = (ringIndex & 1) == 0;
            var polygon = new StreamGeometry();
            using (StreamGeometryContext context = polygon.Open())
            {
                int pointCount = isStarRing ? segmentCount * 2 : segmentCount;
                double stepAngle = 360.0 / pointCount;

                for (int index = 0; index < pointCount; index++)
                {
                    double angularOffset = (ringIndex & 1) == 0 ? 0 : segmentAngle * 0.5;
                    double currentRadius = radius * ringScales[ringIndex];

                    if (isStarRing && (index & 1) == 1)
                    {
                        currentRadius *= 0.68;
                    }

                    Point point = PointOnCircle(
                        center,
                        currentRadius,
                        -90 + angularOffset + (index * stepAngle));

                    if (index == 0)
                    {
                        context.BeginFigure(
                            point,
                            isFilled: false,
                            isClosed: true);
                    }
                    else
                    {
                        context.LineTo(
                            point,
                            isStroked: true,
                            isSmoothJoin: false);
                    }
                }
            }
            polygon.Freeze();
            dc.DrawGeometry(null, ringPen, polygon);
        }

        DrawRadialGlow(
            dc,
            center,
            minimumDimension * 0.12,
            minimumDimension * 0.12,
            colors.Accent,
            105,
            36);

        var coreBrush = new SolidColorBrush(WithAlpha(colors.Secondary, 115));
        coreBrush.Freeze();
        dc.DrawEllipse(
            coreBrush,
            null,
            center,
            Math.Max(2, minimumDimension * 0.012),
            Math.Max(2, minimumDimension * 0.012));
    }

    private static Point PointOnCircle(
        Point center,
        double radius,
        double angleDegrees)
    {
        double angleRadians = angleDegrees * Math.PI / 180.0;
        return new Point(
            center.X + (Math.Cos(angleRadians) * radius),
            center.Y + (Math.Sin(angleRadians) * radius));
    }

    private static void DrawRadialGlow(DrawingContext dc, Point center, double radiusX, double radiusY, Color color, byte centerAlpha, byte midAlpha)
    {
        var brush = new RadialGradientBrush
        {
            Center = new Point(0.5, 0.5),
            GradientOrigin = new Point(0.5, 0.5),
            RadiusX = 0.5,
            RadiusY = 0.5
        };
        brush.GradientStops.Add(new GradientStop(WithAlpha(color, centerAlpha), 0.0));
        brush.GradientStops.Add(new GradientStop(WithAlpha(color, midAlpha), 0.58));
        brush.GradientStops.Add(new GradientStop(WithAlpha(color, 0), 1.0));
        brush.Freeze();

        dc.DrawEllipse(brush, null, center, radiusX, radiusY);
    }

    private static Color WithAlpha(Color color, byte alpha)
        => Color.FromArgb(alpha, color.R, color.G, color.B);
}
