using System.Runtime.InteropServices.WindowsRuntime;
using WinGSMTC = global::Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using WinSession = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using WinCurrentSessionChangedEventArgs = Windows.Media.Control.CurrentSessionChangedEventArgs;
using WinMediaPropertiesChangedEventArgs = Windows.Media.Control.MediaPropertiesChangedEventArgs;
using Windows.Foundation;

namespace AudioStreamer.Audio;

/// <summary>
/// Polls/observes the currently playing system media session (Windows GSMTC).
/// SoC: metadata only (no UI, no streaming).
/// </summary>
public sealed class MediaMetadataService : IAsyncDisposable
{
    private WinGSMTC? _manager;
    private WinSession? _current;
    private bool _initialized;

    public event EventHandler<NowPlayingChangedEventArgs>? NowPlayingChanged;

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        if (_initialized) return;
        _initialized = true;

        _manager = await WinGSMTC.RequestAsync();
        _manager.CurrentSessionChanged += Manager_CurrentSessionChanged;

        HookToSession(_manager.GetCurrentSession());

        // Emit initial value (best effort).
        _ = Task.Run(async () =>
        {
            var np = await GetNowPlayingAsync(ct).ConfigureAwait(false);
            NowPlayingChanged?.Invoke(this, new NowPlayingChangedEventArgs(np.Artist, np.Title));
        }, ct);
    }

    public async Task<(string Artist, string Title)> GetNowPlayingAsync(CancellationToken ct = default)
    {
        if (!_initialized)
            await InitializeAsync(ct).ConfigureAwait(false);

        var session = _current;
        if (session is null)
            return Defaults;

        try
        {
            var props = await session.TryGetMediaPropertiesAsync();
            ct.ThrowIfCancellationRequested();

            var artist = (props?.Artist ?? string.Empty).Trim();
            var title = (props?.Title ?? string.Empty).Trim();

            if (string.IsNullOrWhiteSpace(artist) && string.IsNullOrWhiteSpace(title))
                return Defaults;

            return (string.IsNullOrWhiteSpace(artist) ? Defaults.Artist : artist,
                    string.IsNullOrWhiteSpace(title) ? Defaults.Title : title);
        }
        catch
        {
            return Defaults;
        }
    }

    private void Manager_CurrentSessionChanged(WinGSMTC sender, WinCurrentSessionChangedEventArgs args)
        => HookToSession(sender.GetCurrentSession());

    private void HookToSession(WinSession? session)
    {
        if (ReferenceEquals(_current, session)) return;

        if (_current is not null)
            _current.MediaPropertiesChanged -= Current_MediaPropertiesChanged;

        _current = session;

        if (_current is not null)
            _current.MediaPropertiesChanged += Current_MediaPropertiesChanged;
    }

    private async void Current_MediaPropertiesChanged(WinSession sender, WinMediaPropertiesChangedEventArgs args)
    {
        var np = await GetNowPlayingAsync().ConfigureAwait(false);
        NowPlayingChanged?.Invoke(this, new NowPlayingChangedEventArgs(np.Artist, np.Title));
    }

    private static readonly (string Artist, string Title) Defaults = ("Your played Music", "");

    public async ValueTask DisposeAsync()
    {
        if (_manager is not null)
            _manager.CurrentSessionChanged -= Manager_CurrentSessionChanged;

        if (_current is not null)
            _current.MediaPropertiesChanged -= Current_MediaPropertiesChanged;

        _current = null;
        _manager = null;

        await Task.CompletedTask;
    }
}

public sealed class NowPlayingChangedEventArgs : EventArgs
{
    public NowPlayingChangedEventArgs(string artist, string title)
    {
        Artist = artist;
        Title = title;
    }

    public string Artist { get; }
    public string Title { get; }
}
