// SPDX-License-Identifier: GPL-3.0-only
global using JsonRequired = System.Text.Json.Serialization.JsonRequiredAttribute;
global using StateJsonException = System.Text.Json.JsonException;
global using RoomCertificate = System.Security.Cryptography.X509Certificates.X509Certificate2;
using System.Text.Json;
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
public static partial class Transport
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

    internal static string NewCode() => RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
    internal static async Task<Stream> Accept(TcpClient tcp, RoomCertificate certificate, CancellationToken ct)
    {
        var tls = new SslStream(tcp.GetStream());
        try
        {
            await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
            {
                ServerCertificate = certificate,
                AllowRenegotiation = false,
                EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13
            }, ct).ConfigureAwait(false);
            if (!IsSecure(tls))
                throw new AuthenticationException("TLS required");
            return tls;
        }
        catch { tls.Dispose(); throw; }
    }
}

internal static class Codec
{
    static readonly JsonSerializerOptions frame = new() { MaxDepth = 7 };
    public static T? Decode<T>(byte[] raw, bool wire) => JsonSerializer.Deserialize<T>(raw, wire ? frame : null);
    public static byte[] Encode<T>(T data, bool wire) => JsonSerializer.SerializeToUtf8Bytes(data, wire ? frame : null);
    public static void Publish(string temp, string path) => File.Move(temp, path, true);
}
