"use client";

import { useEffect, useMemo, useState } from "react";
import { useRouter } from "next/navigation";
import { useDebounce } from "@/lib/hooks/useDebounce";
import {
  createCampaign,
  previewCampaignAudience,
  previewCampaignMessage,
  updateCampaign,
  type CampaignAudiencePreview,
  type CampaignPreview,
  type NotificationCampaign,
} from "@/lib/api/admin-notifications";
import {
  EMPTY_CAMPAIGN,
  campaignSchema,
  formOf,
  requestOf,
  type CampaignForm,
} from "@/lib/admin-notifications/schema";
import { fieldErrors } from "@/lib/admin-ops/schema";
import { appToast, getErrorMessage } from "@/lib/toast";
import {
  AudienceSection,
  CampaignBasics,
  MessageSection,
  TimingSection,
} from "./CampaignSections";
import ChannelPreviews from "./ChannelPreviews";
import { Reach } from "./Reach";
import { slugOf } from "@/lib/slug";
import { ErrorNote } from "@/components/ui/states";

/**
 * Writes a campaign or a lifecycle message: what it says, who it reaches,
 * when and where. The right column shows each channel's rendering and the
 * audience count as the administrator types, both from the API. Saving keeps
 * it a draft; it is started from its own page after a test and a confirmation.
 */
export default function CampaignEditor({
  campaign,
}: {
  campaign?: NotificationCampaign;
}) {
  const router = useRouter();
  const [form, setForm] = useState<CampaignForm>(
    campaign ? formOf(campaign) : EMPTY_CAMPAIGN,
  );
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [busy, setBusy] = useState(false);
  const [preview, setPreview] = useState<CampaignPreview | null>(null);
  const [audience, setAudience] = useState<CampaignAudiencePreview | null>(
    null,
  );
  const [audienceError, setAudienceError] = useState<string | null>(null);

  const set = <K extends keyof CampaignForm>(key: K, value: CampaignForm[K]) =>
    setForm((current) => ({ ...current, [key]: value }));
  const toggle = (key: "channels" | "plans" | "days", value: string) =>
    setForm((current) => ({
      ...current,
      [key]: current[key].includes(value)
        ? current[key].filter((v) => v !== value)
        : [...current[key], value],
    }));

  const request = useMemo(() => requestOf(form), [form]);
  const messageKey = useDebounce(
    JSON.stringify({
      purpose: request.purpose,
      message: request.message,
      channels: request.channels,
    }),
    400,
  );
  const audienceKey = useDebounce(
    JSON.stringify({
      purpose: request.purpose,
      audience: request.audience,
      channels: request.channels,
    }),
    500,
  );

  useEffect(() => {
    let live = true;
    previewCampaignMessage(JSON.parse(messageKey))
      .then((result) => live && setPreview(result))
      .catch(() => live && setPreview(null));
    return () => {
      live = false;
    };
  }, [messageKey]);

  useEffect(() => {
    let live = true;
    previewCampaignAudience(JSON.parse(audienceKey))
      .then((result) => {
        if (!live) return;
        setAudience(result);
        setAudienceError(null);
      })
      .catch((error) => {
        if (!live) return;
        setAudience(null);
        setAudienceError(
          getErrorMessage(error, "Could not count the audience"),
        );
      });
    return () => {
      live = false;
    };
  }, [audienceKey]);

  const save = async () => {
    const parsed = campaignSchema.safeParse(form);
    if (!parsed.success) {
      setErrors(fieldErrors(parsed.error));
      return;
    }
    setErrors({});
    setBusy(true);
    try {
      const saved = campaign
        ? await updateCampaign(campaign.id, request)
        : await createCampaign(request);
      appToast.success(campaign ? "Saved" : "Saved as a draft");
      router.push(`/admin/notifications/${slugOf(saved)}`);
      router.refresh();
    } catch (error) {
      setErrors({ form: getErrorMessage(error, "Could not save it") });
    } finally {
      setBusy(false);
    }
  };

  const section = { form, errors, set, toggle };

  return (
    <form
      className="grid gap-8 lg:grid-cols-[minmax(0,1fr)_22rem]"
      noValidate
      onSubmit={(e) => {
        e.preventDefault();
        void save();
      }}
      data-testid="campaign-editor"
    >
      <div className="min-w-0 space-y-8">
        <CampaignBasics {...section} />

        <MessageSection {...section} />

        <TimingSection {...section} />

        <AudienceSection {...section} />

        {errors.form && <ErrorNote>{errors.form}</ErrorNote>}
        <div className="flex flex-wrap justify-end gap-2">
          <button type="submit" className="btn-primary" disabled={busy}>
            {busy ? "Saving…" : campaign ? "Save changes" : "Save draft"}
          </button>
        </div>
      </div>

      <aside
        className="min-w-0 space-y-6 lg:sticky lg:top-20 lg:self-start"
        aria-label="Preview"
      >
        <Reach audience={audience} error={audienceError} />
        {preview && <ChannelPreviews preview={preview} />}
      </aside>
    </form>
  );
}
