// SPDX-License-Identifier: GPL-3.0-only
using Island;
using Newtonsoft.Json;
using System.Net;
using System.Text;

public static partial class Tests
{
    // NetworkStream is allowed to return just part of the header or a UTF-8 character.
    sealed class Fragmented(byte[] frame) : MemoryStream(frame)
    {
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct) =>
            base.ReadAsync(buffer, offset, Math.Min(1, count), ct);
    }

    static async Task DesktopFrames()
    {
        var before = JsonConvert.DefaultSettings;
        try
        {
            JsonConvert.DefaultSettings = () => throw new Exception("Another mod's settings must not run");
            using var stream = new MemoryStream();
            var initial = new Request(Wire.Version, "123456", Guid.NewGuid(),
                R(66, "海滩", Job.Talk, left: 4) with { Who = "玩家 A", Continuous = false });
            await Wire.Write(stream, initial, default);
            using var split = new Fragmented(stream.ToArray());
            Ok(await Wire.Read<Request>(split, default) == initial && split.Position == split.Length,
                "fragmented UTF-8 frames ignore other mods' Json.NET defaults");
        }
        finally { JsonConvert.DefaultSettings = before; }

        async Task<bool> Rejected(byte[] data)
        {
            var header = BitConverter.GetBytes(IPAddress.HostToNetworkOrder(data.Length));
            using var stream = new MemoryStream(header.Concat(data).ToArray());
            try { await Wire.Read<Answer>(stream, default); }
            catch (Exception e) when (e is JsonException or DecoderFallbackException or InvalidDataException)
            {
                return true;
            }
            return false;
        }
        Ok(await Rejected(Encoding.UTF8.GetBytes("{} {}")), "reject a second JSON object inside a frame");
        Ok(await Rejected(Encoding.UTF8.GetBytes("{\"extra\":[[[[[[[[]]]]]]]]}")), "reject excess depth even in ignored fields");
        Ok(await Rejected(new byte[] { 123, 34, 120, 34, 58, 34, 0xff, 34, 125 }), "reject invalid UTF-8 in a frame");
    }
}
