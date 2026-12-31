"use client";

import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
  type ReactNode,
  type RefObject,
} from "react";
import { useSearchParams } from "next/navigation";
import { AiChat } from "@/components/Layout/onDemand";
import { Icon } from "@/components/ui/icon";
import { SidePanel, useSidePanel } from "@/components/panels/SidePanel";

/**
 * The assistant is a side panel beside whatever the person is doing, not a page they leave for
 * (#124). The [side panel host](../panels/SidePanel.tsx) decides whether it is open; this keeps
 * the conversation it shows and the words not yet sent in each one, remembered per person in
 * this browser, so a tab closed mid-sentence reopens with them.
 */
interface AssistantState {
  open: boolean;
  threadId: string | null;
  openPanel: (threadId?: string | null) => void;
  close: () => void;
  toggle: () => void;
  setThreadId: (id: string | null) => void;
  draftFor: (threadId: string | null) => string;
  setDraft: (threadId: string | null, text: string) => void;
  launcher: RefObject<HTMLButtonElement | null>;
}

const AssistantContext = createContext<AssistantState | null>(null);

export const ASSISTANT_PANEL_ID = "assistant-panel";

export function useAssistant() {
  const state = useContext(AssistantContext);
  if (!state) throw new Error("useAssistant needs an AssistantProvider");
  return state;
}

function storageKey(userId: string) {
  return `mizan.assistant.${userId}`;
}

function rememberedThread(userId: string): string | null {
  try {
    const raw = window.localStorage.getItem(storageKey(userId));
    const value = raw ? JSON.parse(raw) : null;
    return typeof value?.threadId === "string" ? value.threadId : null;
  } catch {
    return null;
  }
}

// Unsent words by conversation ("new" for one not yet started). A few are kept; the oldest go first.
const MAX_DRAFTS = 20;

function draftsKey(userId: string) {
  return `mizan.assistant.${userId}.drafts`;
}

function readDrafts(userId: string): Record<string, string> {
  try {
    const raw = window.localStorage.getItem(draftsKey(userId));
    const value = raw ? JSON.parse(raw) : null;
    return value && typeof value === "object" && !Array.isArray(value)
      ? value
      : {};
  } catch {
    return {};
  }
}

function writeDraft(userId: string, threadId: string | null, text: string) {
  try {
    const key = threadId ?? "new";
    const kept = Object.entries(readDrafts(userId))
      .filter(([id]) => id !== key)
      .slice(-(MAX_DRAFTS - 1));
    const drafts = Object.fromEntries(
      text.trim() ? [...kept, [key, text]] : kept,
    );
    if (Object.keys(drafts).length === 0)
      window.localStorage.removeItem(draftsKey(userId));
    else window.localStorage.setItem(draftsKey(userId), JSON.stringify(drafts));
  } catch {
    // Without storage a draft lasts as long as the page.
  }
}

export function AssistantProvider({
  userId,
  children,
}: {
  userId: string;
  children: ReactNode;
}) {
  const panels = useSidePanel();
  const searchParams = useSearchParams();
  const [threadId, setThreadId] = useState<string | null>(null);
  const [restored, setRestored] = useState(false);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- browser storage is read after hydration
    setThreadId(rememberedThread(userId));
    setRestored(true);
  }, [userId]);

  useEffect(() => {
    if (!restored) return;
    try {
      window.localStorage.setItem(
        storageKey(userId),
        JSON.stringify({ threadId }),
      );
    } catch {
      // Remembering is a convenience; a browser that refuses still has a working panel.
    }
  }, [restored, userId, threadId]);

  // `/ai?thread=<slug>` arrives as `?panel=assistant&thread=<slug>`; the host opens the panel.
  // An older link with the conversation's id opens it too (#287).
  const linkedThread =
    searchParams.get("panel") === "assistant"
      ? searchParams.get("thread")
      : null;
  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- the address names the conversation once
    if (restored && linkedThread) setThreadId(linkedThread);
  }, [restored, linkedThread]);

  const { active, open, close, toggle, launcher } = panels;
  const openPanel = useCallback(
    (id?: string | null) => {
      if (id !== undefined) setThreadId(id);
      open("assistant");
    },
    [open],
  );
  const toggleAssistant = useCallback(() => toggle("assistant"), [toggle]);
  const draftFor = useCallback(
    (id: string | null) => readDrafts(userId)[id ?? "new"] ?? "",
    [userId],
  );
  const setDraft = useCallback(
    (id: string | null, text: string) => writeDraft(userId, id, text),
    [userId],
  );

  const value = useMemo(
    () => ({
      open: active === "assistant",
      threadId,
      openPanel,
      close,
      toggle: toggleAssistant,
      setThreadId,
      draftFor,
      setDraft,
      launcher: launcher("assistant"),
    }),
    [
      active,
      threadId,
      openPanel,
      close,
      toggleAssistant,
      draftFor,
      setDraft,
      launcher,
    ],
  );

  return (
    <AssistantContext.Provider value={value}>
      {children}
    </AssistantContext.Provider>
  );
}

export function AssistantLauncher() {
  const { open, toggle, launcher } = useAssistant();
  return (
    <button
      ref={launcher}
      type="button"
      onClick={toggle}
      aria-expanded={open}
      aria-controls={ASSISTANT_PANEL_ID}
      className="inline-flex min-h-11 min-w-11 shrink-0 items-center justify-center whitespace-nowrap rounded-md border border-border px-3.5 text-[13px] font-medium text-foreground transition-[background-color,scale] duration-fast ease-out hover:bg-muted active:scale-[0.985] aria-expanded:bg-muted max-sm:px-0"
    >
      <Icon name="messageCircle" size={18} className="sm:hidden" />
      <span className="max-sm:sr-only">Ask Mizan</span>
    </button>
  );
}

export function AssistantPanel() {
  const { threadId, setThreadId, draftFor, setDraft } = useAssistant();
  return (
    <SidePanel name="assistant" id={ASSISTANT_PANEL_ID} label="Mizan assistant">
      {({ phone, focusToken, close }) => (
        <AiChat
          threadId={threadId}
          onThreadChange={setThreadId}
          onClose={close}
          phone={phone}
          focusToken={focusToken}
          draftFor={draftFor}
          onDraftChange={setDraft}
        />
      )}
    </SidePanel>
  );
}
