# AudioStreamer

A simple, Separation of Concerns (SoC) based **Windows system-audio (WASAPI loopback) → MP3 → HTTP stream** project.

The solution contains two projects:

- `AudioStreamer` (library/console components)
  - `WasapiAudioCapturer`: captures system audio (PCM)
  - `LameMp3Encoder`: real-time MP3 encoding
  - `HttpStreamingServer`: HTTP server + client management with **ICY/Shoutcast metadata** support
  - `MediaMetadataService`: **Now Playing (Artist/Title)** via Windows GSMTC (`GlobalSystemMediaTransportControlsSessionManager`)

- `Let's Stream - Player` (WinForms UI)
  - Start/Stop controls
  - Scrolling "Now Playing" text (marquee)
  - **Spectrum Analyzer** (real-time FFT visualization)

## Key features

- HTTP MP3 stream endpoint: `http://<host>:8081/stream.mp3`
- Multiple clients supported (e.g. VLC, browser, network players)
- **ICY metadata** (SoundBridge compatible)
  - `icy-metaint: 16000`
  - metadata block format: `StreamTitle='Artist - Title';`
- Automatic metadata updates from the currently playing Windows media session (e.g. YouTube in a browser)
- WinForms spectrum visualization (32 bands)

## Requirements

- Windows 10/11
- .NET 9 SDK
- The `AudioStreamer` project targets Windows (`net9.0-windows...`) due to WinRT/GSMTC APIs.

## Usage (WinForms)

1. Start the `Let's Stream - Player` project.
2. Click `Start`.
3. Open the stream from a client:
   - VLC: `Media -> Open Network Stream...` → `http://<IP>:8081/stream.mp3`
   - SoundBridge: add the same URL as a network radio station

Click `Stop` to stop capturing and shut down the server.

## Usage (console / AudioStreamer)

`AudioStreamer` also contains a simple `Program.cs` example that starts encoding and hosting the server.
Default URL (can be overridden via command-line argument): `http://+:8081/stream.mp3`

## Troubleshooting

- If the server fails to start, the port/prefix may already be in use by another process. Try a different port.
- Using `http://+:PORT/` on Windows may require an URL reservation (admin / URL ACL via `netsh http add urlacl ...`).

## License

The repository license is defined by the license file in the project root (if present).