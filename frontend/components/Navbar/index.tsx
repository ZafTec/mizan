import Link from "next/link";
import logoTransparent from "@/public/logo_transparent.png";
import Image from "next/image";
import { getUserOptionalServer } from "@/helper/session";
import NavbarContent from "./NavbarContent";

export default async function Navbar() {
  const user = await getUserOptionalServer();

  return (
    <nav className="sticky top-0 z-50 border-b border-border bg-background">
      <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8">
        <div className="relative flex h-16 items-center justify-between">
          <Link href="/" className="flex items-center gap-2.5">
            <Image
              src={logoTransparent}
              alt="Mizan"
              width={30}
              height={30}
              className="rounded-[3px]"
            />
            <span className="text-[19px] font-semibold tracking-[-0.03em] text-foreground">
              Mizan
            </span>
          </Link>
          <NavbarContent user={user} />
        </div>
      </div>
    </nav>
  );
}
