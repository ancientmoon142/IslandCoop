// SPDX-License-Identifier: GPL-3.0-only
using System.Security.Cryptography;
namespace Island;

// Common subset of Unity Mono and the Android .NET runtime.
internal static class Compat
{
    public static float Clamp(float x, float low, float high) => Math.Min(high, Math.Max(low, x));
    public static int Clamp(int x, int low, int high) => Math.Min(high, Math.Max(low, x));
    public static long Clamp(long x, long low, long high) => Math.Min(high, Math.Max(low, x));
    public static bool Defined<T>(T value) where T : struct, Enum => Enum.IsDefined(typeof(T), value);
    public static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
    public static bool HexDigit(char c) => c is >= '0' and <= '9' or >= 'A' and <= 'F' or >= 'a' and <= 'f';

    public static string Digest(byte[] bytes)
    {
        using var sha = SHA256.Create();
        return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
    }
}
