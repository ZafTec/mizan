using Mizan.Application.Interfaces;
using Mizan.Application.Mail;

namespace Mizan.Application.Auth;

/// <summary>
/// Pure. Builds the three transactional emails identity sends; the sender is
/// the only part that touches the network.
/// </summary>
public static class AuthEmails
{
    public static OutgoingEmail Verification(string to, string? name, string link) => EmailLayout.Build(
        to,
        "Confirm your email",
        name,
        [
            new EmailPart.Words("Confirm your address to finish setting up your Mizan account."),
            new EmailPart.Action("Confirm email", link),
        ],
        "The link is good for 24 hours.");

    public static OutgoingEmail PasswordReset(string to, string? name, string link) => EmailLayout.Build(
        to,
        "Reset your password",
        name,
        [
            new EmailPart.Words("Use the link below to choose a new password. If you did not ask for this, ignore this email and nothing changes."),
            new EmailPart.Action("Reset password", link),
        ],
        "The link is good for one hour and can only be used once.");

    public static OutgoingEmail SignInNotification(string to, string? name, string? ipAddress, string? userAgent) => EmailLayout.Build(
        to,
        "New sign-in to your Mizan account",
        name,
        [
            new EmailPart.Words("There was a new sign-in to your Mizan account."),
            new EmailPart.Facts(
            [
                ("Address", string.IsNullOrWhiteSpace(ipAddress) ? "Unknown" : ipAddress),
                ("Device", string.IsNullOrWhiteSpace(userAgent) ? "Unknown" : userAgent),
            ]),
            new EmailPart.Words("If that was not you, change your password and sign out every session from Settings."),
        ],
        "You receive this for each new sign-in to your account.");
}
