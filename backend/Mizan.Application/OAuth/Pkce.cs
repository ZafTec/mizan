using System.Security.Cryptography;
using System.Text;

namespace Mizan.Application.OAuth;

/// <summary>RFC 7636 with S256, the only method we accept.</summary>
internal static class Pkce
{
    public static bool IsVerifier(string verifier) => verifier.Length is >= 43 and <= 128;

    public static string Challenge(string verifier) =>
        Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static bool Verify(string verifier, string challenge) =>
        IsVerifier(verifier)
        && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Challenge(verifier)), Encoding.ASCII.GetBytes(challenge));
}
