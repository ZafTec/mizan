using Microsoft.EntityFrameworkCore.Migrations;
using Mizan.Infrastructure.Data.Seed;

namespace Mizan.Infrastructure.Migrations;

/// <summary>
/// Data motion for the workout catalogue migration. Every statement is idempotent.
///
/// An older seed left exercises beside the current catalogue under other spellings ("Planks" beside
/// "Plank", a second "Lat Pulldown"). Search showed both, history split one exercise in two, and a
/// tool naming an exercise found two. Each such row is merged into the catalogue row it duplicates:
/// logged workouts, template exercises and saved drafts move to the catalogue row, then the old row
/// goes. An old row with no twin stays, and one filed under the old "Bodyweight" category becomes
/// strength work with bodyweight equipment.
///
/// The catalogue also gains common bodyweight moves. A person's own exercise with exactly the name of
/// one of those new moves is folded into it the same way, so they do not see the move twice.
/// </summary>
public static class WorkoutCatalogueMotion
{
    /// <summary>Old row name, catalogue name. The same name on both sides means a second row of it.</summary>
    private const string Twins = """
        ('Ab Wheel Rollouts','Ab Wheel Rollout'),('Barbell Bench Press','Bench Press'),('Barbell Curls','Barbell Curl'),
        ('Barbell Hip Thrusts','Hip Thrust'),('Barbell Rows','Barbell Row'),('Barbell Squats','Back Squat'),
        ('Bicycle Crunches','Bicycle Crunch'),('Bulgarian Split Squats','Bulgarian Split Squat'),('Burpees','Burpee'),
        ('Cable Chest Fly','Cable Fly'),('Cable Crunches','Cable Crunch'),('Cable Curls','Cable Curl'),
        ('Cable Lateral Raises','Cable Lateral Raise'),('Calf Raises','Standing Calf Raise'),('Chin-ups','Chin Up'),
        ('Close-Grip Bench Press','Close Grip Bench Press'),('Deadlifts','Conventional Deadlift'),('Decline Bench Press','Decline Bench Press'),
        ('Dips (Bench)','Bench Dip'),('Dumbbell Bench Press','Dumbbell Bench Press'),('Dumbbell Curls','Dumbbell Curl'),
        ('Dumbbell Rows','Dumbbell Row'),('Dumbbell Shoulder Press','Dumbbell Shoulder Press'),('Elliptical','Elliptical'),
        ('Farmer''s Carry','Farmer Carry'),('Front Raises','Front Raise'),('Glute Bridges','Glute Bridge'),
        ('Hammer Curls','Hammer Curl'),('Hanging Leg Raises','Hanging Leg Raise'),('Incline Bench Press','Incline Bench Press'),
        ('Jump Rope','Jump Rope'),('Kettlebell Swings','Kettlebell Swing'),('Lateral Raises','Lateral Raise'),
        ('Lat Pulldown','Lat Pulldown'),('Leg Curls','Leg Curl'),('Leg Extensions','Leg Extension'),
        ('Leg Press','Leg Press'),('Leg Raises','Lying Leg Raise'),('Machine Chest Press','Chest Press'),
        ('Military Press','Overhead Press'),('Mountain Climbers','Mountain Climber'),('Overhead Tricep Extension','Overhead Triceps Extension'),
        ('Pallof Press','Pallof Press'),('Planks','Plank'),('Preacher Curls','Preacher Curl'),
        ('Pull-ups','Pull Up'),('Push-ups','Push Up'),('Rowing Machine','Rowing Machine'),
        ('Russian Twists','Russian Twist'),('Seated Cable Row','Seated Cable Row'),('Skull Crushers','Skull Crusher'),
        ('Stationary Bike','Stationary Bike'),('Step-ups','Step Up'),('Swimming','Swimming'),
        ('T-Bar Rows','T-Bar Row'),('Treadmill Running','Treadmill Run'),('Tricep Dips','Triceps Dip')
        """;

    /// <summary>The moves this migration adds; a person's own exercise of the same name folds into one.</summary>
    private const string NewMoves = """
        'Sit-Up','Crunch','Bicycle Crunch','Reverse Crunch','Lying Leg Raise','Lying Toe Touch','Seated Kick-Out','Flutter Kick',
        'Scissor Kick','V-Up','Heel Touch','Hollow Hold','Mountain Climber','Burpee','Jumping Jack','High Knees','Air Squat',
        'Jump Squat','Wall Sit','Superman','Inverted Row','Dead Hang','Pike Push Up','Diamond Push Up','Bench Dip'
        """;

    public static void After(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(CatalogSeed.ExerciseSql);

        migrationBuilder.Sql(MergeSql);
        migrationBuilder.Sql(DurationSql);
    }

    /// <summary>Merges old duplicate rows and same-named custom exercises into catalogue rows.</summary>
    public static string MergeSql { get; } = $"""
            DROP TABLE IF EXISTS _exercise_merge;
            CREATE TEMP TABLE _exercise_merge AS
            SELECT e.id AS old_id, md5('mizan-exercise:' || t.canonical)::uuid AS new_id
            FROM (VALUES {Twins}) AS t(legacy, canonical)
            JOIN exercises e ON e.name = t.legacy
                AND NOT e.is_custom
                AND e.id <> md5('mizan-exercise:' || e.name)::uuid
            WHERE EXISTS (SELECT 1 FROM exercises c WHERE c.id = md5('mizan-exercise:' || t.canonical)::uuid)
            UNION ALL
            SELECT e.id, c.id
            FROM exercises e
            JOIN exercises c ON lower(c.name) = lower(e.name) AND c.id = md5('mizan-exercise:' || c.name)::uuid
            WHERE e.is_custom AND c.name IN ({NewMoves});

            UPDATE workout_exercises we SET exercise_id = m.new_id FROM _exercise_merge m WHERE we.exercise_id = m.old_id;
            UPDATE workout_template_exercises te SET exercise_id = m.new_id FROM _exercise_merge m WHERE te.exercise_id = m.old_id;
            DO $merge$
            DECLARE m record;
            BEGIN
                -- One pass per pair: a draft can hold several old ids, and UPDATE ... FROM applies one match per row.
                FOR m IN SELECT old_id, new_id FROM _exercise_merge LOOP
                    UPDATE workout_drafts SET payload = replace(payload::text, m.old_id::text, m.new_id::text)::jsonb
                    WHERE position(m.old_id::text in payload::text) > 0;
                END LOOP;
            END
            $merge$;
            DELETE FROM exercises e USING _exercise_merge m WHERE e.id = m.old_id;
            DROP TABLE _exercise_merge;

            UPDATE exercises SET category = 'Strength', equipment = COALESCE(equipment, 'Bodyweight')
            WHERE category = 'Bodyweight';
            """;

    /// <summary>Sessions that recorded a start and a finish but no length get it, so stats can average them.</summary>
    public const string DurationSql = """
            UPDATE workouts
            SET duration_minutes = round(extract(epoch FROM completed_at - started_at) / 60)::int
            WHERE duration_minutes IS NULL AND started_at IS NOT NULL AND completed_at IS NOT NULL
              AND completed_at - started_at BETWEEN interval '30 seconds' AND interval '24 hours';
            """;
}
