// SPDX-License-Identifier: GPL-3.0-only
using System.Net.Sockets;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Asn1.X9;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Operators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Math;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.Tls;
using Org.BouncyCastle.Tls.Crypto;
using Org.BouncyCastle.Tls.Crypto.Impl.BC;
using Org.BouncyCastle.X509;
using Certificate = Org.BouncyCastle.Tls.Certificate;
namespace Island;

// Unity Mono lacks the .NET 8 certificate and TLS APIs. Use the managed
// Bouncy Castle TLS stack on the desktop, including under Proton. The room
// identity and user confirmation have exactly the same meaning on both ends.
internal sealed class RoomCertificate : IDisposable
{
    internal readonly byte[] Der;
    AsymmetricKeyParameter? key;
    internal AsymmetricKeyParameter Key => key ?? throw new ObjectDisposedException(nameof(RoomCertificate));

    internal RoomCertificate()
    {
        var random = new SecureRandom();
        var generator = new ECKeyPairGenerator("ECDSA");
        generator.Init(new ECKeyGenerationParameters(X9ObjectIdentifiers.Prime256v1, random));
        var pair = generator.GenerateKeyPair();
        key = pair.Private;
        var name = new X509Name("CN=IslandCoop");
        var cert = new X509V3CertificateGenerator();
        cert.SetSerialNumber(new BigInteger(128, random).Add(BigInteger.One));
        cert.SetSubjectDN(name);
        cert.SetIssuerDN(name);
        cert.SetNotBefore(DateTime.UtcNow.AddMinutes(-5));
        cert.SetNotAfter(DateTime.UtcNow.AddDays(2));
        cert.SetPublicKey(pair.Public);
        cert.AddExtension(X509Extensions.BasicConstraints, true, new BasicConstraints(false));
        cert.AddExtension(X509Extensions.KeyUsage, true, new KeyUsage(KeyUsage.DigitalSignature));
        cert.AddExtension(X509Extensions.SubjectAlternativeName, false,
            new GeneralNames(new GeneralName(GeneralName.DnsName, "islandcoop.local")));
        Der = cert.Generate(new Asn1SignatureFactory("SHA256WITHECDSA", key, random)).GetEncoded();
    }

    public void Dispose() => key = null;
}

public static partial class Transport
{
    internal static string NewCode() => new SecureRandom().Next(100000, 1000000)
        .ToString(System.Globalization.CultureInfo.InvariantCulture);
    internal static RoomCertificate NewCertificate() => new();
    internal static string Thumbprint(RoomCertificate cert) => Compat.Digest(cert.Der);

    static int[] Suites() => new[]
    {
        CipherSuite.TLS_AES_128_GCM_SHA256,
        CipherSuite.TLS_AES_256_GCM_SHA384,
        CipherSuite.TLS_ECDHE_ECDSA_WITH_AES_128_GCM_SHA256,
        CipherSuite.TLS_ECDHE_ECDSA_WITH_AES_256_GCM_SHA384
    };

    sealed class Host(RoomCertificate room) : DefaultTlsServer(new BcTlsCrypto())
    {
        protected override int[] GetSupportedCipherSuites() => Suites();
        public override TlsCredentials GetCredentials()
        {
            var leaf = Crypto.CreateCertificate(room.Der);
            var chain = TlsUtilities.IsTlsV13(m_context)
                ? new Certificate(Array.Empty<byte>(), new[] { new CertificateEntry(leaf, null) })
                : new Certificate(new[] { leaf });
            return new BcDefaultTlsCredentialedSigner(new TlsCryptoParameters(m_context), (BcTlsCrypto)Crypto,
                room.Key, chain, SignatureAndHashAlgorithm.GetInstance(HashAlgorithm.sha256, SignatureAlgorithm.ecdsa));
        }
    }

    sealed class Guest(string? expected, Action<string> seen) : DefaultTlsClient(new BcTlsCrypto()), TlsAuthentication
    {
        internal bool Pinned { get; private set; }
        protected override int[] GetSupportedCipherSuites() => Suites();
        public override TlsAuthentication GetAuthentication() => this;
        public TlsCredentials? GetClientCredentials(CertificateRequest request) => null;
        public void NotifyServerCertificate(TlsServerCertificate server)
        {
            if (server.Certificate.IsEmpty)
                throw new TlsFatalAlert(AlertDescription.bad_certificate);
            string identity = Compat.Digest(server.Certificate.GetCertificateAt(0).GetEncoded());
            seen(identity);
            if (expected == null || !StringComparer.Ordinal.Equals(identity, expected))
                throw new TlsFatalAlert(AlertDescription.certificate_unknown);
            Pinned = true;
        }
    }

    // Blocking handshakes must never stall the Unity or listener thread. Closing
    // the socket also interrupts Mono reads that ignore cancellation tokens.
    internal static Task<Stream> Accept(TcpClient tcp, RoomCertificate certificate, CancellationToken ct) =>
        Task.Run(() =>
        {
            using var abort = ct.Register(tcp.Close);
            var tls = new TlsServerProtocol(tcp.GetStream());
            tls.Accept(new Host(certificate));
            if (!tls.IsConnected)
                throw new IOException("TLS handshake failed");
            return tls.Stream;
        }, ct);

    public static Task<Stream> Connect(TcpClient tcp, string? expected, Action<string> seen, CancellationToken ct) =>
        Task.Run(() =>
        {
            using var abort = ct.Register(tcp.Close);
            var guest = new Guest(expected, seen);
            var tls = new TlsClientProtocol(tcp.GetStream());
            tls.Connect(guest);
            if (!tls.IsConnected || !guest.Pinned)
                throw new IOException("Unverified room");
            return tls.Stream;
        }, ct);
}
