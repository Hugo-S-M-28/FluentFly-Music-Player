using System.Buffers;
using System.IO;
using NAudio.Dsp;
using NAudio.Wave;

namespace FluentFlyoutWPF.Services.Audio;

public sealed class TrackAudioAnalysisService : ITrackAudioAnalysisService
{
    #region FFT Windowing Parameters & Hann Filter Table

    private const int FftSize = 1024;
    private const int HopSize = FftSize / 2;
    private static readonly float[] HannWindow = BuildHannWindow();

    #endregion

    #region Vocal Onset Detection Task Execution

    public Task<double> DetectFirstVocalOnsetAsync(
        string filePath,
        CancellationToken cancellationToken = default) =>
        Task.Run(() => DetectFirstVocalOnset(filePath, cancellationToken), cancellationToken);

    #endregion

    #region Offline Audio Decoding & Spectral Flux FFT Engine

    private static double DetectFirstVocalOnset(
        string filePath,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(filePath))
        {
            return -1;
        }

        float[]? samples = null;
        Complex[]? fft = null;
        float[]? previousMagnitudes = null;
        try
        {
            using var reader = new AudioFileReader(filePath);
            int channels = Math.Max(1, reader.WaveFormat.Channels);
            samples = ArrayPool<float>.Shared.Rent(FftSize * channels);
            fft = ArrayPool<Complex>.Shared.Rent(FftSize);
            previousMagnitudes = ArrayPool<float>.Shared.Rent(FftSize / 2);
            Array.Clear(previousMagnitudes, 0, FftSize / 2);

            double currentTimeMs = 0;
            double msPerHop = HopSize / (double)reader.WaveFormat.SampleRate * 1000.0;
            var fluxPoints = new List<(double Time, double Flux)>(2048);
            double maxFlux = 0;

            while (currentTimeMs <= 30000)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int samplesRead = reader.Read(samples.AsSpan(0, FftSize * channels));
                if (samplesRead <= 0)
                {
                    break;
                }

                for (int sampleIndex = 0; sampleIndex < FftSize; sampleIndex++)
                {
                    float sample = 0;
                    int channelOffset = sampleIndex * channels;
                    for (int channel = 0; channel < channels; channel++)
                    {
                        int index = channelOffset + channel;
                        if (index < samplesRead)
                        {
                            sample += samples[index];
                        }
                    }

                    fft[sampleIndex].X = sample / channels * HannWindow[sampleIndex];
                    fft[sampleIndex].Y = 0;
                }

                FastFourierTransform.FFT(true, 10, fft);
                double currentFlux = 0;
                for (int index = 0; index < FftSize / 2; index++)
                {
                    float magnitude = MathF.Sqrt(
                        fft[index].X * fft[index].X +
                        fft[index].Y * fft[index].Y);
                    double frequency = index * (double)reader.WaveFormat.SampleRate / FftSize;
                    if (frequency is >= 300 and <= 3500)
                    {
                        float difference = magnitude - previousMagnitudes[index];
                        if (difference > 0)
                        {
                            currentFlux += difference;
                        }
                    }
                    previousMagnitudes[index] = magnitude;
                }

                fluxPoints.Add((currentTimeMs, currentFlux));
                maxFlux = Math.Max(maxFlux, currentFlux);
                currentTimeMs += msPerHop;
                reader.Position = Math.Max(
                    0,
                    reader.Position - ((FftSize - HopSize) * reader.WaveFormat.BlockAlign));
            }

            double threshold = maxFlux * 0.25;
            int consecutive = 0;
            foreach ((double time, double flux) in fluxPoints)
            {
                consecutive = flux > threshold ? consecutive + 1 : 0;
                if (consecutive >= 3)
                {
                    return Math.Max(0, time - (consecutive * msPerHop));
                }
            }

            return -1;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return -1;
        }
        finally
        {
            if (samples != null)
            {
                ArrayPool<float>.Shared.Return(samples);
            }
            if (fft != null)
            {
                ArrayPool<Complex>.Shared.Return(fft);
            }
            if (previousMagnitudes != null)
            {
                ArrayPool<float>.Shared.Return(previousMagnitudes, clearArray: true);
            }
        }
    }

    #endregion

    #region Hann Window Math Helper

    private static float[] BuildHannWindow()
    {
        var window = new float[FftSize];
        for (int index = 0; index < window.Length; index++)
        {
            window[index] = (float)(0.5 * (1.0 - Math.Cos(
                2.0 * Math.PI * index / (FftSize - 1))));
        }
        return window;
    }

    #endregion
}
