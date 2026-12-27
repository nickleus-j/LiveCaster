using System.Text.RegularExpressions;
using LiveCaster.Models;

namespace LiveCaster.Services;

public class LocalizationSearchService
{
    private static readonly Regex CamelBoundary = new(@"(?<=[a-z])(?=[A-Z])", RegexOptions.Compiled);
    private static readonly Regex Separators    = new(@"[\s_\-]+", RegexOptions.Compiled);
    private static readonly Regex NonWordChars  = new(@"[^\p{L}\p{N}\s]", RegexOptions.Compiled);
    private static readonly Regex MultiSpace    = new(@"\s+", RegexOptions.Compiled);

    /// <summary>
    /// Returns the entries whose key or value most closely match the query.
    /// Score range is 0..1, where 1 means an exact match.
    /// </summary>
    public IReadOnlyList<LocalizationMatch> Search(
        IReadOnlyDictionary<string, string> resources,
        string query,
        int maxResults = 5,
        double minScore = 0.45)
    {
        ArgumentNullException.ThrowIfNull(resources);

        var normalizedQuery = Normalize(query ?? string.Empty);
        if (normalizedQuery.Length == 0)
            return Array.Empty<LocalizationMatch>();

        var matches = new List<LocalizationMatch>();

        foreach (var (key, rawValue) in resources)
        {
            var value = rawValue ?? string.Empty;

            double keyScore   = Score(normalizedQuery, key);
            double valueScore = Score(normalizedQuery, value) * 0.9; // values count slightly less than keys
            double best       = Math.Max(keyScore, valueScore);

            if (best >= minScore)
                matches.Add(new LocalizationMatch(key, value, best));
        }

        return matches
            .OrderByDescending(m => m.Score)
            .ThenBy(m => m.Key, StringComparer.Ordinal)
            .Take(maxResults)
            .ToList();
    }

    private double Score(string normalizedQuery, string candidateRaw)
    {
        var candidate = Normalize(candidateRaw);
        if (candidate.Length == 0)
            return 0;

        if (candidate == normalizedQuery)
            return 1.0;

        double best = 0;

        if (candidate.StartsWith(normalizedQuery, StringComparison.Ordinal))
            best = 0.92;
        else if (candidate.Contains(normalizedQuery, StringComparison.Ordinal))
            best = 0.88;

        // Whole-string similarity, useful for typos in short keys
        best = Math.Max(best, Similarity(normalizedQuery, candidate));

        // Word-level similarity: each query word is matched to its closest candidate word
        var queryWords = normalizedQuery.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var candWords  = candidate.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        if (queryWords.Length > 0 && candWords.Length > 0)
        {
            double wordScore = queryWords.Average(qw =>
                candWords.Max(cw => Similarity(qw, cw)));

            best = Math.Max(best, wordScore * 0.95);
        }

        return best;
    }

    /// <summary>
    /// Splits camelCase, replaces separators with spaces, strips punctuation, and lowercases.
    /// "SessionStart" becomes "session start", and "Audio-only-stream" becomes "audio only stream".
    /// </summary>
    private string Normalize(string input)
    {
        var s = CamelBoundary.Replace(input, " ");
        s = Separators.Replace(s, " ");
        s = NonWordChars.Replace(s, " ");
        s = MultiSpace.Replace(s.Trim(), " ");
        return s.ToLowerInvariant();
    }

    private double Similarity(string a, string b)
    {
        int maxLen = Math.Max(a.Length, b.Length);
        if (maxLen == 0)
            return 1.0;

        return 1.0 - (double)Levenshtein(a, b) / maxLen;
    }

    private static int Levenshtein(string s, string t)
    {
        var prev = new int[t.Length + 1];
        var curr = new int[t.Length + 1];

        for (int j = 0; j <= t.Length; j++)
            prev[j] = j;

        for (int i = 1; i <= s.Length; i++)
        {
            curr[0] = i;
            for (int j = 1; j <= t.Length; j++)
            {
                int cost = s[i - 1] == t[j - 1] ? 0 : 1;
                curr[j] = Math.Min(
                    Math.Min(curr[j - 1] + 1, prev[j] + 1),
                    prev[j - 1] + cost);
            }
            (prev, curr) = (curr, prev);
        }

        return prev[t.Length];
    }
}