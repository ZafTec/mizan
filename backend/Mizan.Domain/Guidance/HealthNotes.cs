namespace Mizan.Domain.Guidance;

/// <summary>What kind of evidence carries a note, in the words the reader sees.</summary>
public static class EvidenceKinds
{
    public const string Guideline = "guideline from an expert body";
    public const string Trials = "review of controlled trials";
    public const string Observed = "observational study";
}

/// <summary>Where a note comes from. The link opens the page the note was written from.</summary>
public sealed record HealthNoteSource(string Title, string Publisher, int Year, string Url);

/// <summary>
/// One claim, who it holds for, what carries it and what limits it (docs/AI.md#health-notes).
/// </summary>
/// <param name="InPractice">How a person might use it. This is Mizan's own suggestion, not the source's words.</param>
public sealed record HealthNote(
    string Slug,
    string Topic,
    string Claim,
    string AppliesTo,
    string InPractice,
    string Evidence,
    string Limits,
    HealthNoteSource Source,
    DateOnly LastReviewed);

/// <summary>
/// The notes the assistant answers general health questions from. They are code, not data an
/// administrator types, so each new or changed claim is reviewed in a pull request beside its source.
/// They hold nothing about any person, and no calculation reads them.
/// </summary>
public static class HealthNotes
{
    public const string Activity = "activity";
    public const string Strength = "strength";
    public const string Food = "food";
    public const string Protein = "protein";
    public const string Energy = "energy";
    public const string Sleep = "sleep";
    public const string Habits = "habits";

    public static IReadOnlyList<string> Topics { get; } = [Activity, Strength, Food, Protein, Energy, Sleep, Habits];

    private static readonly DateOnly Reviewed = new(2026, 12, 25);

    private static readonly HealthNoteSource WhoActivity = new(
        "Physical activity", "World Health Organization, Regional Office for Europe", 2021,
        "https://www.who.int/europe/news-room/fact-sheets/item/physical-activity");

    private static readonly HealthNoteSource WhoDiet = new(
        "Healthy diet", "World Health Organization", 2026,
        "https://www.who.int/news-room/fact-sheets/detail/healthy-diet");

    private static readonly HealthNoteSource Reds = new(
        "2023 consensus statement on Relative Energy Deficiency in Sport (REDs)", "International Olympic Committee, British Journal of Sports Medicine", 2023,
        "https://doi.org/10.1136/bjsports-2023-106994");

    public static IReadOnlyList<HealthNote> All { get; } =
    [
        new("weekly-activity", Activity,
            "Adults do well with 150 to 300 minutes of moderate activity a week, or 75 to 150 minutes of vigorous activity, or a mix of the two.",
            "Adults aged 18 to 64, including people with a chronic condition or a disability who are able to.",
            "Brisk walking counts. Spread it over the week in whatever pieces fit.",
            EvidenceKinds.Guideline,
            "It is a range for a population, not a pass mark for one person. Someone with a condition that limits exercise asks their clinician what suits them.",
            WhoActivity, Reviewed),
        new("activity-after-65", Activity,
            "From 65, add varied activity that works on balance and strength, on 3 or more days a week, to stay able and to prevent falls.",
            "Adults aged 65 and over, on top of the weekly activity for all adults.",
            "Standing on one leg, getting up from a chair without hands, or a class that mixes balance and strength.",
            EvidenceKinds.Guideline,
            "Someone who has fallen, or feels unsteady, sees a clinician before starting alone.",
            WhoActivity, Reviewed),
        new("activity-in-pregnancy", Activity,
            "Aim for at least 150 minutes of moderate activity a week during and after pregnancy, with some muscle strengthening.",
            "Pregnant and postpartum women with no medical reason to avoid exercise.",
            "Keep the effort moderate and spread it over the week.",
            EvidenceKinds.Guideline,
            "A midwife or doctor says first whether there is a reason to avoid exercise. Anything during exercise that worries them means stopping and asking one.",
            WhoActivity, Reviewed),
        new("strength-twice-a-week", Strength,
            "Work all the main muscle groups on 2 or more days a week.",
            "Adults of any age.",
            "Two full-body sessions cover it, at a moderate or harder effort. Weights, bands and bodyweight all count.",
            EvidenceKinds.Guideline,
            "It says how often is enough for health, not what is best for getting as strong as possible.",
            WhoActivity, Reviewed),
        new("salt", Food,
            "Keep salt under 5 g a day, which is about 2 g of sodium.",
            "Adults.",
            "In many countries most of it comes from bread and processed food, so read the label as well as watching the salt shaker.",
            EvidenceKinds.Guideline,
            "Someone told by a clinician to eat more or less salt follows that instead.",
            WhoDiet, Reviewed),
        new("free-sugars", Food,
            "Keep free sugars under 10% of the day's energy. Under 5% may do more good.",
            "Adults and children.",
            "Free sugars are the ones added to food, and those in honey, syrup and juice. Whole fruit and plain milk are not counted.",
            EvidenceKinds.Guideline,
            "Mizan logs total carbohydrate, so it cannot say how much of a day was free sugar.",
            WhoDiet, Reviewed),
        new("vegetables-and-fibre", Food,
            "Eat at least 400 g of fruit and vegetables and 25 g of fibre a day.",
            "Everyone over 10.",
            "That is five portions of about 80 g. Beans, lentils and whole grains bring most of the fibre.",
            EvidenceKinds.Guideline,
            "Someone with a bowel condition may be told to eat less fibre, and follows that.",
            WhoDiet, Reviewed),
        new("protein-everyday", Protein,
            "Protein at 10 to 15% of the day's energy is generally enough.",
            "Adults in general.",
            "On 2,000 kcal that is 50 to 75 g.",
            EvidenceKinds.Guideline,
            "People who train regularly are advised to eat more: see the note on protein and training. Someone with kidney disease asks their clinician.",
            WhoDiet, Reviewed),
        new("protein-and-training", Protein,
            "To build or keep muscle, 1.4 to 2.0 g of protein per kg of bodyweight a day is enough for most people who train.",
            "Healthy adults who exercise.",
            "Spread it over the day, about 0.25 g per kg or 20 to 40 g at a time, every 3 to 4 hours. Around the workout is fine before or after.",
            EvidenceKinds.Guideline,
            "It comes from a sports nutrition society and is higher than the general advice, because it is about muscle and not about avoiding a shortage. It does not cover people with kidney disease.",
            new("Position stand: protein and exercise", "International Society of Sports Nutrition", 2017, "https://doi.org/10.1186/s12970-017-0177-8"), Reviewed),
        new("exercise-and-calories", Energy,
            "Moving more does not raise the calories burned in a day without limit. At high activity the daily total levels off.",
            "Adults. The study measured 332 people in five populations.",
            "Exercise for what it does for health and strength, and do not count on it alone to lose weight. Treat a watch's calorie count as rough.",
            EvidenceKinds.Observed,
            "It compared people at one point in time, so it cannot show what happens when one person trains more. How far this effect goes is still debated.",
            new("Constrained Total Energy Expenditure and Metabolic Adaptation to Physical Activity in Adult Humans", "Current Biology", 2016, "https://doi.org/10.1016/j.cub.2015.12.046"), Reviewed),
        new("eating-too-little-for-training", Energy,
            "Eating too little for the training done, for long, harms health and performance: hormones, bones, mood, immunity and recovery.",
            "Women and men who train.",
            "Missed periods, repeated injuries or illness, low mood, or getting worse despite training are reasons to look at food first, not to train harder.",
            EvidenceKinds.Guideline,
            "These signs have other causes too, and only a clinician can say which. Someone who shows them, or who is afraid to eat more, is encouraged to see a doctor, and is given no calorie target.",
            Reds, Reviewed),
        new("sleep", Sleep,
            "Sleep 7 or more hours a night, regularly.",
            "Adults aged 18 to 60.",
            "Count back 7 hours or more from when they have to get up, and treat that as the bedtime.",
            EvidenceKinds.Guideline,
            "Some people need more, such as young adults or someone recovering from lost sleep. Someone worried about their sleep asks a clinician.",
            new("Recommended Amount of Sleep for a Healthy Adult", "American Academy of Sleep Medicine and Sleep Research Society", 2015, "https://doi.org/10.5665/sleep.4716"), Reviewed),
        new("how-long-a-habit-takes", Habits,
            "A daily habit took a median of 66 days to feel automatic, anywhere from 18 to 254. Missing one day made no real difference.",
            "Adults picking one eating, drinking or activity habit. 96 people took part.",
            "Tie the habit to something that already happens each day. After a missed day, carry on; a broken streak undoes nothing.",
            EvidenceKinds.Observed,
            "It is a small study: 82 people gave enough data, and 39 fitted the pattern well.",
            new("How are habits formed: Modelling habit formation in the real world", "European Journal of Social Psychology", 2010, "https://doi.org/10.1002/ejsp.674"), Reviewed),
        new("keeping-track", Habits,
            "People asked to keep track of their progress reach their goals more often.",
            "People working towards a goal. 138 controlled studies with 19,951 people.",
            "Pick the one or two things that matter for the goal and log those.",
            EvidenceKinds.Trials,
            "The effect is modest on average. If logging food brings worry or guilt, logging less, or stopping, is a good choice.",
            new("Does Monitoring Goal Progress Promote Goal Attainment? A Meta-Analysis of the Experimental Evidence", "Psychological Bulletin", 2016, "https://doi.org/10.1037/bul0000025"), Reviewed),
    ];

    /// <summary>The notes on one topic, or all of them for none.</summary>
    public static IReadOnlyList<HealthNote> On(string? topic) =>
        string.IsNullOrWhiteSpace(topic) ? All : All.Where(note => string.Equals(note.Topic, topic.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
}
