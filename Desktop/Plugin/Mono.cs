// SPDX-License-Identifier: GPL-3.0-only
global using JsonRequired = Newtonsoft.Json.JsonRequiredAttribute;
global using StateJsonException = Newtonsoft.Json.JsonException;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Newtonsoft.Json;

namespace System.Runtime.CompilerServices
{
    internal static class IsExternalInit { }
}

namespace Island
{
    // Json.NET ships in the Steam game's Managed folder. Do not consult
    // JsonConvert.DefaultSettings: another mod may enable polymorphic input.
    internal static class Codec
    {
        static readonly UTF8Encoding utf8 = new(false, true);

        public static T? Decode<T>(byte[] raw, bool wire)
        {
            using var input = new StringReader(utf8.GetString(raw));
            using var reader = new JsonTextReader(input);
            var json = JsonSerializer.Create(new JsonSerializerSettings
            {
                TypeNameHandling = TypeNameHandling.None,
                MetadataPropertyHandling = MetadataPropertyHandling.Ignore,
                DateParseHandling = DateParseHandling.None,
                MaxDepth = wire ? 7 : 32,
                CheckAdditionalContent = true
            });
            return json.Deserialize<T>(reader);
        }

        public static byte[] Encode<T>(T data, bool wire)
        {
            using var buffer = new StringWriter(System.Globalization.CultureInfo.InvariantCulture);
            using var writer = new JsonTextWriter(buffer);
            JsonSerializer.Create().Serialize(writer, data);
            writer.Flush();
            return utf8.GetBytes(buffer.ToString());
        }

        public static void Publish(string temp, string path)
        {
            // Never delete the previous journal on an unsupported filesystem.
            if (File.Exists(path))
                File.Replace(temp, path, null);
            else
                File.Move(temp, path);
        }
    }

    internal static class MonoAsync
    {
        internal static async Task ReadExactlyAsync(this Stream stream, byte[] bytes, CancellationToken ct)
        {
            for (int offset = 0; offset < bytes.Length;)
            {
                int n = await stream.ReadAsync(bytes, offset, bytes.Length - offset, ct).ConfigureAwait(false);
                if (n == 0)
                    throw new EndOfStreamException();
                offset += n;
            }
        }

        internal static async Task ConnectAsync(this TcpClient tcp, IPAddress address, int port, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            using var abort = ct.Register(tcp.Close);
            await tcp.ConnectAsync(address, port).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
        }

        internal static Task<TcpClient> AcceptTcpClientAsync(this TcpListener listener, CancellationToken ct)
        {
            // Server.Dispose calls Stop(), interrupting the outstanding accept.
            ct.ThrowIfCancellationRequested();
            return listener.AcceptTcpClientAsync();
        }

        internal static async Task<T> WaitAsync<T>(this Task<T> task, TimeSpan timeout, CancellationToken ct)
        {
            using var wait = CancellationTokenSource.CreateLinkedTokenSource(ct);
            var delay = Task.Delay(timeout, wait.Token);
            if (await Task.WhenAny(task, delay).ConfigureAwait(false) != task)
            {
                ct.ThrowIfCancellationRequested();
                throw new TimeoutException();
            }
            wait.Cancel();
            return await task.ConfigureAwait(false);
        }
    }
}
