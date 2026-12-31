"use client";

import dynamic from "next/dynamic";
import Image from "next/image";
import { useState } from "react";
import { Award, ChevronRight } from "lucide-react";
import { Modal } from "@/components/ui/dialog";
import type { AchievementDto } from "@/types/api-contracts";
import { cn } from "@/lib/utils";

function earnedOn(value: string | null | undefined) {
  return value
    ? new Date(value).toLocaleDateString(undefined, {
        day: "numeric",
        month: "short",
        year: "numeric",
      })
    : null;
}

/** Fetched when somebody opens a guide: most visits do not. */
const FoldGuide = dynamic(
  () => import("./FoldGuide").then((part) => part.FoldGuide),
  { ssr: false },
);

/**
 * The badge on a row. The API gives the address of every picture of a badge,
 * absolute and in the size to show, so none goes through the image optimizer,
 * which would need that host allowlisted and would fetch the app through its
 * own public address. An earned one is shown in its colours. One not yet
 * earned is its shape in muted ink, solid rather than faded colour, so it
 * reads on light and dark paper alike: the filter blacks the shape out and
 * lifts it to the muted ink's lightness. A filter, not a mask, so a badge
 * from the media host needs no CORS.
 */
function BadgeMark({
  iconUrl,
  earned,
}: {
  iconUrl: string | null | undefined;
  earned: boolean;
}) {
  // One an administrator added without a badge still has a mark in its place.
  if (!iconUrl)
    return (
      <Award
        aria-hidden="true"
        strokeWidth={1.6}
        className={cn(
          "size-7 shrink-0 p-0.5",
          earned ? "text-teal" : "text-muted-foreground",
        )}
      />
    );
  return (
    <Image
      src={iconUrl}
      alt=""
      width={28}
      height={28}
      unoptimized
      data-locked={earned ? undefined : ""}
      className={cn(
        "size-7 shrink-0",
        !earned && "brightness-0 invert-[36%] dark:invert-[74%]",
      )}
    />
  );
}

function Points({ points, muted }: { points: number; muted?: boolean }) {
  return (
    <span className="tabular-nums shrink-0 text-right text-sm whitespace-nowrap text-muted-foreground">
      <span
        className={cn(
          "text-base font-semibold",
          muted ? "text-muted-foreground" : "text-foreground",
        )}
      >
        {points}
      </span>{" "}
      pts
    </span>
  );
}

function Text({
  name,
  detail,
  muted,
}: {
  name: string;
  detail: (string | null | undefined)[];
  muted?: boolean;
}) {
  return (
    <>
      <span
        className={cn(
          "block text-[15px] font-medium",
          muted && "text-muted-foreground",
        )}
      >
        {name}
      </span>
      <span className="tabular-nums mt-0.5 block text-[13px] text-muted-foreground">
        {detail.filter(Boolean).join(" · ")}
      </span>
    </>
  );
}

/**
 * Started but not earned: what it takes, the count so far in words and a
 * thin bar under it. The bar is a 3px track with one mark drawn by scaleX
 * from the left; it repeats the count, so it is hidden from screen readers.
 */
export function ProgressAchievementRow({
  achievement,
  requirement,
}: {
  achievement: AchievementDto;
  requirement: string;
}) {
  const threshold = Math.max(achievement.threshold, 0);
  const progress = Math.min(Math.max(achievement.progress, 0), threshold);
  const share = threshold > 0 ? progress / threshold : 0;
  return (
    <li className="ledger-row">
      <BadgeMark iconUrl={achievement.iconUrl} earned={false} />
      <span className="min-w-0 flex-1">
        <Text
          name={achievement.name || "Achievement"}
          detail={[requirement, `${progress} / ${threshold}`]}
        />
        <span
          aria-hidden="true"
          className="mt-2 block h-[3px] max-w-[320px] overflow-hidden bg-border"
        >
          <span
            className="block h-full origin-left rounded-r-[2px] bg-foreground"
            style={{ transform: `scaleX(${share})` }}
          />
        </span>
      </span>
      <Points points={achievement.points} />
    </li>
  );
}

/** Not started: what it takes, in muted ink. */
export function LockedAchievementRow({
  achievement,
  requirement,
}: {
  achievement: AchievementDto;
  requirement: string;
}) {
  return (
    <li className="ledger-row">
      <BadgeMark iconUrl={achievement.iconUrl} earned={false} />
      <span className="min-w-0 flex-1">
        <Text
          name={achievement.name || "Achievement"}
          detail={[requirement]}
          muted
        />
      </span>
      <Points points={achievement.points} muted />
    </li>
  );
}

/**
 * The badge at full size. A shipped one folds itself out of a flat sheet,
 * once, and rests on the finished badge; with reduced motion it is the
 * finished badge from the start. An uploaded one fades in.
 */
function OpenBadge({
  src,
  folding,
  name,
}: {
  src: string;
  folding: string | null | undefined;
  name: string;
}) {
  const [failed, setFailed] = useState(false);
  return (
    <picture className="contents">
      {folding && !failed && (
        <source
          srcSet={folding}
          type="image/webp"
          media="(prefers-reduced-motion: no-preference)"
        />
      )}
      <Image
        src={src}
        alt={`${name} badge`}
        width={512}
        height={512}
        unoptimized
        data-testid="achievement-badge"
        onError={() => setFailed(true)}
        className="aspect-square w-full max-w-[min(18rem,44dvh)] object-contain transition-opacity duration-medium ease-out starting:opacity-0"
      />
    </picture>
  );
}

/**
 * An earned row opens the badge at full size with what it was for, and from
 * there how to fold it in paper. `defaultOpen` is for a link to one badge.
 */
export function EarnedAchievementRow({
  achievement,
  defaultOpen = false,
}: {
  achievement: AchievementDto;
  defaultOpen?: boolean;
}) {
  const [open, setOpen] = useState(defaultOpen);
  const [folding, setFolding] = useState(false);
  const date = earnedOn(achievement.earnedAt);
  const name = achievement.name || "Achievement";

  return (
    <li>
      <button
        type="button"
        className="ledger-row w-full text-left transition-colors hover:bg-hair focus-visible:bg-hair"
        aria-haspopup="dialog"
        onClick={() => {
          setFolding(false);
          setOpen(true);
        }}
      >
        <BadgeMark iconUrl={achievement.iconUrl} earned />
        <span className="min-w-0 flex-1">
          <Text
            name={name}
            detail={[achievement.category, date ? `Earned ${date}` : null]}
          />
        </span>
        <Points points={achievement.points} />
        <ChevronRight
          aria-hidden="true"
          size={18}
          strokeWidth={1.6}
          className="shrink-0 text-muted-foreground"
        />
      </button>
      <Modal
        open={open}
        onClose={() => setOpen(false)}
        title={name}
        size="md"
        footer={
          achievement.hasFoldGuide && (
            <button
              type="button"
              className={cn(folding ? "btn-secondary" : "btn-primary")}
              onClick={() => setFolding(!folding)}
            >
              {folding ? "Back to the badge" : "Fold it in paper"}
            </button>
          )
        }
      >
        {folding ? (
          <FoldGuide slug={achievement.slug} />
        ) : (
          <div className="flex flex-col items-center gap-5 pb-2 text-center">
            {achievement.largeIconUrl && (
              <OpenBadge
                src={achievement.largeIconUrl}
                folding={achievement.foldingIconUrl}
                name={name}
              />
            )}
            {achievement.description && <p>{achievement.description}</p>}
            <dl className="grid w-full grid-cols-3 gap-3 border-t border-border pt-4 text-sm">
              <div>
                <dt className="text-muted-foreground">Earned</dt>
                <dd className="tabular-nums mt-1 font-medium">{date ?? "—"}</dd>
              </div>
              <div>
                <dt className="text-muted-foreground">Points</dt>
                <dd className="tabular-nums mt-1 font-medium">
                  {achievement.points}
                </dd>
              </div>
              <div>
                <dt className="text-muted-foreground">Category</dt>
                <dd className="mt-1 font-medium break-words">
                  {achievement.category || "—"}
                </dd>
              </div>
            </dl>
          </div>
        )}
      </Modal>
    </li>
  );
}
