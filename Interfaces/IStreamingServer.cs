namespace AudioStreamer.Interfaces;

/// <summary>
/// Hosts an HTTP endpoint and continuously broadcasts MP3 bytes to connected clients.
/// Separation of concerns: streaming only, no capture/encoding.
/// </summary>
public interface IStreamingServer : IDisposable
{
    void Start(string url);
    void Stop();

    /// <summary>
    /// Broadcasts MP3 bytes to all currently connected clients.
    /// Implementations should handle slow/disconnected clients and must not throw.
    /// </summary>
    void Broadcast(byte[] mp3Data);

    /// <summary>
    /// Updates the currently advertised stream metadata (e.g. ICY StreamTitle).
    /// Implementations must be thread-safe.
    /// </summary>
    void UpdateMetadata(string newInfo);
}
