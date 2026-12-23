/**
 * An email address never holds whitespace, so a pasted " pat@example.com\n"
 * or "pat @example.com" is taken as the address the person meant (Postel).
 */
export function cleanEmail(value: string): string {
  return value.replace(/\s+/g, "");
}

export const MIN_PASSWORD_LENGTH = 10;

/** A rough read of a new password, shown in words beside the field. */
export function passwordStrength(
  password: string,
): "" | "Weak" | "Fair" | "Strong" {
  if (!password) return "";
  let score = 0;
  if (password.length >= MIN_PASSWORD_LENGTH) score++;
  if (password.length >= 14) score++;
  if (/[A-Z]/.test(password) && /[a-z]/.test(password)) score++;
  if (/[0-9]/.test(password)) score++;
  if (/[^A-Za-z0-9]/.test(password)) score++;
  if (password.length < MIN_PASSWORD_LENGTH || score <= 2) return "Weak";
  if (score <= 3) return "Fair";
  return "Strong";
}

/**
 * Where a sign-in is headed decides the one line of context above the form,
 * so a person sent from checkout, a connection request or the admin console
 * knows why they are asked to sign in. Unknown places get no line.
 */
export function signInContext(callbackUrl: string | null): string | null {
  if (!callbackUrl) return null;
  if (callbackUrl.startsWith("/billing") && callbackUrl.includes("checkout="))
    return "Sign in to finish checkout.";
  if (callbackUrl.startsWith("/oauth/consent"))
    return "Sign in to choose what the app asking to connect may use.";
  if (callbackUrl.startsWith("/profile/mcp"))
    return "Sign in to connect Claude or another app to your log.";
  if (callbackUrl.startsWith("/admin"))
    return "The admin console needs an administrator account.";
  if (callbackUrl.startsWith("/trainer"))
    return "Coaching tools need a coach account.";
  return null;
}

/** The plan a visitor picked on the pricing table, named for the register page. */
export function planContext(plan: string | null): string | null {
  if (plan === "pro")
    return "You picked Pro, monthly. Create your account and confirm your email, then you finish checkout.";
  if (plan === "pro-yearly")
    return "You picked Pro, yearly. Create your account and confirm your email, then you finish checkout.";
  return null;
}
