using AudioStreamer.Audio;
using AudioStreamer.Interfaces;
using AudioStreamer.Streaming;

// A parancssori argumentum vagy az alapértelmezett URL (a + jel engedi a hálózati elérést)
var streamUrl = args.Length > 0 ? args[0] : "http://+:8081/stream.mp3";

using IAudioCapturer capturer = new WasapiAudioCapturer();
using IAudioEncoder encoder = new LameMp3Encoder(capturer.CaptureFormat, bitrateKbps: 192);
using IStreamingServer server = new HttpStreamingServer();

// Egyetlen, összevont feliratkozás a megfelelő paraméterekkel: pcm (byte[]) és bytesRecorded (int)
//capturer.DataAvailable += (pcm, bytesRecorded) =>
//{
//    try
//    {
//        var mp3 = encoder.Encode(pcm, bytesRecorded);
//        Console.WriteLine($"Rögzítve: {bytesRecorded} bájt -> MP3: {mp3.Length} bájt");

//        if (mp3.Length > 0)
//        {
//            server.Broadcast(mp3);
//        }
//    }
//    catch (Exception ex)
//    {
//        // Ha bármi gond van, kiírjuk pirossal, de a program fut tovább!
//        Console.ForegroundColor = ConsoleColor.Red;
//        Console.WriteLine($"Hiba a kódolásnál: {ex.Message}");
//        Console.ResetColor();
//    }
//};

server.Start(streamUrl);
capturer.StartCapture();

Console.WriteLine("System audio MP3 streaming started.");
Console.WriteLine($"Listening on: {streamUrl}");
Console.WriteLine("Tip: pass a custom URL as the first argument (e.g. http://127.0.0.1:8081/stream.mp3)");
Console.WriteLine("Press ENTER to stop...");
Console.ReadLine();

capturer.StopCapture();
server.Stop();