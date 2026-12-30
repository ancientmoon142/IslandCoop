// SPDX-License-Identifier: GPL-3.0-only
using Island;
using System.Net;
using System.Net.Sockets;
using System.Security.Authentication;
public static partial class Tests
{
    static async Task SecureSessions()
    {
        var loop = IPAddress.Loopback;
        using var home = new Server(R(), loop, 0);
        using var second = new Server(R(), loop, 0);
        Ok(home.Identity.Length == 64 && home.Identity != second.Identity, "fresh certificate per room");
        Throws(() => new Peer(R(), loop, home.Code, home.Port, "short"), "an incomplete certificate pin is refused");
        using (var joining = new Peer(R(), loop, home.Code, home.Port))
        {
            await Until(() => joining.Status == "Verify host", 16000);
            var proof = joining.Verification;
            Ok(proof.Length == 19 && proof == Transport.ShortCode(home.Identity), "joining device displays host verification groups");
            Ok(!joining.Confirm("different") && joining.Snapshot == null && home.Publish(R()).Members.Length == 1,
                "no seat or PIN exchange while user verification is pending");
            for (int i = 1; i <= 125; i++)
                joining.Publish(R(i));
            Ok(joining.Confirm(proof) && !joining.Confirm(proof), "verification accepted only once");
            await Until(() => joining.Snapshot?.Members.Length == 2);
            Ok(joining.Status == "Online", "verified TLS handshake joins successfully");
            await Task.Delay(350);
            Ok(joining.Snapshot.Frontier == 0 && joining.Snapshot.Credit == 0,
                "time spent checking a host is not credited to the new room");
        }
        await Until(() => home.Publish(R()).Members.Length == 1);
        using (var replaced = new Peer(R(), loop, second.Code, second.Port, home.Identity))
        {
            await Until(() => replaced.Worker.IsCompleted);
            Ok(replaced.Status == "Host identity changed" && second.Publish(R()).Members.Length == 1,
                "a replacement host cannot silently reuse prior consent");
        }
        using (var connection = new TcpClient())
        {
            using var timeout = new CancellationTokenSource(10000);
            await connection.ConnectAsync(loop, home.Port, timeout.Token);
            using var secured = await Transport.Connect(connection, home.Identity, _ => { }, timeout.Token);
#if ISLAND_DESKTOP
            Ok(secured.GetType().FullName == "Org.BouncyCastle.Tls.TlsStream" && secured.CanRead && secured.CanWrite,
                "desktop connection returned a verified Bouncy Castle TLS stream");
#else
            Ok(secured.IsEncrypted && secured.IsAuthenticated && secured.SslProtocol is SslProtocols.Tls12 or SslProtocols.Tls13,
                "negotiated connection is authenticated and encrypted with TLS 1.2 or newer");
#endif
        }
        using (var plain = new TcpClient())
        {
            using var timeout = new CancellationTokenSource(6000);
            await plain.ConnectAsync(loop, home.Port, timeout.Token);
            try
            {
                await Wire.Write(plain.GetStream(), new Request(Wire.Version, home.Code, Guid.NewGuid(), R()), timeout.Token);
                await plain.GetStream().ReadAsync(new byte[256], 0, 256, timeout.Token);
            }
            catch (IOException) { }
            Ok(home.Publish(R()).Members.Length == 1, "host never admits an unencrypted gameplay frame");
        }
        var limit = new LoginLimit();
        int refused = 0;
        for (int i = 0; i < 5; i++)
            try
            {
                limit.Check(loop, false, i);
            }
            catch (Refused e) when (e.Message == "Wrong code") { refused++; }
        Ok(refused == 5, "invalid room codes rejected");
        Throws(() => limit.Check(loop, true, 29999), "rapid repeated failures are temporarily limited");
        limit.Check(IPAddress.Parse("127.0.0.2"), true, 12);
        limit.Check(loop, true, 30000);
        Ok(true, "rate limit is per address and clears after the window");
        var s = new Session(new Game()) { Visible = true };
        try
        {
            s.Begin(loop, home.Code, port: home.Port);
            await Until(() => { s.Tick(); home.Publish(R()); return s.Verification.Length > 0; });
            UnityEngine.GUI.Click = "Same code";
            new Overlay(s).Draw();
            await Until(() => { s.Tick(); home.Publish(R()); return s.Board?.Members.Length == 2; });
            Ok(UnityEngine.GUI.Click == null && s.Message == "Online", "verification UI completes encrypted join");
        }
        finally { s.Close("done"); }
    }
}
