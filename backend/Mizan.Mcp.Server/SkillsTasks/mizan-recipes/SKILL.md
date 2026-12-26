---
name: mizan-recipes
description: Write out recipes, or turn logged meals into reusable recipes, in Mizan and manage them. Use when the user wants to save a recipe they have, save a meal as a recipe, reuse a batch they cooked, edit or delete a recipe, or favorite one.
---

# Recipes in Mizan

A recipe's nutrition is summed from its ingredients: each line that names a catalogue food and a weight in grams counts. Write one out from a list of ingredients, or save a meal the person already logged.

## Write out a recipe

1. Find each ingredient's food with `find_food` (kind `food`). If one is missing, create it with `save_food` (kind `food`) using the label's nutrition per 100 g, and ask the person for any value you do not have.
2. Call `save_food` (kind `recipe`) with `title`, `servings` and `ingredients`, and no `recipeId`. Give each measured ingredient its `foodId`, its `amount` in grams and `unit` `g`. Only a seasoning or a garnish ("salt to taste") may go with `ingredientText` alone; never save a measured ingredient as text only. Start the text with a part and a colon ("Garlic sauce: 1/2 cup mayonnaise") to group lines under it. Put the video or page the recipe comes from in `sources` (`url`, and who made it as `label`), not in the description. When the person or the recipe's source states the nutrition per serving, pass it as `statedNutritionPerServing`; Mizan shows it, marked retained, until every measured line is linked. Never make it up.
3. Write the method in `steps`: one action each, with the amounts, heat and time it needs ("Fry 2 cloves of garlic in 1 tbsp olive oil for 1 minute."). Give the steps of a part the same `section` as its ingredients. Mark a step the source does not give with `estimated` true, and tell the person. Put how long it keeps, or a tip, in `notes`.
4. Read the reply. When `unresolvedIngredients` lists a line, find or create its food and save again with `recipeId` and the full list. Then read the recipe back with `find_food` (kind `recipe`, `recipeId`) and tell the person the nutrition per serving. Ask for a weight you cannot work out.

## Save a logged meal as a recipe

1. Check the meal with `get_nutrition` (view `day`, include `entries`) for the date. A recipe needs **at least two logged items** in the same meal.
2. Call `save_food` (kind `recipe`) with `fromLog` (`date` and `mealType`) and a `title`.
3. If the answer says weights are missing, **ask the person** for them and retry with `fromLog.recipeYields` or `fromLog.entryWeightsGrams`. Never guess a weight or a batch yield.

## Reuse a batch as an ingredient

When someone cooks a large batch and eats it over several days, call `save_food` (kind `ingredient`) with the `recipeId` and the **finished weight of the whole batch in grams** as `yieldGrams`. Per-100 g nutrition depends on it. Ask for the weight; do not estimate it.

## Change or remove

- `save_food` (kind `recipe`) with `recipeId` and `title` changes a recipe and replaces the ingredient list completely. Read it with `find_food` (kind `recipe`, `recipeId`) first and send the full list, or you will drop ingredients. Sources and steps you leave out stay; an empty list removes them.
- `save_food` (kind `recipe`) with `recipeId` and `steps` (or `notes`), and no `title`, changes only the method. Send every step, not only the changed one. This is the way to fix a step: the ingredients are not touched.
- `save_food` (kind `recipe`) with `recipeId` and `favorite` true or false sets the favourite. Say which way it went.
- `delete` (kind `recipe`) is permanent and only the owner can do it. It first returns a preview (its name and what uses it) and a token. Show it; only when the person agrees, call `delete` with kind `confirm` and the token.

## Photos

`save_food` (kind `image`) stores a recipe photo and returns its address for the recipe's `imageUrl`. Give it an `imageUrl` when the photo has a public address. When it has none, kind `image_upload` returns a one-time `uploadUrl` and a `photoId`: send the file there with one PUT request, then call kind `image` with the `photoId`. Use `imageBase64` only when neither works. Images are limited to 8 MB.
