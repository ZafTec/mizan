namespace Mizan.Domain.Goals;

/// <summary>What a person typed into the calorie estimator. Every value may still be missing.</summary>
/// <param name="Sex">male or female.</param>
/// <param name="WeightUnit">kg or lb.</param>
/// <param name="HeightCm">The height in centimetres, or null when it is given in feet and inches.</param>
/// <param name="Activity">sedentary, light, moderate, active or extra.</param>
public sealed record EnergyEstimateInput(
    string? Sex,
    decimal? Age,
    decimal? Weight,
    string? WeightUnit,
    decimal? HeightCm,
    decimal? HeightFeet,
    decimal? HeightInches,
    string? Activity);

/// <summary>The energy a person uses in a day, or null while the input is not complete.</summary>
public sealed record EnergyEstimateResult(int? CaloriesPerDay);

/// <summary>
/// The energy a person uses in a day: Mifflin-St Jeor times an activity factor. It only suggests a number for
/// the calorie target, so an incomplete or impossible input gives no estimate rather than an error.
/// </summary>
public static class EnergyEstimate
{
    private const decimal CentimetresPerFoot = 30.48m;
    private const decimal CentimetresPerInch = 2.54m;
    private const decimal MaxAge = 120m;
    private const decimal MaxWeightKg = 700m;
    private const decimal MaxHeightCm = 300m;

    public static EnergyEstimateResult For(EnergyEstimateInput input) => new(CaloriesPerDay(input));

    private static int? CaloriesPerDay(EnergyEstimateInput input)
    {
        if (SexOffset(input.Sex) is not { } offset || ActivityFactor(input.Activity) is not { } factor)
            return null;
        if (Within(input.Age, MaxAge) is not { } age || decimal.Truncate(age) < 1)
            return null;
        // The unit limits come before any conversion, so that a very long number cannot overflow.
        if (Within(input.Weight, MaxWeightKg / GoalReached.KilogramsPerPound) is not { } weight
            || Within(GoalReached.TargetWeightKg(weight, input.WeightUnit), MaxWeightKg) is not { } kilograms)
            return null;
        if (Within(HeightCm(input), MaxHeightCm) is not { } centimetres)
            return null;

        var resting = 10m * kilograms + 6.25m * centimetres - 5m * decimal.Truncate(age) + offset;
        return resting > 0 ? (int)Math.Round(resting * factor, MidpointRounding.AwayFromZero) : null;
    }

    private static decimal? HeightCm(EnergyEstimateInput input)
    {
        if (input.HeightCm is { } centimetres)
            return centimetres;
        if (Within(input.HeightFeet, MaxHeightCm) is not { } feet || input.HeightInches is < 0 or > MaxHeightCm)
            return null;
        return feet * CentimetresPerFoot + (input.HeightInches ?? 0) * CentimetresPerInch;
    }

    private static decimal? Within(decimal? value, decimal most) => value > 0 && value <= most ? value : null;

    private static decimal? SexOffset(string? sex) => sex switch
    {
        "male" => 5m,
        "female" => -161m,
        _ => null,
    };

    private static decimal? ActivityFactor(string? activity) => activity switch
    {
        "sedentary" => 1.2m,
        "light" => 1.375m,
        "moderate" => 1.55m,
        "active" => 1.725m,
        "extra" => 1.9m,
        _ => null,
    };
}
