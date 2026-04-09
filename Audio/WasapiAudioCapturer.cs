using AudioStreamer.Interfaces;
using NAudio.Wave;

namespace AudioStreamer.Audio;

/// <summary>
/// Captures Windows system audio using WASAPI loopback.
/// Produces raw PCM bytes via <see cref="IAudioCapturer.DataAvailable"/>.
/// </summary>
public sealed class WasapiAudioCapturer : IAudioCapturer
{
    private readonly WasapiLoopbackCapture _capture;
    private bool _disposed;

    public event Action<byte[], int>? DataAvailable;

    public WaveFormat CaptureFormat => _capture.WaveFormat;

    public WasapiAudioCapturer()
    {
        _capture = new WasapiLoopbackCapture();
        _capture.DataAvailable += OnDataAvailable;
    }

    public void StartCapture() => _capture.StartRecording();

    public void StopCapture() => _capture.StopRecording();

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        // NAudio reuses the same buffer; copy only the valid bytes.
        if (e.BytesRecorded <= 0) return;

        var buffer = new byte[e.BytesRecorded];
        Buffer.BlockCopy(e.Buffer, 0, buffer, 0, e.BytesRecorded);
        DataAvailable?.Invoke(buffer, e.BytesRecorded);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _capture.DataAvailable -= OnDataAvailable;
        _capture.Dispose();
    }
}
