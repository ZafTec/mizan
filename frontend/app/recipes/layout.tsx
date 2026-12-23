import { getUserOptionalServer } from "@/helper/session";
import AppShell from "@/components/Layout/AppShell";
import { PublicChrome } from "@/components/Navbar";

/** Recipes are public: inside the app for a signed-in person, in the public frame for a visitor. */
export default async function RecipeLayout({
  children,
}: {
  children: React.ReactNode;
}) {
  const user = await getUserOptionalServer();
  return user ? (
    <AppShell user={user}>{children}</AppShell>
  ) : (
    <PublicChrome>{children}</PublicChrome>
  );
}
