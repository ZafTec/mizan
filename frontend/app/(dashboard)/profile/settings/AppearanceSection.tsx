"use client";

import { useTheme } from "@/lib/hooks/useTheme";
import { useSaveStatus } from "@/lib/hooks/useSaveStatus";
import { appToast } from "@/lib/toast";
import { cn } from "@/lib/utils";
import { ToggleRow } from "@/components/ui/toggle-row";
import { Section, SavedNote } from "./SettingsSection";

const THEMES = [
  { value: "light", label: "Light" },
  { value: "dark", label: "Dark" },
  { value: "system", label: "Device" },
] as const;

export function AppearanceSection() {
  const { settings, persistSettings } = useTheme();
  const status = useSaveStatus();

  async function change(updates: Parameters<typeof persistSettings>[0]) {
    try {
      await status.track(() => persistSettings(updates));
    } catch (error) {
      appToast.error(error, "Could not save your appearance");
    }
  }

  return (
    <Section
      id="appearance"
      title="Appearance"
      aside={<SavedNote text={status.text} />}
    >
      <div className="setting-row">
        <span id="theme-label" className="setting-label">
          Theme
        </span>
        <div
          role="radiogroup"
          aria-labelledby="theme-label"
          className="inline-flex w-full max-w-sm border border-input sm:w-auto"
        >
          {THEMES.map((option) => (
            <button
              key={option.value}
              type="button"
              role="radio"
              aria-checked={settings.theme === option.value}
              onClick={() => void change({ theme: option.value })}
              className={cn(
                "min-h-11 flex-1 border-l border-input px-4 text-sm first:border-l-0 sm:flex-none",
                settings.theme === option.value
                  ? "bg-foreground font-medium text-background"
                  : "text-muted-foreground hover:bg-hair",
              )}
            >
              {option.label}
            </button>
          ))}
        </div>
      </div>
      <div className="border-b border-border">
        <ToggleRow
          label="Compact mode"
          description="Tighter spacing for denser pages."
          checked={settings.compactMode}
          onChange={(compactMode) => void change({ compactMode })}
        />
        <ToggleRow
          label="Reduce animations"
          description="Keep motion to a minimum across the app."
          checked={settings.reduceAnimations}
          onChange={(reduceAnimations) => void change({ reduceAnimations })}
        />
      </div>
    </Section>
  );
}
