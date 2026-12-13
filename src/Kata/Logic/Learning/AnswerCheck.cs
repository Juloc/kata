// Stopgap: learning module, to be handed to base when piano needs it.
using System.Globalization;
using System.Text;

namespace Kata.Logic.Learning;

public sealed record AnswerResult(bool Accepted, string Normalized, string? TypoHint);

/// <summary>
/// Checks a typed answer: NFKC, trim, lower case, one space between words, punctuation (also the hyphen) dropped. An answer also counts when it equals an accepted one with all spaces taken out of both, so
/// "anak anak", "anak-anak" and "anakanak" are one answer. A near miss gives a hint, never a "right".
/// </summary>
public static class AnswerCheck
{
    /// <summary>Words up to this length may be one letter off; longer words two.</summary>
    public const int ShortWordMaxLength = 7;

    public static AnswerResult Check(string? given, IEnumerable<string> acceptedAnswers, bool ignorePunctuation = true)
    {
        var normalized = Normalize(given, ignorePunctuation);
        var candidates = acceptedAnswers.Where(a => !string.IsNullOrWhiteSpace(a))
            .Select(a => (Original: a, Normalized: Normalize(a, ignorePunctuation))).ToArray();

        var squeezed = Squeeze(normalized);
        if (normalized.Length > 0 && candidates.Any(c => c.Normalized == normalized || Squeeze(c.Normalized) == squeezed))
            return new AnswerResult(true, normalized, null);

        string? hint = null;
        var best = int.MaxValue;
        foreach (var c in candidates)
        {
            var distance = Levenshtein(normalized, c.Normalized);
            if (distance >= 1 && distance <= MaxDistance(c.Normalized) && distance < best)
            {
                best = distance;
                hint = c.Original;
            }
        }
        return new AnswerResult(false, normalized, normalized.Length == 0 ? null : hint);
    }

    private static string Squeeze(string normalized) => normalized.Replace(" ", "", StringComparison.Ordinal);

    public static int MaxDistance(string normalizedAnswer) => normalizedAnswer.Length <= ShortWordMaxLength ? 1 : 2;

    public static string Normalize(string? value, bool ignorePunctuation = true)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var text = TextFold.Nfkc(value).Trim().ToLowerInvariant();
        var sb = new StringBuilder(text.Length);
        var space = false;
        foreach (var rune in text.EnumerateRunes())
        {
            if (Rune.IsWhiteSpace(rune))
            {
                if (!space) sb.Append(' ');
                space = true;
                continue;
            }
            if (ignorePunctuation && Rune.GetUnicodeCategory(rune) is UnicodeCategory.ConnectorPunctuation or UnicodeCategory.DashPunctuation
                or UnicodeCategory.OpenPunctuation or UnicodeCategory.ClosePunctuation or UnicodeCategory.InitialQuotePunctuation
                or UnicodeCategory.FinalQuotePunctuation or UnicodeCategory.OtherPunctuation)
                continue;
            sb.Append(rune.ToString());
            space = false;
        }
        return sb.ToString().Trim();
    }

    public static int Levenshtein(string source, string target)
    {
        if (source.Length == 0) return target.Length;
        if (target.Length == 0) return source.Length;
        var previous = Enumerable.Range(0, target.Length + 1).ToArray();
        var current = new int[target.Length + 1];
        for (var i = 1; i <= source.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= target.Length; j++)
            {
                var cost = source[i - 1] == target[j - 1] ? 0 : 1;
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + cost);
            }
            (previous, current) = (current, previous);
        }
        return previous[target.Length];
    }
}
