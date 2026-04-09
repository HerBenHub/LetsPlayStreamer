using NAudio.Wave;

namespace AudioStreamer.Interfaces;

/// <summary>
/// Captures raw PCM audio from the system (e.g., Windows loopback).
/// Separation of concerns: capture only, no encoding/streaming.
/// </summary>
public interface IAudioCapturer : IDisposable
{
    /// <summary>
    /// Raised when PCM bytes are available.
    /// byte[] buffer: raw PCM audio
    /// int bytesRecorded: number of valid bytes in buffer
    /// </summary>
    event Action<byte[], int>? DataAvailable;

    /// <summary>
    /// The capture format of the produced PCM stream.
    /// </summary>
    WaveFormat CaptureFormat { get; }

    void StartCapture();
    void StopCapture();
}
