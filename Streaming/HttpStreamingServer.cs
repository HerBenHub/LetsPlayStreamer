using AudioStreamer.Interfaces;
using System.Collections.Concurrent;
using System.Net;
using System.Text;

namespace AudioStreamer.Streaming;

/// <summary>
/// Minimal HTTP streaming server based on <see cref="HttpListener"/>.
/// Clients connect to /stream.mp3 and receive an endless audio/mpeg stream.
/// Responsible only for HTTP client management and broadcasting bytes.
/// </summary>
public sealed class HttpStreamingServer : IStreamingServer
{
    private const int IcyMetaInt = 16000;

    private readonly HttpListener _listener = new();
    private readonly ConcurrentDictionary<Guid, ClientConnection> _clients = new();
    private CancellationTokenSource? _cts;
    private Task? _acceptLoop;
    private bool _disposed;

    private volatile string _currentMetadata = "Averis Streamer - Élő adás";

    public void UpdateMetadata(string newInfo)
    {
        var value = (newInfo ?? string.Empty).Trim();
        _currentMetadata = string.IsNullOrWhiteSpace(value) ? "Averis Streamer - Élő adás" : value;
    }

    public void Start(string url)
    {
        if (_listener.IsListening) return;

        // A HttpListener egyetlen szabálya: a címnek perjelel (/) kell végződnie.
        // Nem használunk Uri osztályt, mert az nem bírja a '+' és '*' karaktereket.
        var prefix = url.EndsWith('/') ? url : url + "/";

        _listener.Prefixes.Clear();
        _listener.Prefixes.Add(prefix);

        _cts = new CancellationTokenSource();
        _listener.Start();
        _acceptLoop = Task.Run(() => AcceptLoopAsync(_cts.Token));
    }

    public void Stop()
    {
        if (!_listener.IsListening) return;

        _cts?.Cancel();

        try { _listener.Stop(); } catch { /* ignore */ }

        foreach (var client in _clients.Values)
            client.Dispose();

        _clients.Clear();
    }

    public void Broadcast(byte[] mp3Data)
    {
        if (mp3Data.Length == 0) return;

        foreach (var kvp in _clients)
        {
            // Non-blocking: enqueue and let per-client writer tasks push data.
            if (!kvp.Value.TryEnqueueAudio(mp3Data))
                RemoveClient(kvp.Key);
        }
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            HttpListenerContext? ctx = null;
            try
            {
                ctx = await _listener.GetContextAsync().ConfigureAwait(false);
            }
            catch (ObjectDisposedException) { break; }
            catch (HttpListenerException) { break; }
            catch
            {
                // Continue accepting to keep server alive on transient failures.
                await Task.Delay(100, ct).ConfigureAwait(false);
                continue;
            }

            _ = Task.Run(() => HandleContextAsync(ctx, ct), ct);
        }
    }

    private async Task HandleContextAsync(HttpListenerContext ctx, CancellationToken ct)
    {
        var requestPath = ctx.Request.Url?.AbsolutePath ?? string.Empty;
        if (!requestPath.Equals("/stream.mp3", StringComparison.OrdinalIgnoreCase))
        {
            ctx.Response.StatusCode = 404;
            ctx.Response.Close();
            return;
        }

        try
        {
            // SoundBridge: HTTP/1.0 + no chunked.
            ctx.Response.ProtocolVersion = new Version(1, 0);
            ctx.Response.StatusCode = 200;
            ctx.Response.ContentType = "audio/mpeg";
            ctx.Response.Headers["Cache-Control"] = "no-cache";
            ctx.Response.Headers["Connection"] = "close";

            // ICY metadata support
            ctx.Response.Headers["icy-metaint"] = IcyMetaInt.ToString();
            ctx.Response.Headers["icy-name"] = "Averis Streamer";

            var id = Guid.NewGuid();
            var client = new ClientConnection(ctx, () => _currentMetadata);
            _clients.TryAdd(id, client);

            try
            {
                await client.RunAsync(ct).ConfigureAwait(false);
            }
            finally
            {
                RemoveClient(id);
            }
        }
        catch
        {
            try { ctx.Response.Close(); } catch { }
        }
    }

    private void RemoveClient(Guid id)
    {
        if (_clients.TryRemove(id, out var client))
            client.Dispose();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        Stop();
        _listener.Close();
        _cts?.Dispose();
    }

    private sealed class ClientConnection : IDisposable
    {
        private readonly HttpListenerContext _ctx;
        private readonly BlockingCollection<byte[]> _queue = new(new ConcurrentQueue<byte[]>());
        private readonly Func<string> _getMetadata;
        private bool _disposed;

        private int _bytesUntilMeta = IcyMetaInt;

        public ClientConnection(HttpListenerContext ctx, Func<string> getMetadata)
        {
            _ctx = ctx;
            _getMetadata = getMetadata;
        }

        public bool TryEnqueueAudio(byte[] data)
        {
            if (_queue.IsAddingCompleted) return false;

            // Copy to avoid retaining the caller buffer.
            var copy = new byte[data.Length];
            Buffer.BlockCopy(data, 0, copy, 0, data.Length);

            try
            {
                _queue.Add(copy);
                return true;
            }
            catch { return false; }
        }

        public async Task RunAsync(CancellationToken ct)
        {
            // Writer loop: write queued chunks to client output.
            // Insert ICY metadata blocks every IcyMetaInt bytes.
            try
            {
                foreach (var chunk in _queue.GetConsumingEnumerable(ct))
                {
                    await WriteWithIcyMetadataAsync(chunk, ct).ConfigureAwait(false);
                    await _ctx.Response.OutputStream.FlushAsync(ct).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) { }
            catch (HttpListenerException) { }
            catch (IOException) { }
            catch { }
        }

        private async Task WriteWithIcyMetadataAsync(byte[] audio, CancellationToken ct)
        {
            var offset = 0;
            while (offset < audio.Length)
            {
                var toWrite = Math.Min(_bytesUntilMeta, audio.Length - offset);
                if (toWrite > 0)
                {
                    await _ctx.Response.OutputStream.WriteAsync(audio.AsMemory(offset, toWrite), ct).ConfigureAwait(false);
                    offset += toWrite;
                    _bytesUntilMeta -= toWrite;
                }

                if (_bytesUntilMeta == 0)
                {
                    var meta = BuildIcyMetadataBlock(_getMetadata());
                    await _ctx.Response.OutputStream.WriteAsync(meta, ct).ConfigureAwait(false);
                    _bytesUntilMeta = IcyMetaInt;
                }
            }
        }

        private static byte[] BuildIcyMetadataBlock(string info)
        {
            // StreamTitle='Előadó - Cím';
            var safe = (info ?? string.Empty).Replace("'", "");
            var text = $"StreamTitle='{safe}';";

            // ICY typically expects ISO-8859-1, but most clients handle UTF-8.
            var payload = Encoding.UTF8.GetBytes(text);

            var blocks = (int)Math.Ceiling(payload.Length / 16.0);
            if (blocks == 0)
                return new byte[] { 0 };

            var totalBytes = blocks * 16;
            var result = new byte[1 + totalBytes];
            result[0] = (byte)blocks;
            Buffer.BlockCopy(payload, 0, result, 1, payload.Length);
            // rest is already \0
            return result;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _queue.CompleteAdding();
            _queue.Dispose();

            try { _ctx.Response.OutputStream.Close(); } catch { }
            try { _ctx.Response.Close(); } catch { }
        }
    }
}