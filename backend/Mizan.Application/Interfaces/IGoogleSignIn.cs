namespace Mizan.Application.Interfaces;

/// <summary>Google sign-in for our own apps, which hold an ID token instead of a browser session with Google.</summary>
public interface IGoogleSignIn
{
    /// <summary>The client id that ID tokens must be made for, or null while Google sign-in is off.</summary>
    Task<string?> GetClientIdAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Who <paramref name="idToken"/> is about, or null unless Google signed it for us, for the sign-in
    /// that <paramref name="nonce"/> names, and it has not ended.
    /// </summary>
    Task<GoogleIdentity?> VerifyAsync(string idToken, string nonce, CancellationToken cancellationToken = default);
}

public sealed record GoogleIdentity(
    string Subject, string Email, bool EmailVerified, string? HostedDomain, string? Name, string? Picture)
{
    /// <summary>
    /// Google runs the mailbox: a Gmail address, or one in a Workspace domain. For any other address it
    /// checked the mailbox once, and the mailbox may have another owner today.
    /// </summary>
    public bool GoogleRunsMailbox =>
        EmailVerified && (HostedDomain is not null || Email.EndsWith("@gmail.com", StringComparison.OrdinalIgnoreCase));
}
