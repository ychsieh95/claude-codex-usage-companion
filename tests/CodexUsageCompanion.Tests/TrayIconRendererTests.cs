using CodexUsageCompanion.Configuration;
using CodexUsageCompanion.RateLimits;
using CodexUsageCompanion.Ui;
using System.IO.Compression;
using Xunit;

namespace CodexUsageCompanion.Tests;

public sealed class TrayIconRendererTests
{
    [Fact]
    public void ResolvesEachConfiguredUsageWindow()
    {
        var claude = new RateLimitState(
            new RateLimitWindowState(72, 300, null),
            new RateLimitWindowState(61, 10080, null),
            null);
        var codex = new RateLimitState(
            new RateLimitWindowState(40, 300, null),
            new RateLimitWindowState(35, 10080, null),
            null);

        Assert.Equal(
            72,
            TrayIconRenderer.ResolveRemainingPercent(
                TrayIconStyleOptions.ClaudeCurrentSession,
                claude,
                codex));
        Assert.Equal(
            61,
            TrayIconRenderer.ResolveRemainingPercent(
                TrayIconStyleOptions.ClaudeWeeklySession,
                claude,
                codex));
        Assert.Equal(
            40,
            TrayIconRenderer.ResolveRemainingPercent(
                TrayIconStyleOptions.CodexSession,
                claude,
                codex));
        Assert.Equal(
            35,
            TrayIconRenderer.ResolveRemainingPercent(
                TrayIconStyleOptions.CodexWeekly,
                claude,
                codex));
        Assert.Null(
            TrayIconRenderer.ResolveRemainingPercent(
                TrayIconStyleOptions.Original,
                claude,
                codex));
    }

    [Fact]
    public void CodexSessionFallsBackToWeeklyUsage()
    {
        var codex = new RateLimitState(
            null,
            new RateLimitWindowState(38, 10080, null),
            null);

        Assert.Equal(
            38,
            TrayIconRenderer.ResolveRemainingPercent(
                TrayIconStyleOptions.CodexSession,
                null,
                codex));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(40)]
    [InlineData(100)]
    public void CreatesA64PixelPngWithDarkBackground(int? remainingPercent)
    {
        var png = TrayIconRenderer.CreateUsageIcon(remainingPercent);

        Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, png[..8]);
        Assert.Equal(64, ReadBigEndianInt32(png, 16));
        Assert.Equal(64, ReadBigEndianInt32(png, 20));
        Assert.True(png.Length > 100);
        var rawPixels = DecompressImageData(png);
        Assert.Equal(TrayIconRenderer.IconSize * (TrayIconRenderer.IconSize * 4 + 1), rawPixels.Length);
        Assert.Equal(new byte[] { 0, 32, 34, 37, 255 }, rawPixels[..5]);
    }

    [Theory]
    [InlineData(null, new byte[] { 242, 243, 245, 255 })]
    [InlineData(90, new byte[] { 101, 205, 164, 255 })]
    [InlineData(70, new byte[] { 242, 207, 91, 255 })]
    [InlineData(50, new byte[] { 255, 152, 71, 255 })]
    [InlineData(20, new byte[] { 255, 102, 102, 255 })]
    public void NumberDigitsUseTheUsageLevelColor(int? remainingPercent, byte[] digitColor)
    {
        var rawPixels = DecompressImageData(
            TrayIconRenderer.CreateUsageIcon(remainingPercent, TrayIconShapeOptions.Number));

        Assert.True(rawPixels.AsSpan().IndexOf(digitColor) >= 0);
    }

    [Theory]
    [InlineData(TrayIconShapeOptions.Number)]
    [InlineData(TrayIconShapeOptions.Ring)]
    [InlineData(TrayIconShapeOptions.Pie)]
    [InlineData(TrayIconShapeOptions.Battery)]
    public void CreatesA64PixelPngForEachShape(string shape)
    {
        foreach (var percent in new int?[] { null, 0, 40, 100 })
        {
            var png = TrayIconRenderer.CreateUsageIcon(percent, shape);

            Assert.Equal(64, ReadBigEndianInt32(png, 16));
            Assert.Equal(64, ReadBigEndianInt32(png, 20));
            Assert.Equal(
                TrayIconRenderer.IconSize * (TrayIconRenderer.IconSize * 4 + 1),
                DecompressImageData(png).Length);
        }
    }

    [Theory]
    [InlineData(TrayIconShapeOptions.Ring)]
    [InlineData(TrayIconShapeOptions.Pie)]
    [InlineData(TrayIconShapeOptions.Battery)]
    public void GraphicShapesUseTheUsageLevelColorAndTransparentCorners(string shape)
    {
        var healthy = DecompressImageData(TrayIconRenderer.CreateUsageIcon(90, shape));
        var low = DecompressImageData(TrayIconRenderer.CreateUsageIcon(20, shape));

        Assert.Equal(0, healthy[4]);
        Assert.True(healthy.AsSpan().IndexOf(new byte[] { 101, 205, 164, 255 }) >= 0);
        Assert.True(low.AsSpan().IndexOf(new byte[] { 255, 102, 102, 255 }) >= 0);
        Assert.True(low.AsSpan().IndexOf(new byte[] { 101, 205, 164, 255 }) < 0);
    }

    [Fact]
    public void CombinedStylesUseTheShownLimitsLikeTheBadge()
    {
        var claude = new RateLimitState(
            new RateLimitWindowState(72, 300, null),
            new RateLimitWindowState(61, 10080, null),
            null);
        var codex = new RateLimitState(
            new RateLimitWindowState(20, 300, null),
            new RateLimitWindowState(35, 10080, null),
            null);
        // Codex 5-hour is hidden by default, so it sits out of the combined styles.
        var settings = new CompanionSettings();

        Assert.Equal(new TrayIconReading(35), TrayIconRenderer.Resolve(TrayIconStyleOptions.Lowest, claude, codex, settings));
        Assert.Equal(new TrayIconReading(56), TrayIconRenderer.Resolve(TrayIconStyleOptions.Average, claude, codex, settings));
        Assert.Equal(new TrayIconReading(61), TrayIconRenderer.Resolve(TrayIconStyleOptions.ClaudeLowest, claude, codex, settings));
        Assert.Equal(new TrayIconReading(67), TrayIconRenderer.Resolve(TrayIconStyleOptions.ClaudeAverage, claude, codex, settings));
        Assert.Equal(new TrayIconReading(35), TrayIconRenderer.Resolve(TrayIconStyleOptions.CodexLowest, claude, codex, settings));
        Assert.Equal(new TrayIconReading(35), TrayIconRenderer.Resolve(TrayIconStyleOptions.CodexAverage, claude, codex, settings));

        var withCodexFiveHour = settings with { ShowCodexFiveHour = true };
        Assert.Equal(new TrayIconReading(20), TrayIconRenderer.Resolve(TrayIconStyleOptions.Lowest, claude, codex, withCodexFiveHour));
        Assert.Null(TrayIconRenderer.Resolve(TrayIconStyleOptions.ClaudeLowest, claude, codex, settings with { EnableClaudeUsage = false }));
        Assert.Null(TrayIconRenderer.Resolve(TrayIconStyleOptions.Original, claude, codex, settings));
    }

    [Fact]
    public void AverageStylesFollowTheBadgeAverageMethod()
    {
        const long now = 1_000_000;
        // Session: 50% left, 150 of 300 minutes to go, so on an even pace.
        // Weekly: 20% left, 5040 of 10080 minutes to go, so 30 points behind.
        var claude = new RateLimitState(
            new RateLimitWindowState(50, 300, now + 150 * 60),
            new RateLimitWindowState(20, 10080, now + 5040 * 60),
            null);
        var settings = new CompanionSettings();

        Assert.Equal(new TrayIconReading(35),
            TrayIconRenderer.Resolve(TrayIconStyleOptions.ClaudeAverage, claude, null, settings, now));
        Assert.Equal(new TrayIconReading(-15, IsPaceGap: true),
            TrayIconRenderer.Resolve(TrayIconStyleOptions.ClaudeAverage, claude, null,
                settings with { BadgeAverage = BadgeAverageOptions.Pace }, now));
        // A style that shows one limit is never a pace gap.
        Assert.Equal(new TrayIconReading(20),
            TrayIconRenderer.Resolve(TrayIconStyleOptions.ClaudeWeeklySession, claude, null,
                settings with { BadgeAverage = BadgeAverageOptions.Pace }, now));
    }

    [Theory]
    [InlineData(TrayIconShapeOptions.Number)]
    [InlineData(TrayIconShapeOptions.Ring)]
    [InlineData(TrayIconShapeOptions.Pie)]
    [InlineData(TrayIconShapeOptions.Battery)]
    public void PaceGapsUsePaceColors(string shape)
    {
        foreach (var gap in new[] { -100, -30, 0, 100 })
        {
            var png = TrayIconRenderer.CreateUsageIcon(new TrayIconReading(gap, IsPaceGap: true), shape);
            Assert.Equal(64, ReadBigEndianInt32(png, 16));
        }

        // 5 points ahead of pace is green, although 5% left would be red.
        var ahead = DecompressImageData(
            TrayIconRenderer.CreateUsageIcon(new TrayIconReading(5, IsPaceGap: true), shape));
        Assert.True(ahead.AsSpan().IndexOf(new byte[] { 101, 205, 164, 255 }) >= 0);
        var behind = DecompressImageData(
            TrayIconRenderer.CreateUsageIcon(new TrayIconReading(-30, IsPaceGap: true), shape));
        Assert.True(behind.AsSpan().IndexOf(new byte[] { 255, 102, 102, 255 }) >= 0);
    }

    [Theory]
    [InlineData(null, TrayIconShapeOptions.Number)]
    [InlineData("unknown", TrayIconShapeOptions.Number)]
    [InlineData("RING", TrayIconShapeOptions.Ring)]
    [InlineData(TrayIconShapeOptions.Battery, TrayIconShapeOptions.Battery)]
    public void NormalizesTrayIconShape(string? value, string expected)
    {
        Assert.Equal(expected, TrayIconShapeOptions.Normalize(value));
    }

    [Theory]
    [InlineData(null, TrayIconStyleOptions.Original)]
    [InlineData("unknown", TrayIconStyleOptions.Original)]
    [InlineData("CODEX-SESSION", TrayIconStyleOptions.CodexSession)]
    [InlineData(TrayIconStyleOptions.CodexSession, TrayIconStyleOptions.CodexSession)]
    public void NormalizesTrayIconStyle(string? value, string expected)
    {
        Assert.Equal(expected, TrayIconStyleOptions.Normalize(value));
    }

    private static int ReadBigEndianInt32(byte[] bytes, int offset)
    {
        return System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(
            bytes.AsSpan(offset, sizeof(int)));
    }

    private static byte[] DecompressImageData(byte[] png)
    {
        var offset = 8;
        using var compressed = new MemoryStream();
        while (offset < png.Length)
        {
            var length = ReadBigEndianInt32(png, offset);
            var type = System.Text.Encoding.ASCII.GetString(png, offset + 4, 4);
            if (type == "IDAT")
            {
                compressed.Write(png, offset + 8, length);
            }

            offset += 12 + length;
            if (type == "IEND")
            {
                break;
            }
        }

        compressed.Position = 0;
        using var zlib = new ZLibStream(compressed, CompressionMode.Decompress);
        using var raw = new MemoryStream();
        zlib.CopyTo(raw);
        return raw.ToArray();
    }
}
