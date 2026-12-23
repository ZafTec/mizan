import { PublicChrome } from "@/components/Navbar";

/** A public page: the site header and footer around it. */
export default function Layout({ children }: { children: React.ReactNode }) {
  return <PublicChrome>{children}</PublicChrome>;
}
