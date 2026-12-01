using System.Security.Cryptography;
using System.Text;

namespace Duo.Api.Helpers;

public static class AccountSession
{
    public const string ClaimType = "duo_session";
    public static string Version(string? stamp) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(stamp ?? "")));

    public static bool Matches(string? stamp, string version) =>
        !string.IsNullOrEmpty(stamp) && version.Length == 64 &&
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(Version(stamp)), Encoding.UTF8.GetBytes(version));
}
