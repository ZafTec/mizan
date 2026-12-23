import { ListSkeleton } from "@/components/ui/skeletons";

export default function Loading() {
  return (
    <div className="mx-auto max-w-[900px]">
      <ListSkeleton count={5} />
    </div>
  );
}
