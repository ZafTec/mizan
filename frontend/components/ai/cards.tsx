"use client";

import type { MouseEvent } from "react";
import Image from "next/image";
import * as Dialog from "@radix-ui/react-dialog";
import { X } from "lucide-react";
import type { AiConsentRequirement } from "@/lib/api/ai";
import { describeRequirement } from "@/components/ai/AiPermissionGate";
import { cn } from "@/lib/utils";
import type { Confirmation } from "./chat";

/**
 * A reply whose tool call the person's consent refused. One button turns on the switch it named
 * and nothing else; once on, the question can go again.
 */
export function PermissionNeeded({
  requirement,
  allowed,
  busy,
  onAllow,
  onSendAgain,
}: {
  requirement: AiConsentRequirement;
  allowed: boolean;
  busy: boolean;
  onAllow: () => void;
  onSendAgain: () => void;
}) {
  const words = describeRequirement(requirement);
  return (
    <div
      role="group"
      aria-label="Permission needed"
      className="w-full max-w-[92%] space-y-2 rounded-md border border-border bg-muted/40 px-3.5 py-3 text-sm transition-opacity duration-medium ease-out starting:opacity-0"
    >
      <p className="font-medium">{allowed ? "Allowed" : words.title}</p>
      <p className="text-muted-foreground">
        {allowed
          ? "Send the question again and it can do it now."
          : "Turn on just this, and ask again. You can change it any time in Settings."}
      </p>
      {allowed ? (
        <button
          type="button"
          onClick={onSendAgain}
          disabled={busy}
          className="btn-secondary"
        >
          Send again
        </button>
      ) : (
        <button
          type="button"
          onClick={onAllow}
          disabled={busy}
          className="btn-primary"
        >
          {words.action}
        </button>
      )}
    </div>
  );
}

/**
 * The assistant asks before it acts. The run waits for this answer; once given, or once the reply
 * has finished without it, the card only says what happened.
 */
export function ConfirmationCard({
  confirmation,
  onAnswer,
}: {
  confirmation: Confirmation;
  onAnswer: (approve: boolean) => void;
}) {
  const { question, fields, state } = confirmation;
  const answerable = state === "open" || state === "sending";
  return (
    <div
      role="group"
      aria-label="Confirm before it acts"
      className="w-full max-w-[92%] space-y-2 rounded-md border border-border bg-muted/40 px-3.5 py-3 text-sm transition-opacity duration-medium ease-out starting:opacity-0"
    >
      <p className="font-medium">{question}</p>
      {fields.length > 0 && (
        <dl className="grid grid-cols-[auto_1fr] gap-x-3 gap-y-1">
          {fields.map((field) => (
            <div key={field.label} className="contents">
              <dt className="text-muted-foreground">{field.label}</dt>
              <dd className="min-w-0 break-words">{field.value}</dd>
            </div>
          ))}
        </dl>
      )}
      {answerable ? (
        <div className="flex flex-wrap gap-2">
          <button
            type="button"
            onClick={() => onAnswer(true)}
            disabled={state === "sending"}
            className="btn-primary"
          >
            Approve
          </button>
          <button
            type="button"
            onClick={() => onAnswer(false)}
            disabled={state === "sending"}
            className="btn-secondary"
          >
            Decline
          </button>
        </div>
      ) : (
        <p className="text-muted-foreground">
          {state === "approved"
            ? "Approved."
            : state === "declined"
              ? "Declined."
              : "No longer waiting for an answer."}
        </p>
      )}
    </div>
  );
}

/**
 * Only addresses a browser can show as a picture reach an image: the preview blob, an inline image, a hosted
 * photo, or a path on this site. Rendered through next/image without optimization, since these are the
 * person's own photos and previews rather than site assets. By default the parent sets the box and `fill`
 * fits it; `inline` keeps the photo's own proportions for a transcript line, bounded by its class names.
 */
export function PictureImage({
  src,
  alt,
  className,
  inline = false,
  onClick,
}: {
  src: string;
  alt: string;
  className?: string;
  inline?: boolean;
  onClick?: (event: MouseEvent<HTMLImageElement>) => void;
}) {
  if (!(
    src.startsWith("blob:") ||
    src.startsWith("data:image/") ||
    src.startsWith("https://") ||
    src.startsWith("http://") ||
    src.startsWith("/")
  ))
    return null;
  if (inline)
    return (
      <Image
        src={src}
        alt={alt}
        width={640}
        height={480}
        unoptimized
        loading="lazy"
        className={cn("h-auto w-auto", className)}
        onClick={onClick}
      />
    );
  return (
    <Image
      src={src}
      alt={alt}
      fill
      unoptimized
      sizes="100vw"
      className={className}
      onClick={onClick}
    />
  );
}

export function Lightbox({
  image,
  onClose,
}: {
  image: { src: string; label: string } | null;
  onClose: () => void;
}) {
  return (
    <Dialog.Root
      open={image !== null}
      onOpenChange={(open) => !open && onClose()}
    >
      <Dialog.Portal>
        <Dialog.Overlay className="fixed inset-0 z-[110] bg-black/80" />
        <Dialog.Content
          aria-describedby={undefined}
          className="fixed inset-0 z-[111] flex items-center justify-center p-4"
          onClick={onClose}
        >
          <Dialog.Title className="sr-only">
            {image?.label ?? "Photo"}
          </Dialog.Title>
          {image && (
            <div
              className="relative h-[90dvh] w-[92vw] max-w-5xl"
              onClick={(event) => event.stopPropagation()}
            >
              <PictureImage
                src={image.src}
                alt={image.label}
                className="rounded-sm object-contain"
              />
            </div>
          )}
          <Dialog.Close
            aria-label="Close photo"
            className="absolute right-3 top-3 flex h-11 w-11 items-center justify-center rounded-sm bg-black/60 text-white hover:bg-black/80"
          >
            <X aria-hidden="true" size={22} strokeWidth={1.7} />
          </Dialog.Close>
        </Dialog.Content>
      </Dialog.Portal>
    </Dialog.Root>
  );
}
