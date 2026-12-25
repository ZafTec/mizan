"use client";

import { useEffect, useState } from "react";
import { clientApi } from "@/lib/api.client";
import {
  Dialog,
  DialogBody,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { appToast } from "@/lib/toast";
import type {
  TrainerPendingRequestDto,
  TrainerPendingRequestPagedResultDto,
} from "@/types/api-contracts";
import { getPagedItems } from "@/types/api-contracts";
import { ListSkeleton } from "@/components/ui/skeletons";
import { EmptyState } from "@/components/ui/states";

interface PermissionSettings {
  canViewNutrition: boolean;
  canViewWorkouts: boolean;
  canViewMeasurements: boolean;
  canMessage: boolean;
}

const PERMISSIONS: { key: keyof PermissionSettings; label: string }[] = [
  { key: "canViewNutrition", label: "See their nutrition" },
  { key: "canViewWorkouts", label: "See their workouts" },
  { key: "canViewMeasurements", label: "See their measurements" },
  { key: "canMessage", label: "Message them" },
];

export function TrainerPendingRequests() {
  const [requests, setRequests] = useState<TrainerPendingRequestDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [processingId, setProcessingId] = useState<string | null>(null);
  const [showPermissionsDialog, setShowPermissionsDialog] = useState(false);
  const [selectedRequest, setSelectedRequest] =
    useState<TrainerPendingRequestDto | null>(null);
  const [permissions, setPermissions] = useState<PermissionSettings>({
    canViewNutrition: true,
    canViewWorkouts: true,
    canViewMeasurements: false,
    canMessage: true,
  });
  async function fetchRequests() {
    try {
      const data = await clientApi<TrainerPendingRequestPagedResultDto>(
        "/api/Trainers/requests",
      );
      setRequests(getPagedItems(data));
    } catch (error) {
      console.error("Failed to fetch pending requests:", error);
      appToast.error(error, "Failed to load pending requests");
    } finally {
      setLoading(false);
    }
  }

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- loads once on mount; state changes come from the request
    fetchRequests();
  }, []);

  function handleAcceptClick(request: TrainerPendingRequestDto) {
    setSelectedRequest(request);
    setShowPermissionsDialog(true);
  }

  async function handleAcceptConfirm() {
    if (!selectedRequest?.relationshipId) return;

    setProcessingId(selectedRequest.relationshipId);
    try {
      await clientApi("/api/Trainers/respond", {
        method: "POST",
        body: {
          relationshipId: selectedRequest.relationshipId,
          accept: true,
          ...permissions,
        },
      });

      appToast.success(
        "Request Accepted",
        `${selectedRequest.clientName || selectedRequest.clientEmail} is now your client`,
      );

      setRequests((prev) =>
        prev.filter((r) => r.relationshipId !== selectedRequest.relationshipId),
      );
      setShowPermissionsDialog(false);
      setSelectedRequest(null);
    } catch (error) {
      console.error("Failed to accept request:", error);
      appToast.error(error, "Failed to accept request");
    } finally {
      setProcessingId(null);
    }
  }

  async function handleDecline(relationshipId: string) {
    setProcessingId(relationshipId);
    try {
      await clientApi("/api/Trainers/respond", {
        method: "POST",
        body: {
          relationshipId,
          accept: false,
        },
      });

      appToast.success("Request Declined", "The request has been declined");

      setRequests((prev) =>
        prev.filter((r) => r.relationshipId !== relationshipId),
      );
    } catch (error) {
      console.error("Failed to decline request:", error);
      appToast.error(error, "Failed to decline request");
    } finally {
      setProcessingId(null);
    }
  }

  if (loading) {
    return <ListSkeleton header={false} count={2} />;
  }

  if (requests.length === 0) {
    return <EmptyState>No requests waiting.</EmptyState>;
  }

  return (
    <>
      <ul className="border-t border-border">
        {requests.map((request) => {
          const busy =
            processingId === request.relationshipId || !request.relationshipId;
          return (
            <li
              key={request.relationshipId || request.clientId}
              className="ledger-row flex-wrap"
            >
              <div className="min-w-0 flex-1">
                <p className="break-words">
                  {request.clientName || request.clientEmail || "Someone"}
                </p>
                {request.requestedAt && (
                  <p className="text-xs text-muted-foreground">
                    Asked on{" "}
                    {new Date(request.requestedAt).toLocaleDateString()}
                  </p>
                )}
              </div>
              <div className="flex gap-2">
                <button
                  type="button"
                  className="btn-ghost btn-sm"
                  onClick={() =>
                    request.relationshipId &&
                    handleDecline(request.relationshipId)
                  }
                  disabled={busy}
                >
                  Decline
                </button>
                <button
                  type="button"
                  className="btn-secondary btn-sm"
                  onClick={() => handleAcceptClick(request)}
                  disabled={busy}
                >
                  Accept
                </button>
              </div>
            </li>
          );
        })}
      </ul>

      <Dialog
        open={showPermissionsDialog}
        onOpenChange={setShowPermissionsDialog}
      >
        <DialogContent>
          <DialogHeader>
            <DialogTitle>Accept this client</DialogTitle>
            <DialogDescription>
              Choose what you can see of{" "}
              {selectedRequest?.clientName || selectedRequest?.clientEmail}.
            </DialogDescription>
          </DialogHeader>

          <DialogBody>
            {PERMISSIONS.map(({ key, label }) => (
              <label
                key={key}
                className="flex min-h-11 items-center gap-3 text-sm"
              >
                <input
                  type="checkbox"
                  className="size-4 accent-teal"
                  checked={permissions[key]}
                  onChange={(event) => {
                    const { checked } = event.target;
                    setPermissions((prev) => ({ ...prev, [key]: checked }));
                  }}
                />
                {label}
              </label>
            ))}
          </DialogBody>

          <DialogFooter>
            <button
              className="btn-secondary"
              type="button"
              onClick={() => {
                setShowPermissionsDialog(false);
                setSelectedRequest(null);
              }}
            >
              Cancel
            </button>
            <button
              className="btn-primary"
              type="button"
              onClick={handleAcceptConfirm}
              disabled={processingId === selectedRequest?.relationshipId}
            >
              Accept
            </button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </>
  );
}
