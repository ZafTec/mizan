"use client";

import { useState, type FormEvent } from "react";
import { useRouter } from "next/navigation";
import { Field } from "@/components/ui/field";
import { Modal } from "@/components/ui/dialog";
import { ErrorNote } from "@/components/ui/states";
import { changeList } from "@/components/motion/changeList";
import { appToast, getErrorMessage } from "@/lib/toast";
import { drinkVolume, updateDrink, type Drink } from "@/lib/api/hydration";
import { VolumeField } from "./VolumeField";
import { VOLUME_NEEDED } from "./DrinkLogForm";

/** Corrects a logged drink. The nutrition of one that is also in a meal follows its volume, which the API scales. */
export default function EditDrink({
  drink,
  onClose,
}: {
  drink: Pick<Drink, "id" | "name" | "volumeMl" | "diaryEntryId">;
  onClose: () => void;
}) {
  const router = useRouter();
  const [volume, setVolume] = useState(String(drink.volumeMl));
  const [name, setName] = useState(drink.name);
  const [invalid, setInvalid] = useState<string | null>(null);
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);

  async function save(event: FormEvent) {
    event.preventDefault();
    const volumeMl = drinkVolume(volume);
    setInvalid(volumeMl ? null : VOLUME_NEEDED);
    if (!volumeMl) return;
    setBusy(true);
    setError("");
    try {
      await updateDrink(drink.id, { volumeMl, name: name.trim() || null });
      appToast.success(`${name.trim() || drink.name} updated`);
      onClose();
      changeList(() => router.refresh());
    } catch (cause) {
      setError(getErrorMessage(cause, "Could not change this drink."));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Modal
      open
      onClose={onClose}
      title={`Change ${drink.name}`}
      description={
        drink.diaryEntryId
          ? "It is also in your meals. Its calories change with the amount."
          : undefined
      }
      closeOnOverlayClick={!busy}
    >
      <form onSubmit={save} className="space-y-4" noValidate>
        <VolumeField value={volume} onChange={setVolume} error={invalid} />
        <Field label="Drink">
          <input
            value={name}
            onChange={(event) => setName(event.target.value)}
            maxLength={100}
            autoComplete="off"
            className="input min-h-11 w-full"
          />
        </Field>
        {error && <ErrorNote>{error}</ErrorNote>}
        <div className="flex gap-3">
          <button
            type="submit"
            className="btn-primary min-h-11 flex-1"
            disabled={busy}
          >
            {busy ? "Saving…" : "Save"}
          </button>
          <button
            type="button"
            className="btn-ghost min-h-11"
            onClick={onClose}
          >
            Cancel
          </button>
        </div>
      </form>
    </Modal>
  );
}
