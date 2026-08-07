using System.Text;

namespace ScheduledOrderHelper.App.Browser;

public static class PropertyEvidenceMatcher
{
    private static readonly HashSet<char> Separators =
    [
        '/', '|', ',', '，', '、', ';', '；', ':', '：', '\\', '\r', '\n', '\t'
    ];

    public static bool MatchesInOrder(
        string evidence,
        IReadOnlyList<ProductPropertySelection> selections)
    {
        if (selections.Count == 0)
        {
            return false;
        }

        var normalizedEvidence = Normalize(evidence);
        var cursor = 0;
        foreach (var selection in selections)
        {
            var target = Normalize(selection.OptionText);
            var index = FindExact(normalizedEvidence, target, cursor);
            if (index < 0)
            {
                return false;
            }

            cursor = index + target.Length;
        }

        return true;
    }

    public static bool ContainsAny(
        string evidence,
        IReadOnlyList<ProductPropertySelection> selections) =>
        selections.Any(selection => FindExact(Normalize(evidence), Normalize(selection.OptionText), 0) >= 0);

    public static bool ContainsAll(
        string evidence,
        IReadOnlyList<ProductPropertySelection> selections)
    {
        var normalizedEvidence = Normalize(evidence);
        return selections.All(selection =>
            FindExact(normalizedEvidence, Normalize(selection.OptionText), 0) >= 0);
    }

    private static int FindExact(string evidence, string target, int startIndex)
    {
        if (string.IsNullOrWhiteSpace(target))
        {
            return -1;
        }

        var index = startIndex;
        while ((index = evidence.IndexOf(target, index, StringComparison.Ordinal)) >= 0)
        {
            var startsAtBoundary = index == 0 || evidence[index - 1] == ' ';
            var end = index + target.Length;
            var endsAtBoundary = end == evidence.Length || evidence[end] == ' ';
            if (startsAtBoundary && endsAtBoundary)
            {
                return index;
            }

            index++;
        }

        return -1;
    }

    private static string Normalize(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var character in value.Trim())
        {
            builder.Append(char.IsWhiteSpace(character) || Separators.Contains(character) ? ' ' : character);
        }

        return string.Join(' ', builder.ToString()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }
}
