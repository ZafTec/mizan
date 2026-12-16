---
name: mizan-recipes
description: Write out recipes, or turn logged meals into reusable recipes, in Mizan and manage them. Use when the user wants to save a recipe they have, save a meal as a recipe, reuse a batch they cooked, edit or delete a recipe, or favorite one.
---

# Recipes in Mizan

A recipe's nutrition is summed from its ingredients: each line that names a catalogue food and a weight in grams counts. Write one out from a list of ingredients, or save a meal the person already logged.

## Write out a recipe

1. Find each ingredient's food with `find_food` (kind `food`). If one is missing, create it with `save_food` (kind `food`) using the label's nutrition per 100 g, and ask the person for any value you do not have.
2. Call `save_food` (kind `recipe`) with `title`, `servings` and `ingredients`, and no `recipeId`. Give each measured ingredient its `foodId`, its `amount` in grams and `unit` `g`. A line with no weight, such as "salt to taste", needs only `ingredientText` and is left out of the totals. When the person or the recipe's source states the nutrition per serving, pass it as `statedNutritionPerServing`; Mizan shows it, marked retained, until every measured line is linked. Never make it up.
3. Read it back with `find_food` (kind `recipe`, `recipeId`) and tell the person the nutrition per serving. If a line is listed as unresolved, link it to a food or ask for its weight.

## Save a logged meal as a recipe

1. Check the meal with `get_nutrition` (view `day`, include `entries`) for the date. A recipe needs **at least two logged items** in the same meal.
2. Call `save_food` (kind `recipe`) with `fromLog` (`date` and `mealType`) and a `title`.
3. If the answer says weights are missing, **ask the person** for them and retry with `fromLog.recipeYields` or `fromLog.entryWeightsGrams`. Never guess a weight or a batch yield.

## Reuse a batch as an ingredient

When someone cooks a large batch and eats it over several days, call `save_food` (kind `ingredient`) with the `recipeId` and the **finished weight of the whole batch in grams** as `yieldGrams`. Per-100 g nutrition depends on it. Ask for the weight; do not estimate it.

## Change or remove

- `save_food` (kind `recipe`) with `recipeId` and `title` changes a recipe and replaces the ingredient list completely. Read it with `find_food` (kind `recipe`, `recipeId`) first and send the full list, or you will drop ingredients.
- `save_food` (kind `recipe`) with `recipeId` and `favorite` true or false sets the favourite. Say which way it went.
- `delete` (kind `recipe`) is permanent and only the owner can do it. It first returns a preview (its name and what uses it) and a token. Show it; only when the person agrees, call `delete` with kind `confirm` and the token.

## Photos

`save_food` (kind `image`) stores a recipe photo from `imageUrl` (preferred) or `imageBase64` and returns its address for the recipe's `imageUrl`. Images are limited to about 4 MB.
