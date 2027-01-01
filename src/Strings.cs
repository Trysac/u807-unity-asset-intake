using System.Security.Cryptography;
using System.Text;

namespace Trysac.UnityAssetIntake;

internal static class Strings
{
    public static string Trunc(string s, int max = 200) => s.Length <= max ? s : s[..max];

    public static string Sha256Hex(string s) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(s)));
}
