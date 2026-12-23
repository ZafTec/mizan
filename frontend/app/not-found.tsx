import Link from "next/link";
import { PublicChrome } from "@/components/Navbar";

// Any address that matches nothing, signed in or not, gets the public frame.
export default function NotFound() {
  return (
    <PublicChrome>
      <NotFoundContent />
    </PublicChrome>
  );
}

function NotFoundContent() {
  return (
    <div className="flex min-h-[60vh] items-center">
      <div className="w-full max-w-[520px]">
        <p className="eyebrow mb-3">Error 404</p>
        <h1 className="border-b border-foreground pb-4 text-[34px] leading-[1.15] font-semibold tracking-[-0.02em] text-foreground max-sm:text-[30px]">
          Page not found
        </h1>
        <p className="mt-4 text-sm text-muted-foreground">
          That address doesn&apos;t lead anywhere. It may have moved, or the
          link was cut short.
        </p>
        <div className="mt-7 flex flex-wrap gap-3">
          <Link href="/" className="btn-primary min-h-12">
            Go to the home page
          </Link>
          <Link href="/recipes" className="btn-secondary min-h-12">
            Browse recipes
          </Link>
        </div>
      </div>
    </div>
  );
}
