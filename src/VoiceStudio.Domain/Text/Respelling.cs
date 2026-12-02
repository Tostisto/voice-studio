using System.Text.RegularExpressions;

namespace VoiceStudio.Domain.Text;

public static class Respelling
{
    public static string Apply(string text, IReadOnlyDictionary<string, string> entries)
    {
        var lookup = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (word, respelling) in entries)
        {
            if (!string.IsNullOrWhiteSpace(word))
            {
                lookup[word.Trim()] = respelling;
            }
        }

        if (lookup.Count == 0)
        {
            return text;
        }

        var words = string.Join('|', lookup.Keys.OrderByDescending(word => word.Length).Select(Regex.Escape));
        return Regex.Replace(
            text,
            $@"(?<![\p{{L}}\d])(?:{words})(?![\p{{L}}\d])",
            match => lookup.TryGetValue(match.Value, out var respelling) ? respelling : match.Value,
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
            TimeSpan.FromSeconds(1));
    }
}
