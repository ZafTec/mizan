import { PublicChrome } from "@/components/Navbar";

/** Sign-in, registration, password reset and email confirmation sit in the public frame. */
export default function AuthLayout({
  children,
}: {
  children: React.ReactNode;
}) {
  return <PublicChrome>{children}</PublicChrome>;
}
