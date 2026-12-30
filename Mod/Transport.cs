// SPDX-License-Identifier: GPL-3.0-only
using System.Net;
using System.Net.Sockets;
namespace Island;

public static partial class Transport
{
    public static string ShortCode(string? fingerprint) => fingerprint is { Length: 64 } ?
        string.Join(" ", Enumerable.Range(0, 4).Select(i => fingerprint.Substring(4 * i, 4))) : "";
}

// A bounded per-address counter. Unauthenticated failures never consume room seats.
public sealed class LoginLimit
{
    readonly Dictionary<IPAddress, (long Until, int Misses)> attempts = new();
    public void Check(IPAddress ip, bool correct, long now)
    {
        lock (attempts)
        {
            attempts.TryGetValue(ip, out var old);
            if (old.Until <= now)
                old = (now + 30000, 0);
            if (old.Misses >= 5)
                throw new Refused("Try again in 30s");
            if (correct)
            {
                attempts.Remove(ip);
                return;
            }
            if (attempts.Count >= 128 && !attempts.ContainsKey(ip))
            {
                foreach (var entry in attempts.Where(p => p.Value.Until <= now).ToArray())
                    attempts.Remove(entry.Key);
                if (attempts.Count >= 128)
                    throw new Refused("Try again in 30s");
            }
            attempts[ip] = (old.Until, old.Misses + 1);
            throw new Refused("Wrong code");
        }
    }
}

public sealed partial class Peer
{
    volatile string? trusted, presented;
    readonly TaskCompletionSource<string> confirmation = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public string Verification => Transport.ShortCode(presented);
    public bool Confirm(string displayed)
    {
        string? pending = presented;
        return pending != null && displayed == Transport.ShortCode(pending) && confirmation.TrySetResult(pending);
    }
    async Task<Stream?> ConnectSecure(TcpClient client, CancellationToken token)
    {
        string? candidate = null;
        using var handshake = CancellationTokenSource.CreateLinkedTokenSource(token);
        handshake.CancelAfter(8000);
        try
        {
            return await Transport.Connect(client, trusted, hash => candidate = hash, handshake.Token).ConfigureAwait(false);
        }
        catch (Exception) when (candidate != null && !token.IsCancellationRequested)
        {
            if (trusted != null)
            {
                if (trusted != candidate)
                    throw new Refused("Host identity changed");
                throw;
            }
            client.Dispose();
            presented = candidate;
            status = "Verify host";
            try
            {
                trusted = await confirmation.Task.WaitAsync(TimeSpan.FromSeconds(90), token).ConfigureAwait(false);
            }
            catch (TimeoutException) { throw new Refused("Verification expired"); }
            finally { presented = null; }
            status = "Connecting";
            return null;
        }
    }
}
