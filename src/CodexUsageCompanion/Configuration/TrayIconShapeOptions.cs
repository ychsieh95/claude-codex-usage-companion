namespace CodexUsageCompanion.Configuration;

/// <summary>How a usage tray icon draws the remaining percentage.</summary>
public static class TrayIconShapeOptions
{
    /// <summary>The percentage as digits.</summary>
    public const string Number = "number";
    /// <summary>A colored ring that fills with the percentage, with the digits inside.</summary>
    public const string Ring = "ring";
    /// <summary>A colored pie slice that shrinks as usage is used.</summary>
    public const string Pie = "pie";
    /// <summary>A battery whose charge level is the percentage.</summary>
    public const string Battery = "battery";

    public static IReadOnlyList<string> Values { get; } =
        Array.AsReadOnly([Number, Ring, Pie, Battery]);

    public static string Normalize(string? value) =>
        Values.FirstOrDefault(option => string.Equals(option, value, StringComparison.OrdinalIgnoreCase)) ?? Number;
}
