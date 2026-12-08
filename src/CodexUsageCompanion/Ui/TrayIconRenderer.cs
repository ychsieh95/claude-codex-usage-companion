using System.Buffers.Binary;
using System.IO.Compression;
using CodexUsageCompanion.Configuration;
using CodexUsageCompanion.RateLimits;

namespace CodexUsageCompanion.Ui;

/// <summary>
/// The value a usage tray icon shows: a remaining percentage, or with
/// <paramref name="IsPaceGap"/> a signed gap from an even pace in percentage points.
/// </summary>
public readonly record struct TrayIconReading(int Value, bool IsPaceGap = false);

public static class TrayIconRenderer
{
    public const int IconSize = 64;
    private const int Scale = 4;
    private const int CanvasSize = IconSize * Scale;
    private static readonly Rgba Background = new(32, 34, 37, 255);
    private static readonly Rgba Foreground = new(242, 243, 245, 255);
    private static readonly Rgba Track = new(74, 78, 85, 255);
    private static readonly Rgba Outline = new(178, 183, 192, 255);

    private static readonly bool[,] DigitSegments =
    {
        { true, true, true, false, true, true, true },
        { false, false, true, false, false, true, false },
        { true, false, true, true, true, false, true },
        { true, false, true, true, false, true, true },
        { false, true, true, true, false, true, false },
        { true, true, false, true, false, true, true },
        { true, true, false, true, true, true, true },
        { true, false, true, false, false, true, false },
        { true, true, true, true, true, true, true },
        { true, true, true, true, false, true, true }
    };

    public static int? ResolveRemainingPercent(
        string? style,
        RateLimitState? claudeState,
        RateLimitState? codexState)
    {
        return TrayIconStyleOptions.Normalize(style) switch
        {
            TrayIconStyleOptions.ClaudeCurrentSession =>
                claudeState?.FiveHour?.RemainingPercent,
            TrayIconStyleOptions.ClaudeWeeklySession =>
                claudeState?.Weekly?.RemainingPercent,
            TrayIconStyleOptions.CodexSession =>
                (codexState?.FiveHour ?? codexState?.Weekly)?.RemainingPercent,
            TrayIconStyleOptions.CodexWeekly =>
                codexState?.Weekly?.RemainingPercent,
            _ => null
        };
    }

    /// <summary>
    /// The value <paramref name="style"/> shows, or null for the original icon or when the
    /// limits it needs have no data. Styles that combine limits use the limits shown in the
    /// panel and the badge average setting, the same as the header badge.
    /// </summary>
    public static TrayIconReading? Resolve(
        string? style,
        RateLimitState? claudeState,
        RateLimitState? codexState,
        CompanionSettings settings,
        long? nowUnixSeconds = null)
    {
        if (TrayIconStyleOptions.ToHeaderBadge(style) is not { } badgeMode)
        {
            return ResolveRemainingPercent(style, claudeState, codexState) is int percent
                ? new TrayIconReading(percent)
                : null;
        }

        var now = nowUnixSeconds ?? DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var entries = new[]
        {
            UsagePresentation.CreateBadgeEntry(settings.EnableClaudeUsage, settings.ShowClaudeSession, "Claude",
                UsageCardKind.ClaudeSession, string.Empty, claudeState?.FiveHour, now),
            UsagePresentation.CreateBadgeEntry(settings.EnableClaudeUsage, settings.ShowClaudeWeekly, "Claude",
                UsageCardKind.ClaudeWeekly, string.Empty, claudeState?.Weekly, now),
            UsagePresentation.CreateBadgeEntry(settings.EnableCodexUsage, settings.ShowCodexFiveHour, "Codex",
                UsageCardKind.CodexFiveHour, string.Empty, codexState?.FiveHour, now),
            UsagePresentation.CreateBadgeEntry(settings.EnableCodexUsage, settings.ShowCodexWeekly, "Codex",
                UsageCardKind.CodexWeekly, string.Empty, codexState?.Weekly, now)
        }.OfType<BadgeEntry>().ToList();
        return UsagePresentation.SelectBadge(badgeMode, entries, settings.BadgeAverage) is { } badge
            ? new TrayIconReading(badge.RemainingPercent, badge.IsPaceGap)
            : null;
    }

    public static byte[] CreateUsageIcon(int? remainingPercent) =>
        CreateUsageIcon(remainingPercent, TrayIconShapeOptions.Number);

    public static byte[] CreateUsageIcon(int? remainingPercent, string? shape) =>
        CreateUsageIcon(remainingPercent is int value ? new TrayIconReading(value) : null, shape);

    public static byte[] CreateUsageIcon(TrayIconReading? reading, string? shape)
    {
        var pixels = new Rgba[CanvasSize * CanvasSize];
        string text;
        int? fillPercent;
        Rgba color;
        if (reading is not { } value)
        {
            text = "--";
            fillPercent = null;
            color = Track;
        }
        else if (value.IsPaceGap)
        {
            // An even pace sits at half full; each point of gap moves the fill half a point.
            var gap = Math.Clamp(value.Value, -100, 100);
            text = gap.ToString(System.Globalization.CultureInfo.InvariantCulture);
            fillPercent = (int)Math.Round(50 + gap / 2d, MidpointRounding.AwayFromZero);
            color = SignalColor(UsagePresentation.GetPaceSignal(gap));
        }
        else
        {
            var percent = Math.Clamp(value.Value, 0, 100);
            text = percent.ToString(System.Globalization.CultureInfo.InvariantCulture);
            fillPercent = percent;
            color = SignalColor(UsagePresentation.GetSignal(percent));
        }

        switch (TrayIconShapeOptions.Normalize(shape))
        {
            case TrayIconShapeOptions.Ring:
                DrawRing(pixels, fillPercent, color, text);
                break;
            case TrayIconShapeOptions.Pie:
                DrawPie(pixels, fillPercent, color);
                break;
            case TrayIconShapeOptions.Battery:
                DrawBattery(pixels, fillPercent, color);
                break;
            default:
                Array.Fill(pixels, Background);
                DrawText(pixels, text, 1d, reading is null ? Foreground : color);
                break;
        }

        return EncodePng(Downsample(pixels));
    }

    /// <summary>The color the panel uses for a usage signal.</summary>
    private static Rgba SignalColor(UsageSignal signal) =>
        signal switch
        {
            UsageSignal.Green => new Rgba(101, 205, 164, 255),
            UsageSignal.Yellow => new Rgba(242, 207, 91, 255),
            UsageSignal.Orange => new Rgba(255, 152, 71, 255),
            UsageSignal.Red => new Rgba(255, 102, 102, 255),
            _ => new Rgba(119, 124, 120, 255)
        };

    private static void DrawRing(Rgba[] pixels, int? percent, Rgba fill, string text)
    {
        const double center = IconSize / 2d;
        const double outer = IconSize / 2d - 0.5;
        const double thickness = 8;
        var sweep = (percent ?? 0) / 100d;

        FillWhere(pixels, (x, y) =>
        {
            var distance = Distance(x, y, center, center);
            if (distance > outer)
            {
                return null;
            }

            if (distance < outer - thickness)
            {
                return Background;
            }

            return ClockwiseFraction(x, y, center, center) < sweep ? fill : Track;
        });
        DrawText(pixels, text, 0.6, Foreground);
    }

    private static void DrawPie(Rgba[] pixels, int? percent, Rgba fill)
    {
        const double center = IconSize / 2d;
        const double outer = IconSize / 2d - 0.5;
        const double inner = outer - 4;
        var sweep = (percent ?? 0) / 100d;

        FillWhere(pixels, (x, y) =>
        {
            var distance = Distance(x, y, center, center);
            if (distance > outer)
            {
                return null;
            }

            if (distance > inner)
            {
                return Background;
            }

            return ClockwiseFraction(x, y, center, center) < sweep ? fill : Track;
        });
    }

    private static void DrawBattery(Rgba[] pixels, int? percent, Rgba fill)
    {
        // A vertical battery: a terminal cap on top and a body that fills from the bottom.
        const double bodyX = 13;
        const double bodyY = 10;
        const double bodyWidth = 38;
        const double bodyHeight = 53;
        const double border = 4;
        const double gap = 3;

        FillRoundedRectangle(pixels, 23, 3, 18, 9, 2.5, Outline);
        FillRoundedRectangle(pixels, bodyX, bodyY, bodyWidth, bodyHeight, 8, Outline);
        FillRoundedRectangle(
            pixels,
            bodyX + border,
            bodyY + border,
            bodyWidth - border * 2,
            bodyHeight - border * 2,
            5,
            Background);

        var levelInset = border + gap;
        var levelHeight = (bodyHeight - levelInset * 2) * (percent ?? 0) / 100d;
        if (levelHeight > 0)
        {
            FillRoundedRectangle(
                pixels,
                bodyX + levelInset,
                bodyY + bodyHeight - levelInset - levelHeight,
                bodyWidth - levelInset * 2,
                levelHeight,
                Math.Min(3, levelHeight / 2),
                fill);
        }
    }

    /// <summary>
    /// The share of a full turn from 12 o'clock to the point, going clockwise.
    /// </summary>
    private static double ClockwiseFraction(double x, double y, double centerX, double centerY)
    {
        var angle = Math.Atan2(x - centerX, centerY - y);
        if (angle < 0)
        {
            angle += Math.PI * 2;
        }

        return angle / (Math.PI * 2);
    }

    private static double Distance(double x, double y, double centerX, double centerY)
    {
        var dx = x - centerX;
        var dy = y - centerY;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>Paints each canvas pixel with the color <paramref name="colorAt"/> gives its icon position.</summary>
    private static void FillWhere(Rgba[] pixels, Func<double, double, Rgba?> colorAt)
    {
        for (var py = 0; py < CanvasSize; py++)
        {
            for (var px = 0; px < CanvasSize; px++)
            {
                if (colorAt((px + 0.5) / Scale, (py + 0.5) / Scale) is Rgba color)
                {
                    pixels[py * CanvasSize + px] = color;
                }
            }
        }
    }

    private static void DrawText(Rgba[] pixels, string text, double scale, Rgba color)
    {
        var digitCount = text.Length;
        var unscaledWidth = digitCount switch
        {
            1 => 31,
            2 => 25,
            3 => 18,
            _ => 14
        };
        var digitWidth = unscaledWidth * scale;
        var digitHeight = digitCount switch
        {
            <= 2 => 48,
            3 => 42,
            _ => 36
        } * scale;
        var spacing = (digitCount <= 2 ? 3 : 2) * scale;
        var thickness = (unscaledWidth >= 24 ? 6d : 5d) * scale;
        var totalWidth = digitCount * digitWidth + (digitCount - 1) * spacing;
        var startX = (IconSize - totalWidth) / 2d;
        var startY = (IconSize - digitHeight) / 2d;

        for (var index = 0; index < text.Length; index++)
        {
            var x = startX + index * (digitWidth + spacing);
            if (text[index] == '-')
            {
                DrawSegment(
                    pixels,
                    x + 2 * scale,
                    startY + digitHeight / 2d - thickness * 5 / 12,
                    digitWidth - 4 * scale,
                    thickness * 5 / 6,
                    color);
                continue;
            }

            DrawDigit(pixels, text[index] - '0', x, startY, digitWidth, digitHeight, thickness, color);
        }
    }

    private static void DrawDigit(
        Rgba[] pixels,
        int digit,
        double x,
        double y,
        double width,
        double height,
        double thickness,
        Rgba color)
    {
        var horizontalInset = thickness * 0.55;
        var verticalLength = (height - thickness * 1.8) / 2d;
        if (DigitSegments[digit, 0]) DrawSegment(pixels, x + horizontalInset, y, width - horizontalInset * 2, thickness, color);
        if (DigitSegments[digit, 1]) DrawSegment(pixels, x, y + thickness * 0.55, thickness, verticalLength, color);
        if (DigitSegments[digit, 2]) DrawSegment(pixels, x + width - thickness, y + thickness * 0.55, thickness, verticalLength, color);
        if (DigitSegments[digit, 3]) DrawSegment(pixels, x + horizontalInset, y + height / 2d - thickness / 2d, width - horizontalInset * 2, thickness, color);
        if (DigitSegments[digit, 4]) DrawSegment(pixels, x, y + height / 2d + thickness * 0.1, thickness, verticalLength, color);
        if (DigitSegments[digit, 5]) DrawSegment(pixels, x + width - thickness, y + height / 2d + thickness * 0.1, thickness, verticalLength, color);
        if (DigitSegments[digit, 6]) DrawSegment(pixels, x + horizontalInset, y + height - thickness, width - horizontalInset * 2, thickness, color);
    }

    private static void DrawSegment(
        Rgba[] pixels,
        double x,
        double y,
        double width,
        double height,
        Rgba color)
    {
        FillRoundedRectangle(pixels, x, y, width, height, Math.Min(width, height) * 0.34, color);
    }

    private static void FillRoundedRectangle(
        Rgba[] pixels,
        double x,
        double y,
        double width,
        double height,
        double radius,
        Rgba color)
    {
        var scaledX = x * Scale;
        var scaledY = y * Scale;
        var scaledWidth = width * Scale;
        var scaledHeight = height * Scale;
        var scaledRadius = radius * Scale;
        var left = Math.Max(0, (int)Math.Floor(scaledX));
        var top = Math.Max(0, (int)Math.Floor(scaledY));
        var right = Math.Min(CanvasSize, (int)Math.Ceiling(scaledX + scaledWidth));
        var bottom = Math.Min(CanvasSize, (int)Math.Ceiling(scaledY + scaledHeight));

        for (var py = top; py < bottom; py++)
        {
            for (var px = left; px < right; px++)
            {
                if (InsideRoundedRectangle(
                        px + 0.5,
                        py + 0.5,
                        scaledX,
                        scaledY,
                        scaledWidth,
                        scaledHeight,
                        scaledRadius))
                {
                    pixels[py * CanvasSize + px] = color;
                }
            }
        }
    }

    private static bool InsideRoundedRectangle(
        double px,
        double py,
        double x,
        double y,
        double width,
        double height,
        double radius)
    {
        var centerX = Math.Clamp(px, x + radius, x + width - radius);
        var centerY = Math.Clamp(py, y + radius, y + height - radius);
        var dx = px - centerX;
        var dy = py - centerY;
        return dx * dx + dy * dy <= radius * radius;
    }

    private static Rgba[] Downsample(Rgba[] source)
    {
        var target = new Rgba[IconSize * IconSize];
        for (var y = 0; y < IconSize; y++)
        {
            for (var x = 0; x < IconSize; x++)
            {
                var red = 0;
                var green = 0;
                var blue = 0;
                var alpha = 0;
                for (var sy = 0; sy < Scale; sy++)
                {
                    for (var sx = 0; sx < Scale; sx++)
                    {
                        var pixel = source[(y * Scale + sy) * CanvasSize + x * Scale + sx];
                        red += pixel.Red;
                        green += pixel.Green;
                        blue += pixel.Blue;
                        alpha += pixel.Alpha;
                    }
                }

                const int sampleCount = Scale * Scale;
                target[y * IconSize + x] = new Rgba(
                    (byte)(red / sampleCount),
                    (byte)(green / sampleCount),
                    (byte)(blue / sampleCount),
                    (byte)(alpha / sampleCount));
            }
        }

        return target;
    }

    private static byte[] EncodePng(Rgba[] pixels)
    {
        using var output = new MemoryStream();
        output.Write([137, 80, 78, 71, 13, 10, 26, 10]);

        Span<byte> header = stackalloc byte[13];
        BinaryPrimitives.WriteUInt32BigEndian(header, IconSize);
        BinaryPrimitives.WriteUInt32BigEndian(header[4..], IconSize);
        header[8] = 8;
        header[9] = 6;
        WriteChunk(output, "IHDR"u8, header);

        using var raw = new MemoryStream();
        for (var y = 0; y < IconSize; y++)
        {
            raw.WriteByte(0);
            for (var x = 0; x < IconSize; x++)
            {
                var pixel = pixels[y * IconSize + x];
                raw.WriteByte(pixel.Red);
                raw.WriteByte(pixel.Green);
                raw.WriteByte(pixel.Blue);
                raw.WriteByte(pixel.Alpha);
            }
        }

        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            raw.Position = 0;
            raw.CopyTo(zlib);
        }

        WriteChunk(output, "IDAT"u8, compressed.ToArray());
        WriteChunk(output, "IEND"u8, []);
        return output.ToArray();
    }

    private static void WriteChunk(Stream output, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(length, (uint)data.Length);
        output.Write(length);
        output.Write(type);
        output.Write(data);

        var crc = 0xffffffffu;
        foreach (var value in type)
        {
            crc = UpdateCrc(crc, value);
        }

        foreach (var value in data)
        {
            crc = UpdateCrc(crc, value);
        }

        Span<byte> checksum = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(checksum, ~crc);
        output.Write(checksum);
    }

    private static uint UpdateCrc(uint crc, byte value)
    {
        crc ^= value;
        for (var bit = 0; bit < 8; bit++)
        {
            crc = (crc & 1) != 0
                ? 0xedb88320u ^ (crc >> 1)
                : crc >> 1;
        }

        return crc;
    }

    private readonly record struct Rgba(byte Red, byte Green, byte Blue, byte Alpha);
}
