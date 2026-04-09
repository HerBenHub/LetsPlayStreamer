using NAudio.Lame;
using NAudio.Wave;
using AudioStreamer.Interfaces;
using System.IO;
using System;

namespace AudioStreamer.Audio;

public class LameMp3Encoder : IAudioEncoder
{
    private readonly MemoryStream _outputStream;
    private readonly LameMP3FileWriter _writer;

    public LameMp3Encoder(WaveFormat format, int bitrateKbps = 192)
    {
        _outputStream = new MemoryStream();

        // Egyetlen, folyamatos kódolót hozunk létre.
        // Nem adunk hozzá felesleges fájl-fejléceket, csak a nyers audiót.
        _writer = new LameMP3FileWriter(_outputStream, format, bitrateKbps);
    }

    public byte[] Encode(byte[] pcmData, int bytesRecorded)
    {
        if (bytesRecorded == 0) return Array.Empty<byte>();

        long startPos = _outputStream.Position;

        // Betoljuk a nyers WASAPI hangot a kódolóba
        _writer.Write(pcmData, 0, bytesRecorded);

        // TÖRÖLTÜK A FLUSH-T! Hagyjuk, hogy a LAME magától adagolja a frame-eket.

        long currentPos = _outputStream.Position;
        int newBytesCount = (int)(currentPos - startPos);

        // Ha még nem gyűlt össze egy teljes MP3 frame-nyi adat, várunk a következő körre
        if (newBytesCount == 0) return Array.Empty<byte>();

        byte[] buffer = new byte[newBytesCount];
        _outputStream.Position = startPos;
        _outputStream.Read(buffer, 0, newBytesCount);

        // Visszaállítjuk a pozíciót a stream végére
        _outputStream.Position = currentPos;

        return buffer;
    }

    public void Dispose()
    {
        _writer?.Dispose();
        _outputStream?.Dispose();
    }
}