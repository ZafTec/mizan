import DirectionalTransition from "@/components/motion/DirectionalTransition";
import MiniAppGate from "@/components/tg/MiniAppGate";
import MiniAppShoppingList from "@/components/tg/MiniAppShoppingList";

type Search = Promise<Record<string, string | string[] | undefined>>;

const one = (value: string | string[] | undefined) =>
  Array.isArray(value) ? value[0] : value || undefined;

/**
 * The /shop card's Open button: /tg/shopping-list?list=<slug>. An older
 * button sends `?listId=` with the id, which still opens the list (#288).
 */
export default async function MiniAppShoppingListPage({
  searchParams,
}: {
  searchParams: Search;
}) {
  const params = await searchParams;
  return (
    <DirectionalTransition>
      <MiniAppGate>
        <MiniAppShoppingList listId={one(params.list) ?? one(params.listId)} />
      </MiniAppGate>
    </DirectionalTransition>
  );
}
