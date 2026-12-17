using System.Globalization;
using System.Net.Sockets;
using System.Text;
using GovUK.Dfe.ClamAV.Models;

namespace GovUK.Dfe.ClamAV.Services;

/// <summary>
/// Reads the virus definitions clamd is using (its <c>VERSION</c> answer) for <c>/healthz</c>.
/// Cached, time-limited and never throws: the health endpoint backs the container's HEALTHCHECK,
/// so a slow or restarting clamd must not fail it. Without an answer the definitions are just left out.
/// </summary>
public interface IVirusDefinitionsReader
{
    Task<VirusDefinitions?> GetAsync(CancellationToken cancellationToken);
}

public sealed class VirusDefinitionsReader(IConfiguration config, TimeProvider clock, ILogger<VirusDefinitionsReader> logger) : IVirusDefinitionsReader
{
    public static readonly TimeSpan CacheFor = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(2);

    private readonly string _host = config["CLAMD_HOST"] ?? "127.0.0.1";
    private readonly int _port = int.TryParse(config["CLAMD_PORT"], out var p) ? p : 3310;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private (VirusDefinitions? Value, DateTimeOffset ReadAt)? _cached;

    public async Task<VirusDefinitions?> GetAsync(CancellationToken cancellationToken)
    {
        if (_cached is { } hit && clock.GetUtcNow() - hit.ReadAt < CacheFor) return hit.Value;
        if (!await _gate.WaitAsync(Timeout, cancellationToken)) return _cached?.Value;
        try
        {
            if (_cached is { } again && clock.GetUtcNow() - again.ReadAt < CacheFor) return again.Value;
            var value = Parse(await ReadVersionAsync(cancellationToken));
            _cached = (value, clock.GetUtcNow());
            return value;
        }
        catch (Exception ex) when (ex is SocketException or IOException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "clamd did not give its version for /healthz");
            // Keep the last good answer for a minute rather than asking clamd on every probe while it is down.
            _cached = (_cached?.Value, clock.GetUtcNow() - CacheFor + TimeSpan.FromMinutes(1));
            return _cached.Value.Value;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<string> ReadVersionAsync(CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        using var client = new TcpClient();
        await client.ConnectAsync(_host, _port, timeout.Token);
        await using var stream = client.GetStream();
        await stream.WriteAsync("VERSION\n"u8.ToArray(), timeout.Token);
        var buffer = new byte[512];
        var read = await stream.ReadAsync(buffer, timeout.Token);
        return Encoding.ASCII.GetString(buffer, 0, read).Trim();
    }

    /// <summary>Parses clamd's <c>ClamAV 1.4.1/27500/Tue Dec 16 08:30:00 2026</c>. Null when it is not in that form.</summary>
    public static VirusDefinitions? Parse(string? version)
    {
        if (string.IsNullOrWhiteSpace(version)) return null;
        var parts = version.Trim().TrimEnd('\0').Split('/', 3);
        var engine = parts[0].StartsWith("ClamAV ", StringComparison.OrdinalIgnoreCase) ? parts[0][7..].Trim() : parts[0].Trim();
        if (parts.Length < 3) return new VirusDefinitions { EngineVersion = engine };

        DateTimeOffset? published = null;
        // "Wed Dec 16 08:30:00 2026": skip the weekday, so a mismatched one never loses the date.
        var tokens = parts[2].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var text = string.Join(' ', tokens.Length == 5 ? tokens[1..] : tokens);
        if (DateTime.TryParseExact(text, "MMM d HH:mm:ss yyyy", CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var at))
            published = new DateTimeOffset(at, TimeSpan.Zero);

        return new VirusDefinitions { EngineVersion = engine, SignatureVersion = parts[1].Trim(), SignatureDate = published };
    }
}
