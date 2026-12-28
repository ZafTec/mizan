"use client";

import { useEffect, useRef, useState } from "react";
import { ErrorNote } from "@/components/ui/states";
import {
  foldGuideVideo,
  getFoldGuide,
  type FoldGuide as Guide,
} from "@/lib/api/achievements";
import { getErrorMessage } from "@/lib/toast";
import { cn } from "@/lib/utils";
import { stepAt } from "./badge";

const clock = (seconds: number) =>
  `${Math.floor(seconds / 60)}:${String(Math.floor(seconds % 60)).padStart(2, "0")}`;

/**
 * How to fold a badge in paper: the video, and its steps in words. A step
 * plays the video from where it starts, and the one on screen is marked, so
 * a person with paper in their hands can go back without hunting for it.
 */
export function FoldGuide({ slug }: { slug: string }) {
  const [guide, setGuide] = useState<Guide | null>(null);
  const [problem, setProblem] = useState<string | null>(null);
  const [current, setCurrent] = useState(-1);
  const video = useRef<HTMLVideoElement>(null);

  useEffect(() => {
    let left = false;
    getFoldGuide(slug)
      .then((loaded) => !left && setGuide(loaded))
      .catch(
        (error: unknown) =>
          !left &&
          setProblem(getErrorMessage(error, "The guide could not be loaded.")),
      );
    return () => {
      left = true;
    };
  }, [slug]);

  function playFrom(seconds: number) {
    const player = video.current;
    if (!player) return;
    player.currentTime = seconds;
    // A browser may refuse to play; the picture still moves to the step.
    player.play().catch(() => {});
    player.scrollIntoView({ block: "nearest" });
  }

  if (problem) return <ErrorNote>{problem}</ErrorNote>;

  return (
    <div className="space-y-4 pb-2">
      <video
        ref={video}
        src={foldGuideVideo(slug)}
        controls
        playsInline
        muted
        preload="metadata"
        aria-label={guide ? `How to fold: ${guide.model}` : "How to fold it"}
        onTimeUpdate={(event) =>
          setCurrent(
            stepAt(guide?.steps ?? [], event.currentTarget.currentTime),
          )
        }
        className="mx-auto aspect-[4/5] w-full max-w-[min(20rem,48dvh)] rounded-sm border border-border bg-card"
      />
      {guide ? (
        <>
          <p className="text-sm text-muted-foreground">
            {guide.traditional ? "Traditional model" : "Made for Mizan"}. You
            need {guide.paper}.
          </p>
          <ol className="border-t border-border">
            {guide.steps.map((step, index) => (
              <li key={step.startsAt}>
                <button
                  type="button"
                  aria-current={index === current ? "step" : undefined}
                  onClick={() => playFrom(step.startsAt)}
                  className={cn(
                    "flex min-h-11 w-full gap-3 border-b border-border px-2 py-2.5 text-left text-sm transition-colors hover:bg-hair focus-visible:bg-hair",
                    index === current && "bg-hair",
                  )}
                >
                  <span
                    className={cn(
                      "tabular-nums w-5 shrink-0 text-right font-medium",
                      index === current ? "text-teal" : "text-muted-foreground",
                    )}
                  >
                    {index + 1}
                  </span>
                  <span className="min-w-0 flex-1">{step.text}</span>
                  <span className="tabular-nums shrink-0 text-muted-foreground">
                    {clock(step.startsAt)}
                  </span>
                </button>
              </li>
            ))}
          </ol>
        </>
      ) : (
        <p role="status" className="text-sm text-muted-foreground">
          Loading the steps…
        </p>
      )}
    </div>
  );
}
