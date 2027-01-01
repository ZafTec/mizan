"use client";

import Image from "next/image";
import { useState } from "react";
import { Icon } from "@/components/ui/icon";
import { Skeleton } from "@/components/ui/skeleton";
import { cn } from "@/lib/utils";

/** Keeps its size while the picture loads and when there is none, so nothing under it moves. */
export default function RecipePicture({
  src,
  alt,
}: {
  src: string;
  alt: string;
}) {
  const [state, setState] = useState<"loading" | "shown" | "missing">(
    "loading",
  );
  return (
    <div
      className="relative mb-6 flex h-64 w-full items-center justify-center overflow-hidden rounded-md bg-muted sm:h-80"
      data-testid="recipe-picture"
      aria-busy={state === "loading"}
    >
      {state === "loading" && <Skeleton className="absolute inset-0" />}
      {state === "missing" ? (
        <Icon name="cookingPot" size={24} className="text-muted-foreground" />
      ) : (
        <Image
          src={src}
          alt={alt}
          fill
          loading="eager"
          sizes="(max-width: 768px) 100vw, 896px"
          onLoad={() => setState("shown")}
          onError={() => setState("missing")}
          className={cn(
            "object-cover transition-opacity duration-fast",
            state === "loading" && "opacity-0",
          )}
        />
      )}
    </div>
  );
}
