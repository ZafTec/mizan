import Image from "next/image";
import Link from "next/link";
import { Globe } from "lucide-react";
import { Icon } from "@/components/ui/icon";
import { YouTubeIcon } from "@/components/ui/brand-icons";
import logoTransparent from "@/public/logo_transparent.png";

const LINK =
  "inline-flex min-h-11 items-center text-sm text-muted-foreground transition-[color] hover:text-foreground";

const LEGAL = [
  { href: "https://zaftech.co/privacy", label: "Privacy" },
  { href: "https://zaftech.co/terms", label: "Terms" },
  { href: "https://zaftech.co/refunds", label: "Refunds" },
] as const;

const SOCIAL = [
  { href: "https://www.youtube.com/@Zaftec", label: "Zaftech on YouTube" },
  { href: "https://x.com/ZaftechS", label: "Zaftech on X" },
  { href: "https://zaftech.co", label: "Zaftech website" },
] as const;

function SocialMark({ label }: { label: (typeof SOCIAL)[number]["label"] }) {
  if (label === "Zaftech on YouTube")
    return <YouTubeIcon className="size-[18px]" />;
  if (label === "Zaftech on X")
    return <Icon name="twitter" size={18} aria-hidden="true" />;
  return <Globe className="size-[18px]" aria-hidden="true" />;
}

/** The public pages' footer: an ink rule, the wordmark, the legal links and the maker. */
export function PublicFooter() {
  return (
    <footer className="px-4 pt-10 pb-8 sm:px-6 lg:px-8">
      <div className="mx-auto grid max-w-7xl gap-6 border-t border-foreground pt-6 sm:grid-cols-[1fr_auto] sm:items-start">
        <div className="flex items-center gap-3">
          <Image
            src={logoTransparent}
            alt=""
            width={28}
            height={28}
            className="rounded-md"
          />
          <div>
            <p className="text-[15px] font-semibold text-foreground">Mizan</p>
            <p className="text-xs text-muted-foreground">
              ሚዛን · Nutrition, training, coaching.
            </p>
          </div>
        </div>

        <nav aria-label="Footer" className="flex flex-wrap gap-x-5">
          {LEGAL.map((link) => (
            <a
              key={link.href}
              href={link.href}
              target="_blank"
              rel="noopener noreferrer"
              className={LINK}
            >
              {link.label}
            </a>
          ))}
          <Link href="/contact" className={LINK}>
            Contact
          </Link>
          <Link href="/delete-account" className={LINK}>
            Delete account
          </Link>
          <a
            href="https://github.com/ZafTec/mizan"
            target="_blank"
            rel="noopener noreferrer"
            className={LINK}
          >
            Source
          </a>
        </nav>

        <p className="text-sm text-muted-foreground sm:col-start-1">
          &copy; {new Date().getFullYear()} Mizan, a{" "}
          <a
            href="https://zaftech.co"
            target="_blank"
            rel="noopener noreferrer"
            className="font-medium text-foreground underline-offset-4 hover:underline"
          >
            Zaftech
          </a>{" "}
          product
        </p>

        <div className="-mr-3 flex items-center sm:col-start-2 sm:row-start-2 sm:justify-end">
          {SOCIAL.map((link) => (
            <a
              key={link.href}
              href={link.href}
              target="_blank"
              rel="noopener noreferrer"
              aria-label={link.label}
              className="icon-button"
            >
              <SocialMark label={link.label} />
            </a>
          ))}
        </div>
      </div>
    </footer>
  );
}
