namespace AudioStreamer.Interfaces;

/// <summary>
/// Encodes raw PCM audio into a compressed format (MP3).
/// Separation of concerns: encoding only, no capture/streaming.
/// </summary>
public interface IAudioEncoder : IDisposable
{
    /// <summary>
    /// Encodes <paramref name="bytesRecorded"/> bytes from <paramref name="pcmData"/>.
    /// Returns MP3 bytes produced for this chunk.
    /// </summary>
    byte[] Encode(byte[] pcmData, int bytesRecorded);
}
