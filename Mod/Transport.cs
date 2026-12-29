// SPDX-License-Identifier: GPL-3.0-only
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
namespace Island;

// Local rooms have no public DNS name or CA. Each launch creates a fresh identity.
// The first handshake discloses the host certificate only. The joining player must
// compare its short fingerprint with the host screen before a pinned TLS connection
// may transmit a PIN, a player identity, or game data.
public static class Transport
{
    public static X509Certificate2 NewCertificate()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=IslandCoop", key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("islandcoop.local");
        request.CertificateExtensions.Add(names.Build());
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddDays(2));
    }
    public static string Thumbprint(X509Certificate cert) => cert.GetCertHashString(HashAlgorithmName.SHA256);
    public static string ShortCode(string? fingerprint) => fingerprint is { Length: 64 } ?
        $"{fingerprint[..4]} {fingerprint[4..8]} {fingerprint[8..12]} {fingerprint[12..16]}" : "";
    public static bool IsSecure(SslStream stream) => stream.IsAuthenticated && stream.IsEncrypted &&
        stream.SslProtocol is SslProtocols.Tls12 or SslProtocols.Tls13;
    public static async Task<SslStream> Connect(TcpClient client, string? expected, Action<string> seen, CancellationToken ct)
    {
        var tls = new SslStream(client.GetStream(), false, (_, cert, _, _) =>
        {
            if (cert == null)
                return false;
            var identity = Thumbprint(cert);
            seen(identity);
            return expected != null && StringComparer.Ordinal.Equals(identity, expected);
        });
        try
        {
            await tls.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
            {
                TargetHost = "islandcoop.local",
                AllowRenegotiation = false,
                EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13
            }, ct).ConfigureAwait(false);
            if (!IsSecure(tls) || expected == null || tls.RemoteCertificate == null || Thumbprint(tls.RemoteCertificate) != expected)
                throw new AuthenticationException("Unverified room");
            return tls;
        }
        catch { tls.Dispose(); throw; }
    }
}

// A bounded per-address counter. Unauthenticated failures never consume room seats.
public sealed class LoginLimit
{
    readonly Dictionary<IPAddress, (long Until, int Misses)> attempts = new();
    public void Check(IPAddress ip, bool correct, long now)
    {
        lock (attempts)
        {
            var old = attempts.GetValueOrDefault(ip);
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
    async Task<SslStream?> ConnectSecure(TcpClient client, CancellationToken token)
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
