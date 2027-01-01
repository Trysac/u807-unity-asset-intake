using System.Security.Cryptography;
using System.Text;

namespace Trysac.UnityAssetIntake;

/// <summary>Text helpers shared with the Unity adapter.</summary>
public static class Strings
{
    internal static string Trunc(string s, int max = 200) => s.Length <= max ? s : s[..max];

    /// <summary>Lowercase hexadecimal SHA-256 of a text encoded as UTF-8.</summary>
    /// <param name="s">The text.</param>
    /// <returns>64 hexadecimal characters.</returns>
    public static string Sha256Hex(string s)
    {
        var bytes = Encoding.UTF8.GetBytes(s);
#if NET
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
#else
        using var sha = SHA256.Create();
        return string.Concat(sha.ComputeHash(bytes).Select(x => x.ToString("x2", System.Globalization.CultureInfo.InvariantCulture)));
#endif
    }
}
