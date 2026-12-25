"use client";

import Image from "next/image";
import { useState } from "react";
import { resolvePublicApiOrigin } from "@/lib/api-base";
import type { WeekReportCardData } from "@/lib/api/ai";
import { formatPlanDate } from "@/lib/planning/rules";
import CardFrame from "./CardFrame";

/**
 * `week_report`: the week as the picture the API draws, the same one Telegram
 * sends. The reply above it holds the numbers in words. The picture is about
 * one person, so it is fetched with their session and never optimized or
 * cached by this app.
 */
export default function WeekReportCard({ data }: { data: WeekReportCardData }) {
  const [failed, setFailed] = useState(false);
  const range = `${formatPlanDate(data.from)} to ${formatPlanDate(data.to)}`;
  return (
    <CardFrame
      caption="Your week"
      label={`Your week, ${range}`}
      href="/progress"
      linkText="Open progress"
    >
      {failed ? (
        <p className="text-muted-foreground">
          The picture could not be loaded. The reply above has the numbers.
        </p>
      ) : (
        <Image
          src={`${resolvePublicApiOrigin()}/api/Nutrition/week-report/image?to=${data.to}`}
          alt={`Calories for each day from ${range}, with the averages, training and weight`}
          width={1080}
          height={1200}
          unoptimized
          onError={() => setFailed(true)}
          className="h-auto w-full max-w-sm rounded-[3px] border border-border"
        />
      )}
    </CardFrame>
  );
}
