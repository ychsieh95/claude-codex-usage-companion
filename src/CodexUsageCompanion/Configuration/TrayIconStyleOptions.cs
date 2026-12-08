namespace CodexUsageCompanion.Configuration;

public static class TrayIconStyleOptions
{
    public const string Original = "original";
    /// <summary>The lowest remaining percentage among the shown limits.</summary>
    public const string Lowest = "lowest";
    /// <summary>The average of the shown limits, combined by the badge average setting.</summary>
    public const string Average = "average";
    public const string ClaudeLowest = "claude-lowest";
    public const string ClaudeCurrentSession = "claude-current-session";
    public const string ClaudeWeeklySession = "claude-weekly-session";
    public const string ClaudeAverage = "claude-average";
    public const string CodexLowest = "codex-lowest";
    public const string CodexSession = "codex-session";
    public const string CodexWeekly = "codex-weekly";
    public const string CodexAverage = "codex-average";

    public static readonly IReadOnlyList<string> Values =
    [
        Original,
        Lowest,
        Average,
        ClaudeLowest,
        ClaudeCurrentSession,
        ClaudeWeeklySession,
        ClaudeAverage,
        CodexLowest,
        CodexSession,
        CodexWeekly,
        CodexAverage
    ];

    /// <summary>
    /// The header badge mode that picks the same value as a style that combines the shown
    /// limits, or null for a style that shows one limit.
    /// </summary>
    public static string? ToHeaderBadge(string? style) => Normalize(style) switch
    {
        Lowest => HeaderBadgeOptions.Lowest,
        Average => HeaderBadgeOptions.Average,
        ClaudeLowest => HeaderBadgeOptions.Claude,
        ClaudeAverage => HeaderBadgeOptions.ClaudeAverage,
        CodexLowest => HeaderBadgeOptions.Codex,
        CodexAverage => HeaderBadgeOptions.CodexAverage,
        _ => null
    };

    public static string Normalize(string? value)
    {
        return Values.FirstOrDefault(option =>
            string.Equals(option, value, StringComparison.OrdinalIgnoreCase)) ??
            Original;
    }
}
