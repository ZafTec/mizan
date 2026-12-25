using Microsoft.EntityFrameworkCore.Migrations;

namespace Mizan.Infrastructure.Migrations;

/// <summary>
/// Data motion for the migration that keeps one of each: one measurement a day (#198), one shared exercise a name
/// (#189) and one shared food for each real food (#188, #358). Every statement can run again and then does nothing.
/// A food or an exercise that needs a new slug is left without one; the <c>--migrate</c> step fills it.
/// </summary>
public static class OneOfEachMotion
{
    /// <summary>Runs before the unique indexes are made, which duplicates would refuse.</summary>
    public static void Before(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(MeasurementsSql);
        migrationBuilder.Sql(ExercisesSql);
        migrationBuilder.Sql(FoodsSql);
    }

    public static void After(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(ExerciseNameIndexSql);

    public static void BeforeDown(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("DROP INDEX IF EXISTS ux_exercises_shared_name;");

    /// <summary>
    /// A shared exercise's name is unique, whatever its case. EF Core cannot model an index on an expression. A person's
    /// own exercises are left out: two people may each have a "Rope pull".
    /// </summary>
    public const string ExerciseNameIndexSql =
        "CREATE UNIQUE INDEX IF NOT EXISTS ux_exercises_shared_name ON exercises (lower(name)) WHERE NOT is_custom;";

    /// <summary>
    /// Each day keeps its newest row. A value the newest row does not have comes from the newest older row that has it,
    /// as a later write of the day would have left it, and each row removed leaves a tombstone for the phone apps.
    /// </summary>
    public const string MeasurementsSql = """
        DO $measurements$
        DECLARE
            day record;
        BEGIN
            FOR day IN
                SELECT user_id, measurement_date, (array_agg(id ORDER BY created_at DESC, id))[1] AS keep
                FROM body_measurements GROUP BY user_id, measurement_date HAVING count(*) > 1
            LOOP
                UPDATE body_measurements kept
                SET weight_kg = merged.weight_kg, body_fat_percentage = merged.body_fat_percentage, muscle_mass_kg = merged.muscle_mass_kg,
                    waist_cm = merged.waist_cm, hips_cm = merged.hips_cm, chest_cm = merged.chest_cm,
                    left_arm_cm = merged.left_arm_cm, right_arm_cm = merged.right_arm_cm,
                    left_thigh_cm = merged.left_thigh_cm, right_thigh_cm = merged.right_thigh_cm,
                    notes = merged.notes, updated_at = now()
                FROM (
                    SELECT (array_agg(weight_kg ORDER BY created_at DESC, id) FILTER (WHERE weight_kg IS NOT NULL))[1] AS weight_kg,
                           (array_agg(body_fat_percentage ORDER BY created_at DESC, id) FILTER (WHERE body_fat_percentage IS NOT NULL))[1] AS body_fat_percentage,
                           (array_agg(muscle_mass_kg ORDER BY created_at DESC, id) FILTER (WHERE muscle_mass_kg IS NOT NULL))[1] AS muscle_mass_kg,
                           (array_agg(waist_cm ORDER BY created_at DESC, id) FILTER (WHERE waist_cm IS NOT NULL))[1] AS waist_cm,
                           (array_agg(hips_cm ORDER BY created_at DESC, id) FILTER (WHERE hips_cm IS NOT NULL))[1] AS hips_cm,
                           (array_agg(chest_cm ORDER BY created_at DESC, id) FILTER (WHERE chest_cm IS NOT NULL))[1] AS chest_cm,
                           (array_agg(left_arm_cm ORDER BY created_at DESC, id) FILTER (WHERE left_arm_cm IS NOT NULL))[1] AS left_arm_cm,
                           (array_agg(right_arm_cm ORDER BY created_at DESC, id) FILTER (WHERE right_arm_cm IS NOT NULL))[1] AS right_arm_cm,
                           (array_agg(left_thigh_cm ORDER BY created_at DESC, id) FILTER (WHERE left_thigh_cm IS NOT NULL))[1] AS left_thigh_cm,
                           (array_agg(right_thigh_cm ORDER BY created_at DESC, id) FILTER (WHERE right_thigh_cm IS NOT NULL))[1] AS right_thigh_cm,
                           (array_agg(notes ORDER BY created_at DESC, id) FILTER (WHERE notes IS NOT NULL))[1] AS notes
                    FROM body_measurements WHERE user_id = day.user_id AND measurement_date = day.measurement_date
                ) AS merged
                WHERE kept.id = day.keep;

                WITH gone AS (
                    DELETE FROM body_measurements
                    WHERE user_id = day.user_id AND measurement_date = day.measurement_date AND id <> day.keep
                    RETURNING id, user_id
                )
                INSERT INTO deleted_records (id, user_id, entity_type, entity_id, deleted_at)
                SELECT gen_random_uuid(), user_id, 'body_measurement', id, now() FROM gone;
            END LOOP;
        END
        $measurements$;
        """;

    /// <summary>
    /// Shared exercises with one name become the library's own row, or the oldest when the library has none. The named
    /// twins of older seeds ("Barbell Bench Press") were merged by <see cref="WorkoutCatalogueMotion"/>.
    /// </summary>
    public const string ExercisesSql = """
        DO $exercises$
        DECLARE
            twin record;
        BEGIN
            FOR twin IN
                SELECT id AS old_id, first_value(id) OVER same_name AS new_id FROM exercises WHERE NOT is_custom
                WINDOW same_name AS (PARTITION BY lower(name) ORDER BY id = md5('mizan-exercise:' || name)::uuid DESC, created_at, id)
            LOOP
                CONTINUE WHEN twin.old_id = twin.new_id;
                UPDATE workout_exercises SET exercise_id = twin.new_id WHERE exercise_id = twin.old_id;
                UPDATE workout_template_exercises SET exercise_id = twin.new_id WHERE exercise_id = twin.old_id;
                UPDATE workout_drafts SET payload = replace(payload::text, twin.old_id::text, twin.new_id::text)::jsonb
                WHERE position(twin.old_id::text IN payload::text) > 0;
                DELETE FROM exercises WHERE id = twin.old_id;
            END LOOP;
        END
        $exercises$;
        """;

    /// <summary>
    /// Two kinds of old shared food go. A plain twin of a starter food ("Tilapia (raw)" beside "Tilapia") is merged into
    /// it with everything that used it. A food named dry or raw that holds the values of the cooked food ("Chickpeas (dry)"
    /// at 164 kcal) becomes what its values say: recipe lines that name a cooked or canned food stay with the cooked one,
    /// and so do diary rows, which keep the nutrition they were logged with; every other use moves to the raw food. A food
    /// whose values an administrator already corrected matches neither and stays.
    /// </summary>
    public const string FoodsSql = """
        DO $foods$
        DECLARE
            twin record;
            old_food uuid;
            raw_food uuid;
            cooked_food uuid;
        BEGIN
            FOR twin IN
                SELECT * FROM (VALUES
                    ('Tilapia (raw)', 'Tilapia'), ('Garlic (raw)', 'Garlic'), ('Ginger (raw)', 'Ginger'), ('Cabbage (raw)', 'Cabbage'),
                    ('Kale (raw)', 'Kale'), ('Onions (raw)', 'Onion'), ('Tomatoes (raw)', 'Tomato'), ('Carrots (raw)', 'Carrot'),
                    ('Avocados (raw)', 'Avocado'), ('Bananas (raw)', 'Banana'), ('Oranges (raw)', 'Orange'),
                    ('Potatoes - White (raw)', 'Potato')
                ) AS t(old_name, new_name)
            LOOP
                raw_food := md5('mizan-food:' || twin.new_name)::uuid;
                SELECT o.id INTO old_food FROM foods o JOIN foods n ON n.id = raw_food AND n.user_id IS NULL
                WHERE o.user_id IS NULL AND o.id <> n.id AND lower(o.name) = lower(twin.old_name)
                  AND abs(o.calories_per_100g - n.calories_per_100g) <= greatest(n.calories_per_100g * 0.3, 10)
                ORDER BY o.created_at LIMIT 1;
                CONTINUE WHEN old_food IS NULL;

                UPDATE recipe_ingredients SET food_id = raw_food WHERE food_id = old_food;
                UPDATE food_diary_entries SET food_id = raw_food WHERE food_id = old_food;
                UPDATE plan_entries SET food_id = raw_food WHERE food_id = old_food;
                UPDATE shopping_list_items SET food_id = raw_food WHERE food_id = old_food;
                UPDATE price_source_aliases SET food_id = raw_food WHERE food_id = old_food;
                UPDATE food_prices SET food_id = raw_food WHERE food_id = old_food;
                UPDATE food_purchases SET food_id = raw_food WHERE food_id = old_food;
                UPDATE price_reports SET food_id = raw_food WHERE food_id = old_food;
                UPDATE meal_plans SET rules = replace(rules::text, old_food::text, raw_food::text)::jsonb
                WHERE position(old_food::text IN rules::text) > 0;
                DELETE FROM foods WHERE id = old_food;
            END LOOP;

            FOR twin IN
                SELECT * FROM (VALUES
                    ('Chickpeas (dry)', 164, 'Chickpeas (cooked)', 'Chickpeas', 'Chickpeas, dried (uncooked)', 378, 20.5, 62.9, 6.0, 12.2),
                    ('Lentils (dry)', 116, 'Lentils (cooked)', 'Lentils', 'Lentils, dried (uncooked)', 352, 24.6, 63.4, 1.1, 10.7),
                    ('Black beans (dry)', 132, 'Black beans (cooked)', 'Black beans', 'Black beans, dried (uncooked)', 341, 21.6, 62.4, 1.4, 15.5),
                    ('Kidney beans (dry)', 127, 'Kidney beans (cooked)', 'Kidney beans', 'Kidney beans, dried (uncooked)', 333, 23.6, 60.0, 0.8, 24.9),
                    ('Rice - White (raw)', 130, 'Rice, white (cooked)', 'Rice', 'Rice, white (uncooked)', 365, 7.1, 80.0, 0.7, 1.3),
                    ('Chicken breast (raw)', 165, 'Chicken breast (cooked)', 'Chicken breast', 'Chicken breast (uncooked)', 120, 22.5, 0, 2.6, 0),
                    ('Eggs (raw)', 155, 'Eggs (boiled)', 'Eggs', 'Eggs (uncooked)', 143, 12.6, 0.7, 9.5, 0)
                ) AS t(old_name, wrong_kcal, cooked_name, raw_name, raw_other, kcal, protein, carbs, fat, fiber)
            LOOP
                SELECT id INTO old_food FROM foods
                WHERE user_id IS NULL AND lower(name) = lower(twin.old_name) AND abs(calories_per_100g - twin.wrong_kcal) <= 5
                ORDER BY created_at LIMIT 1;
                CONTINUE WHEN old_food IS NULL;

                SELECT id INTO raw_food FROM foods
                WHERE user_id IS NULL AND lower(name) IN (lower(twin.raw_name), lower(twin.raw_other))
                ORDER BY lower(name) = lower(twin.raw_name) DESC, created_at LIMIT 1;
                IF raw_food IS NULL THEN
                    raw_food := md5('mizan-food:' || twin.raw_name)::uuid;
                    INSERT INTO foods (id, slug, name, serving_size, serving_unit, calories_per_100g, protein_per_100g, carbs_per_100g,
                                       fat_per_100g, fiber_per_100g, protein_calorie_ratio, is_verified, created_at, updated_at)
                    VALUES (raw_food, '', twin.raw_name, 100, 'g', twin.kcal, twin.protein, twin.carbs, twin.fat, twin.fiber,
                            round(twin.protein * 400.0 / twin.kcal, 2), true, now(), now());
                END IF;

                SELECT id INTO cooked_food FROM foods
                WHERE user_id IS NULL AND lower(name) = lower(twin.cooked_name) ORDER BY created_at LIMIT 1;
                IF cooked_food IS NULL THEN
                    cooked_food := old_food;
                    UPDATE foods SET name = twin.cooked_name, slug = '', updated_at = now() WHERE id = old_food;
                END IF;

                UPDATE recipe_ingredients
                SET food_id = CASE WHEN ingredient_text ~* '\m(cooked|canned|cans?|tinned|tins?|jarred|jars?|drained|boiled|leftover|rotisserie)\M'
                                       AND ingredient_text !~* '\muncooked\M'
                                   THEN cooked_food ELSE raw_food END
                WHERE food_id = old_food;
                UPDATE food_diary_entries SET food_id = cooked_food WHERE food_id = old_food;
                UPDATE plan_entries SET food_id = raw_food WHERE food_id = old_food;
                UPDATE shopping_list_items SET food_id = raw_food WHERE food_id = old_food;
                UPDATE price_source_aliases SET food_id = raw_food WHERE food_id = old_food;
                UPDATE food_prices SET food_id = raw_food WHERE food_id = old_food;
                UPDATE food_purchases SET food_id = raw_food WHERE food_id = old_food;
                UPDATE price_reports SET food_id = raw_food WHERE food_id = old_food;
                UPDATE meal_plans SET rules = replace(rules::text, old_food::text, raw_food::text)::jsonb
                WHERE position(old_food::text IN rules::text) > 0;
                IF cooked_food <> old_food THEN
                    DELETE FROM foods WHERE id = old_food;
                END IF;
            END LOOP;
        END
        $foods$;
        """;
}
