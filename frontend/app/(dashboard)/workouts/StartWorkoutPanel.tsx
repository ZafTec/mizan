"use client";

import { RemindMeButton } from "@/components/reminders/RemindMeButton";
import type { WorkoutSummaryDto, WorkoutTemplateDto } from "@/types/workout";
import { groupTemplates, templateSummary } from "./WorkoutOverview";
import { EmptyState } from "@/components/ui/states";

const START_ROW =
  "flex min-h-20 w-full items-center gap-5 px-4 py-4 text-left hover:bg-muted [&>svg]:shrink-0 [&>svg]:text-muted-foreground";

export default function StartWorkoutPanel({
  templates,
  lastWorkout,
  onTemplate,
  onRepeat,
  onEmpty,
}: {
  templates: WorkoutTemplateDto[];
  lastWorkout?: WorkoutSummaryDto;
  onTemplate: (id: string) => void;
  onRepeat: (workout: WorkoutSummaryDto) => void;
  onEmpty: () => void;
}) {
  // Your own sessions that come next lead; built-in programs only when you have none of your own.
  const own = templates.filter((template) => !template.isBuiltIn);
  const nextUp = (own.length ? own : templates).filter(
    (template) => template.isNext,
  );
  const rest = templates.filter((template) => !nextUp.includes(template));

  return (
    <div className="space-y-8">
      <div className="border-y divide-y">
        <button className={START_ROW} onClick={onEmpty}>
          <span className="flex-1">
            <span className="block font-semibold">Empty workout</span>
            <span className="block text-sm text-muted-foreground mt-1">
              Add exercises and record sets as you train.
            </span>
          </span>
        </button>
        {lastWorkout && (
          <button className={START_ROW} onClick={() => onRepeat(lastWorkout)}>
            <span className="flex-1">
              <span className="block font-semibold">Repeat last workout</span>
              <span className="block text-sm text-muted-foreground mt-1">
                {lastWorkout.name || "Previous workout"}
              </span>
            </span>
          </button>
        )}
      </div>
      <section id="programs">
        <header className="log-section-header">
          <h2>Next up</h2>
        </header>
        {nextUp.length ? (
          <TemplateRows templates={nextUp} onTemplate={onTemplate} />
        ) : (
          <EmptyState>
            No saved templates yet. Start an empty workout to build your
            session, or make a template under Templates.
          </EmptyState>
        )}
      </section>
      {rest.length > 0 && (
        <details>
          <summary className="min-h-11 cursor-pointer text-sm font-medium">
            All templates ({rest.length})
          </summary>
          <div className="mt-3 space-y-6">
            {groupTemplates(rest).map((group) => (
              <div key={group.key}>
                <p className="eyebrow mb-1">{group.title}</p>
                <TemplateRows
                  templates={group.templates}
                  onTemplate={onTemplate}
                />
              </div>
            ))}
          </div>
        </details>
      )}
    </div>
  );
}

function TemplateRows({
  templates,
  onTemplate,
}: {
  templates: WorkoutTemplateDto[];
  onTemplate: (id: string) => void;
}) {
  return (
    <ul className="divide-y border-b">
      {templates.map((template) => (
        <li
          key={template.id}
          className="flex items-center gap-2 pr-4 hover:bg-muted"
        >
          <button
            className={`${START_ROW} hover:bg-transparent`}
            onClick={() => onTemplate(template.id)}
          >
            <span className="min-w-0 flex-1">
              <span className="block font-medium">{template.name}</span>
              <span className="mt-1 line-clamp-2 block text-sm text-muted-foreground">
                {[template.programName, templateSummary(template)]
                  .filter(Boolean)
                  .join(" · ")}
              </span>
            </span>
          </button>
          <RemindMeButton
            heading={`Remind me to train: ${template.name}`}
            base={{ kind: "workout", workoutTemplateId: template.id }}
            className="btn-ghost btn-sm shrink-0"
          />
        </li>
      ))}
    </ul>
  );
}
