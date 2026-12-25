"use client";

import { useRouter } from "next/navigation";
import Link from "next/link";
import { useSession } from "@/lib/auth-client";
import { useSectionInView } from "@/lib/hooks/useSectionInView";
import { FormSkeleton } from "@/components/ui/skeletons";
import TimeZoneField from "@/components/appearance/TimeZoneField";
import PriceRegionField from "@/components/prices/PriceRegionField";
import { AiSettings } from "@/components/ai/AiSettings";
import { SECTION_IDS, SectionNav, Section } from "./SettingsSection";
import { AccountSection } from "./AccountSection";
import {
  NotificationsSection,
  RemindersSection,
  AppsSection,
} from "./LinkSections";
import { AppearanceSection } from "./AppearanceSection";
import { SecuritySection } from "./SecuritySection";
import { DataSection } from "./DataSection";

/**
 * Every account setting on one ruled page (design board Settings.dc.html):
 * grouped sections with an anchor list, one row per setting, and changes that
 * save as they are made with "Saved" beside them. The assistant section is the
 * one the panel and the bots link to (#assistant).
 */
export default function ProfileSettingsPage() {
  const { data: session, isPending } = useSession();
  const router = useRouter();
  const active = useSectionInView(SECTION_IDS);

  if (isPending) {
    return <FormSkeleton />;
  }

  if (!session?.user) {
    router.push("/login");
    return null;
  }

  return (
    <div className="log-page" data-testid="settings-page">
      <header className="log-page-header">
        <div>
          <Link href="/profile" className="text-link">
            Profile
          </Link>
          <h1 className="mt-1">Settings</h1>
          <p className="mt-1.5 text-muted-foreground">
            Your account, your day and what Mizan may do.
          </p>
        </div>
      </header>

      <div className="flex flex-col gap-8 lg:flex-row lg:items-start lg:gap-10">
        <SectionNav active={active} />

        <div className="min-w-0 flex-1 space-y-12">
          <AccountSection />
          <Section id="day" title="Your day and prices">
            <TimeZoneField current={session.user.timeZoneId ?? null} />
            <PriceRegionField />
          </Section>
          <Section
            id="assistant"
            title="Assistant"
            aside={
              <a href="#assistant-usage" className="text-link">
                Usage today
              </a>
            }
            lead="The same choices the assistant asks for in chat. Each one saves as you switch it."
          >
            <AiSettings />
          </Section>
          <NotificationsSection />
          <RemindersSection />
          <AppsSection />
          <AppearanceSection />
          <SecuritySection />
          <DataSection />
        </div>
      </div>
    </div>
  );
}
