import DirectionalTransition from "@/components/motion/DirectionalTransition";
import { ListSkeleton } from "@/components/ui/skeletons";

export default function Loading() {
  return (
    <DirectionalTransition fallback>
      <ListSkeleton />
    </DirectionalTransition>
  );
}
