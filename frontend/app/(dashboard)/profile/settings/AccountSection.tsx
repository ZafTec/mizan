"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import Image from "next/image";
import { useSession } from "@/lib/auth-client";
import { useSaveStatus } from "@/lib/hooks/useSaveStatus";
import { useImageUpload } from "@/components/ImageUpload";
import { appToast } from "@/lib/toast";
import { saveAccount } from "./saveAccount";
import { Section, SavedNote } from "./SettingsSection";

export function AccountSection() {
  const { data: session } = useSession();
  const router = useRouter();
  const user = session!.user;
  const [name, setName] = useState(user.name ?? "");
  const [savedName, setSavedName] = useState(user.name ?? "");
  const [image, setImage] = useState(user.image ?? "");
  const [savedImage, setSavedImage] = useState(user.image ?? "");
  const nameStatus = useSaveStatus();
  const imageStatus = useSaveStatus();

  const avatarUpload = useImageUpload({
    folder: "avatars",
    onUploaded: (url) => void saveImage(url),
  });

  async function saveName() {
    const next = name.trim();
    if (next === savedName.trim()) return;
    try {
      await nameStatus.track(() => saveAccount({ name: next || null }));
      setSavedName(next);
      router.refresh();
    } catch (error) {
      appToast.error(error, "Could not save your name");
    }
  }

  async function saveImage(next: string) {
    const trimmed = next.trim();
    setImage(trimmed);
    if (trimmed === savedImage) return;
    try {
      await imageStatus.track(() => saveAccount({ image: trimmed || null }));
      setSavedImage(trimmed);
      router.refresh();
    } catch (error) {
      setImage(savedImage);
      appToast.error(error, "Could not save your photo");
    }
  }

  const uploading = avatarUpload.uploading || imageStatus.status === "saving";

  return (
    <Section
      id="account"
      title="Account"
      aside={
        <span className="text-xs text-muted-foreground">
          Changes save as you go
        </span>
      }
    >
      <form
        className="setting-row"
        onSubmit={(event) => {
          event.preventDefault();
          void saveName();
        }}
      >
        <label htmlFor="settings-name" className="setting-label">
          Display name
        </label>
        <div className="flex items-center gap-3">
          <input
            id="settings-name"
            type="text"
            className="input min-w-0 flex-1"
            value={name}
            autoComplete="name"
            onChange={(event) => setName(event.target.value)}
            onBlur={() => void saveName()}
            placeholder="Your name"
          />
          <SavedNote text={nameStatus.text} />
        </div>
      </form>

      <div className="setting-row">
        <span className="setting-label">Email</span>
        <div className="min-w-0">
          <p className="truncate text-[15px]">{user.email}</p>
          <p className="text-xs text-muted-foreground">
            Email changes are not available yet.
          </p>
        </div>
      </div>

      <div className="setting-row">
        <span className="setting-label">Photo</span>
        <div className="flex flex-wrap items-center gap-3">
          <Avatar image={image} fallback={name || user.email} />
          {avatarUpload.input}
          <button
            type="button"
            onClick={avatarUpload.open}
            disabled={uploading}
            className="btn-secondary min-h-11"
          >
            {uploading ? "Saving photo…" : "Upload a photo"}
          </button>
          <SavedNote text={imageStatus.text} />
        </div>
      </div>

      <form
        className="setting-row"
        onSubmit={(event) => {
          event.preventDefault();
          void saveImage(image);
        }}
      >
        <label htmlFor="settings-image" className="setting-label">
          Photo address
        </label>
        <input
          id="settings-image"
          type="url"
          inputMode="url"
          className="input w-full"
          value={image}
          onChange={(event) => setImage(event.target.value)}
          onBlur={() => void saveImage(image)}
          placeholder="https://…"
        />
      </form>
    </Section>
  );
}

function Avatar({ image, fallback }: { image: string; fallback: string }) {
  if (image)
    return (
      <span className="relative h-11 w-11 shrink-0 overflow-hidden rounded-full">
        <Image src={image} alt="" fill sizes="44px" className="object-cover" />
      </span>
    );
  return (
    <span
      aria-hidden="true"
      className="flex h-11 w-11 shrink-0 items-center justify-center rounded-full bg-hair font-semibold"
    >
      {fallback.charAt(0).toUpperCase()}
    </span>
  );
}
