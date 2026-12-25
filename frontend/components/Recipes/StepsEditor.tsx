"use client";

import { useId, useRef, useState, ViewTransition } from "react";
import { flushSync } from "react-dom";
import { ArrowDown, ArrowUp, Trash2 } from "lucide-react";
import { changeList } from "@/components/motion/changeList";
import { rowMotion } from "@/components/motion/list";
import {
  moveRow,
  newRow,
  splitRow,
  type StepRow,
} from "@/lib/recipes/step-rows";
import { Field } from "@/components/ui/field";
import { ErrorNote } from "@/components/ui/states";

/** The API's limits; see RecipeMethod. */
const MAX_STEP = 1000;
const MAX_PART = 60;

export type MethodDraft = { rows: StepRow[]; notes: string };

/** What to call each row: steps count on through the parts. */
function nameRows(rows: StepRow[]): Map<number, string> {
  let steps = 0;
  let parts = 0;
  return new Map(
    rows.map((row) => [
      row.key,
      row.kind === "step" ? `Step ${++steps}` : `Part ${++parts}`,
    ]),
  );
}

/**
 * Writes a recipe's method: one field for each step, and the name of a part
 * (sauce, filling) above the steps it holds. Enter starts the next step, and a
 * whole method pasted into one field becomes a step for each line.
 */
export default function StepsEditor({
  value,
  onChange,
}: {
  value: MethodDraft;
  onChange: (value: MethodDraft) => void;
}) {
  const id = useId();
  const { rows, notes } = value;
  const names = nameRows(rows);
  const [said, setSaid] = useState("");
  const fields = useRef(new Map<number, HTMLTextAreaElement>());

  const setRows = (next: StepRow[]) => onChange({ rows: next, notes });

  /** Changes the rows and puts the caret in one of them, in the same tap, so a phone keeps its keyboard up. */
  function writeIn(next: StepRow[], key: number, caret: "start" | "end") {
    flushSync(() => setRows(next));
    const field = fields.current.get(key);
    field?.focus();
    const at = caret === "start" ? 0 : (field?.value.length ?? 0);
    field?.setSelectionRange(at, at);
  }

  function write(row: StepRow, text: string) {
    const index = rows.indexOf(row);
    if (!text.includes("\n")) {
      setRows(rows.with(index, { ...row, text }));
      return;
    }
    const split = splitRow(row, text);
    const last = split.at(-1)!;
    writeIn(
      rows.toSpliced(index, 1, ...split),
      last.key,
      split.length > 2 ? "end" : "start",
    );
  }

  function add(kind: StepRow["kind"]) {
    const row = newRow(kind);
    writeIn([...rows, row], row.key, "start");
  }

  function move(row: StepRow, by: -1 | 1) {
    const next = moveRow(rows, row.key, by);
    if (next === rows) return;
    changeList(() => setRows(next));
    const name = nameRows(next).get(row.key);
    setSaid(
      row.kind === "part"
        ? `${names.get(row.key)} moved ${by < 0 ? "up" : "down"}`
        : name === names.get(row.key)
          ? `${name} moved to another part`
          : `${names.get(row.key)} is now ${name}`,
    );
  }

  function remove(row: StepRow, focusField: boolean) {
    const index = rows.indexOf(row);
    const next = rows.toSpliced(index, 1);
    const beside = next[Math.max(0, index - 1)];
    if (focusField && beside) {
      writeIn(next, beside.key, "end");
      return;
    }
    flushSync(() => setRows(next));
    setSaid(`${names.get(row.key)} removed`);
    // The button that was pressed is gone: focus goes to the next one, not to a field that opens a keyboard.
    document
      .getElementById(
        beside
          ? `${id}-remove-${(next[index] ?? beside).key}`
          : `${id}-add-step`,
      )
      ?.focus();
  }

  return (
    <div>
      <ol className="space-y-3">
        {rows.map((row, index) => (
          <ViewTransition key={row.key} {...rowMotion}>
            <Row
              id={`${id}-row-${row.key}`}
              removeId={`${id}-remove-${row.key}`}
              row={row}
              name={names.get(row.key)!}
              first={index === 0}
              last={index === rows.length - 1}
              fieldRef={(node) => {
                if (node) fields.current.set(row.key, node);
                else fields.current.delete(row.key);
              }}
              onText={(text) => write(row, text)}
              onEstimated={(estimated) =>
                setRows(rows.with(index, { ...row, estimated }))
              }
              onMove={(by) => move(row, by)}
              onRemove={(focusField) => remove(row, focusField)}
            />
          </ViewTransition>
        ))}
      </ol>
      <div className="mt-2 flex flex-wrap gap-x-6">
        <button
          id={`${id}-add-step`}
          type="button"
          className="text-link min-h-11!"
          onClick={() => add("step")}
        >
          Add a step
        </button>
        <button
          type="button"
          className="text-link min-h-11!"
          onClick={() => add("part")}
        >
          Add a part, such as a sauce
        </button>
      </div>
      <Field label="Notes (optional)" className="mt-4">
        <textarea
          id={`${id}-notes`}
          className="input field-sizing-content min-h-20 text-base!"
          value={notes}
          onChange={(event) => onChange({ rows, notes: event.target.value })}
          placeholder="Tips and storage, one to a line"
        />
      </Field>
      <p className="sr-only" role="status">
        {said}
      </p>
    </div>
  );
}

function Row({
  id,
  removeId,
  row,
  name,
  first,
  last,
  fieldRef,
  onText,
  onEstimated,
  onMove,
  onRemove,
}: {
  id: string;
  removeId: string;
  row: StepRow;
  name: string;
  first: boolean;
  last: boolean;
  fieldRef: (node: HTMLTextAreaElement | null) => void;
  onText: (text: string) => void;
  onEstimated: (estimated: boolean) => void;
  onMove: (by: -1 | 1) => void;
  onRemove: (focusField: boolean) => void;
}) {
  // The box stays after it is unticked, so a slip can be put right.
  const [wasEstimated] = useState(row.estimated);
  const part = row.kind === "part";
  // The arrows stay in place at either end: a disabled button would drop the focus of the person moving a row.
  const arrow =
    "icon-button aria-disabled:opacity-35 aria-disabled:hover:bg-transparent";
  return (
    <li className="grid grid-cols-[minmax(0,1fr)_auto] items-center gap-x-3 sm:items-start">
      <label htmlFor={id} className="text-sm font-medium sm:col-span-2">
        {name}
        {part && (
          <span className="font-normal text-muted-foreground">
            {" "}
            · names the steps below it
          </span>
        )}
      </label>
      <textarea
        id={id}
        ref={fieldRef}
        rows={1}
        className={`input order-last col-span-2 field-sizing-content resize-none text-base! leading-relaxed sm:order-none sm:col-span-1 sm:mt-1.5 ${part ? "font-semibold" : ""}`}
        value={row.text}
        onChange={(event) => onText(event.target.value)}
        onKeyDown={(event) => {
          if (event.key !== "Backspace" || row.text || (first && last)) return;
          event.preventDefault();
          onRemove(true);
        }}
        aria-invalid={row.text.length > (part ? MAX_PART : MAX_STEP)}
        placeholder={part ? "e.g. Sauce" : "e.g. Fry the onion for 5 minutes."}
      />
      <div className="-mr-2 flex sm:mt-2.5">
        <button
          type="button"
          className={arrow}
          aria-label={`Move ${name.toLowerCase()} up`}
          aria-disabled={first}
          onClick={() => onMove(-1)}
        >
          <ArrowUp aria-hidden="true" size={18} strokeWidth={1.7} />
        </button>
        <button
          type="button"
          className={arrow}
          aria-label={`Move ${name.toLowerCase()} down`}
          aria-disabled={last}
          onClick={() => onMove(1)}
        >
          <ArrowDown aria-hidden="true" size={18} strokeWidth={1.7} />
        </button>
        <button
          id={removeId}
          type="button"
          className="icon-button-destructive"
          aria-label={`Remove ${name.toLowerCase()}`}
          onClick={() => onRemove(false)}
        >
          <Trash2 aria-hidden="true" size={18} strokeWidth={1.7} />
        </button>
      </div>
      {wasEstimated && (
        <label className="order-last col-span-2 flex min-h-11 w-fit items-center gap-2.5 text-sm text-muted-foreground">
          <input
            type="checkbox"
            className="size-4 accent-teal"
            checked={row.estimated}
            onChange={(event) => onEstimated(event.target.checked)}
          />
          Marked as an estimate
        </label>
      )}
      {row.text.length > (part ? MAX_PART : MAX_STEP) && (
        <ErrorNote className="order-last col-span-2 mt-2">
          {part
            ? `A part's name can hold ${MAX_PART} characters.`
            : `A step can hold ${MAX_STEP} characters. Press Enter where it can be split.`}
        </ErrorNote>
      )}
    </li>
  );
}
