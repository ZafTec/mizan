"use client";

import { Toaster as Sonner } from "sonner";

type ToasterProps = React.ComponentProps<typeof Sonner>;

const Toaster = ({ ...props }: ToasterProps) => {
  return (
    <Sonner
      theme="system"
      className="toaster group"
      toastOptions={{
        classNames: {
          toast:
            "group toast rounded-md border border-border bg-card text-card-foreground shadow-[var(--shadow-panel)]",
          title: "text-sm font-semibold text-card-foreground",
          description: "group-[.toast]:text-muted-foreground",
          actionButton:
            "group-[.toast]:bg-primary group-[.toast]:text-primary-foreground",
          cancelButton:
            "group-[.toast]:bg-muted group-[.toast]:text-muted-foreground",
          success: "border-teal/40 bg-teal-soft text-teal",
          info: "border-border bg-card text-card-foreground",
          warning: "border-warning/40 bg-warning-wash text-warning",
          error: "border-destructive/40 bg-danger-wash text-destructive",
        },
      }}
      {...props}
    />
  );
};

export { Toaster };
