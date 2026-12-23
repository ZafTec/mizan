import { permanentRedirect } from "next/navigation";

/** The lists index lives at /shopping-lists, next to each list (#327); this keeps the old address working. */
export default function OldShoppingListsAddress() {
  permanentRedirect("/shopping-lists");
}
