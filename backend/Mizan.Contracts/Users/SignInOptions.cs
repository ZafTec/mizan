namespace Mizan.Contracts.Users;

/// <summary>
/// <c>GET /api/Auth/sign-in-options</c>, which our own apps ask before they show Google's account sheet.
/// </summary>
/// <param name="GoogleClientId">The client id to ask Google for an ID token with, or null while Google sign-in is off.</param>
public sealed record SignInOptions(string? GoogleClientId);
