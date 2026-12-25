import { ViewTransition } from "react";
import type { BodyMeasurement } from "@/data/bodyMeasurement";
import DeleteLogEntry from "@/components/log/DeleteLogEntry";
import { LogEntryButton } from "@/components/logging/LogEntryButton";
import { rowMotion } from "@/components/motion/list";

export function DayMeasurements({
  measurements,
  date,
}: {
  measurements: BodyMeasurement[];
  date: string;
}) {
  return (
    <section aria-labelledby="measurements-title">
      <header className="log-section-header">
        <h2 id="measurements-title">Measurements</h2>
      </header>
      {measurements.length ? (
        measurements.map((measurement) => (
          <ViewTransition key={measurement.id} {...rowMotion}>
            <div className="py-4 border-b">
              <div className="flex justify-between gap-2">
                <div>
                  {measurement.weightKg != null && (
                    <p className="tabular-nums text-2xl font-medium">
                      {measurement.weightKg}{" "}
                      <span className="text-sm font-normal text-muted-foreground">
                        kg
                      </span>
                    </p>
                  )}
                  {measurement.bodyFatPercentage != null && (
                    <p className="text-sm mt-1">
                      {measurement.bodyFatPercentage}% body fat
                    </p>
                  )}
                  {measurement.waistCm != null && (
                    <p className="text-sm mt-1">
                      {measurement.waistCm} cm waist
                    </p>
                  )}
                  {measurement.weightKg == null &&
                    measurement.bodyFatPercentage == null &&
                    measurement.waistCm == null && (
                      <p className="text-sm">Body measurements recorded</p>
                    )}
                </div>
                <DeleteLogEntry
                  kind="BodyMeasurements"
                  id={measurement.id}
                  name="measurement"
                />
              </div>
              {measurement.notes && (
                <p className="text-sm text-muted-foreground mt-2 break-words">
                  {measurement.notes}
                </p>
              )}
            </div>
          </ViewTransition>
        ))
      ) : (
        <p className="text-muted-foreground text-sm py-5">
          No measurements logged for this day.
        </p>
      )}
      <LogEntryButton kind="measurement" date={date} className="text-link mt-3">
        Add measurement
      </LogEntryButton>
    </section>
  );
}
