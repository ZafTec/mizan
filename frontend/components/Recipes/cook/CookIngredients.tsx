"use client";

import {
  Drawer,
  DrawerBody,
  DrawerCloseButton,
  DrawerContent,
  DrawerDescription,
  DrawerHeader,
  DrawerTitle,
  DrawerTrigger,
} from "@/components/ui/drawer";
import type { Recipe, RecipeIngredient } from "@/data/recipe";
import { useNarrowScreen } from "@/lib/hooks/useMediaQuery";
import { groupBySection } from "@/lib/recipes/ingredient-groups";

/** The recipe's own words for a line, "1 tbsp olive oil", without the part its heading names. */
function wordsOf(line: RecipeIngredient) {
  const words = line.ingredientText || line.foodName || "";
  const part = `${line.section}:`;
  return line.section && words.startsWith(part)
    ? words.slice(part.length).trim()
    : words;
}

/** Every ingredient, over the step, for a look without losing the place. */
export default function CookIngredients({ recipe }: { recipe: Recipe }) {
  const narrow = useNarrowScreen();
  return (
    <Drawer direction={narrow ? "bottom" : "right"} autoFocus={false}>
      <DrawerTrigger className="text-link min-h-11! shrink-0">
        Ingredients
      </DrawerTrigger>
      <DrawerContent>
        <DrawerHeader>
          <div className="min-w-0 flex-1 py-1.5">
            <DrawerTitle>Ingredients</DrawerTitle>
            <DrawerDescription>
              For {recipe.servings}{" "}
              {recipe.servings === 1 ? "serving" : "servings"}
            </DrawerDescription>
          </div>
          <DrawerCloseButton />
        </DrawerHeader>
        <DrawerBody>
          {groupBySection(recipe.ingredients ?? []).map((group, order) => (
            <div
              key={group.section ?? ""}
              className={order > 0 ? "mt-6" : undefined}
            >
              {group.section && (
                <h3 className="pb-1 text-[13px] font-semibold">
                  {group.section}
                </h3>
              )}
              <ul aria-label={group.section ?? "Main ingredients"}>
                {group.lines.map(({ line, index }) => (
                  <li
                    key={index}
                    className="border-b border-border py-3 text-base break-words"
                  >
                    {wordsOf(line)}
                  </li>
                ))}
              </ul>
            </div>
          ))}
        </DrawerBody>
      </DrawerContent>
    </Drawer>
  );
}
