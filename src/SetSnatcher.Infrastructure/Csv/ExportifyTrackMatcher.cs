using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using SetSnatcher.Core.Models;

namespace SetSnatcher.Infrastructure.Csv;

public sealed record ExportifyMatch(TrackItem Track, double Confidence, bool RequiresReview);

public static partial class ExportifyTrackMatcher
{
    public const double AutomaticThreshold = 0.72;
    public const double SoundCloudFallbackThreshold = 0.80;

    public static ExportifyMatch? FindBest(CsvImportRow source, IEnumerable<TrackItem> candidates)
    {
        var ranked = candidates
            .Select(candidate => new { Track = candidate, Score = Score(source, candidate) })
            .OrderByDescending(item => item.Score)
            .FirstOrDefault();

        return ranked is null
            ? null
            : new(ranked.Track, ranked.Score, ranked.Score < AutomaticThreshold);
    }

    public static double Score(CsvImportRow source, TrackItem candidate)
    {
        var titleScore = TokenSimilarity(source.Title, candidate.Title);
        var artistScore = Math.Max(
            TokenSimilarity(source.Artist, candidate.Artist),
            TokenSimilarity(source.Artist, candidate.Title));
        var durationScore = DurationScore(source.Duration, candidate.Duration);
        return Math.Round(titleScore * 0.60 + artistScore * 0.25 + durationScore * 0.15, 3);
    }

    public static ExportifyMatch? FindBestSoundCloudFallback(TrackItem source, IEnumerable<TrackItem> candidates)
    {
        var ranked = candidates
            .Select(candidate =>
            {
                var titleCoverage = TokenCoverage(source.Title, candidate.Title);
                var artistCoverage = Math.Max(
                    TokenCoverage(source.Artist, candidate.Artist),
                    TokenCoverage(source.Artist, candidate.Title));
                var durationScore = DurationScore(source.Duration, candidate.Duration);
                // SoundCloud's uploader is frequently a label or collective,
                // not the credited artist. Exact title and duration therefore
                // carry most of the confidence for DRM replacements.
                var score = Math.Round(titleCoverage * 0.60 + durationScore * 0.30 + artistCoverage * 0.10, 3);
                return new { Track = candidate, Score = score };
            })
            .OrderByDescending(item => item.Score)
            .FirstOrDefault();

        return ranked is null
            ? null
            : new(ranked.Track, ranked.Score, ranked.Score < SoundCloudFallbackThreshold);
    }

    public static string BuildQuery(CsvImportRow row)
    {
        var values = new[] { row.Artist, row.Title, row.Album }
            .Where(value => !string.IsNullOrWhiteSpace(value));
        return string.Join(" - ", values);
    }

    private static double TokenSimilarity(string? expected, string? actual)
    {
        var expectedTokens = Tokens(expected);
        var actualTokens = Tokens(actual);
        if (expectedTokens.Count == 0 || actualTokens.Count == 0)
        {
            return 0;
        }

        var intersection = expectedTokens.Intersect(actualTokens).Count();
        return 2d * intersection / (expectedTokens.Count + actualTokens.Count);
    }

    private static double TokenCoverage(string? expected, string? actual)
    {
        var expectedTokens = Tokens(expected);
        var actualTokens = Tokens(actual);
        if (expectedTokens.Count == 0 || actualTokens.Count == 0)
        {
            return 0;
        }
        return (double)expectedTokens.Intersect(actualTokens).Count() / expectedTokens.Count;
    }

    private static double DurationScore(TimeSpan? expected, TimeSpan? actual)
    {
        if (expected is null || actual is null)
        {
            return 0.5;
        }

        var difference = Math.Abs((expected.Value - actual.Value).TotalSeconds);
        return difference switch
        {
            <= 3 => 1,
            <= 8 => 0.8,
            <= 20 => 0.4,
            _ => 0
        };
    }

    private static HashSet<string> Tokens(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return [];
        }

        var normalized = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);
        foreach (var character in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(char.ToLowerInvariant(character));
            }
        }

        return WordRegex().Matches(builder.ToString())
            .Select(match => match.Value)
            .Where(token => token.Length > 1 && !IgnoredTokens.Contains(token))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static readonly HashSet<string> IgnoredTokens = new(StringComparer.OrdinalIgnoreCase)
    {
        "official", "audio", "video", "lyrics", "topic", "the", "feat", "ft"
    };

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex WordRegex();
}
