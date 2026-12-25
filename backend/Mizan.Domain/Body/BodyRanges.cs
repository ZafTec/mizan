using System.Globalization;

namespace Mizan.Domain.Body;

/// <summary>The values one body measurement can plausibly have, so a slip such as a 1 cm waist never reaches the trend.</summary>
public sealed record BodyRange(string Name, decimal Minimum, decimal Maximum, string Unit)
{
    public bool Contains(decimal value) => value >= Minimum && value <= Maximum;

    /// <summary>"Waist 1 cm is not possible. Enter 30 to 300 cm."</summary>
    public string Problem(decimal value) => string.Create(CultureInfo.InvariantCulture,
        $"{Name} {value:0.##} {Unit} is not possible. Enter {Minimum:0.##} to {Maximum:0.##} {Unit}.");
}

/// <summary>One range for each measurement (#190). Every write of a measurement is held to it, on every surface.</summary>
public static class BodyRanges
{
    public static readonly BodyRange Weight = new("Weight", 20, 400, "kg");
    public static readonly BodyRange BodyFat = new("Body fat", 2, 75, "%");
    public static readonly BodyRange MuscleMass = new("Muscle mass", 10, 150, "kg");
    public static readonly BodyRange Waist = new("Waist", 30, 300, "cm");
    public static readonly BodyRange Hips = new("Hips", 30, 300, "cm");
    public static readonly BodyRange Chest = new("Chest", 30, 300, "cm");
    public static readonly BodyRange LeftArm = new("Left arm", 10, 100, "cm");
    public static readonly BodyRange RightArm = new("Right arm", 10, 100, "cm");
    public static readonly BodyRange LeftThigh = new("Left thigh", 20, 150, "cm");
    public static readonly BodyRange RightThigh = new("Right thigh", 20, 150, "cm");
}
