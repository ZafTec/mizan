import Loading from "@/components/Loading";

/**
 * The form's one filled action, full width under the fields. While the
 * request runs it says what is happening and cannot be pressed twice.
 */
export function SubmitButton({
  pending,
  pendingLabel,
  children,
  testId,
}: {
  pending: boolean;
  pendingLabel: string;
  children: React.ReactNode;
  testId?: string;
}) {
  return (
    <button
      type="submit"
      disabled={pending}
      aria-busy={pending || undefined}
      data-testid={testId}
      className="btn-primary min-h-12 w-full"
    >
      {pending ? (
        <>
          <Loading size="sm" color="currentColor" />
          {pendingLabel}
        </>
      ) : (
        children
      )}
    </button>
  );
}
