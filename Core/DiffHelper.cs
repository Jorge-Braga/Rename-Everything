namespace RenameEverything.Core;

public enum DiffSegmentKind
{
    Equal,
    Added,
    Removed
}

public readonly record struct DiffSegment(string Text, DiffSegmentKind Kind);

/// <summary>
/// Calcula diff leve baseado em prefixo/sufixo comum para destacar instantaneamente
/// o trecho alterado no novo nome do arquivo.
/// </summary>
public static class DiffHelper
{
    public static List<DiffSegment> ComputeNewNameDiff(string original, string updated)
    {
        var result = new List<DiffSegment>();
        if (string.IsNullOrEmpty(updated)) return result;

        if (string.Equals(original, updated, StringComparison.Ordinal))
        {
            result.Add(new DiffSegment(updated, DiffSegmentKind.Equal));
            return result;
        }

        int prefix = 0;
        int minLen = Math.Min(original.Length, updated.Length);
        while (prefix < minLen && original[prefix] == updated[prefix])
            prefix++;

        int suffix = 0;
        while (suffix < minLen - prefix &&
               original[original.Length - 1 - suffix] == updated[updated.Length - 1 - suffix])
            suffix++;

        if (prefix > 0)
            result.Add(new DiffSegment(updated[..prefix], DiffSegmentKind.Equal));

        int midLen = updated.Length - prefix - suffix;
        if (midLen > 0)
            result.Add(new DiffSegment(updated.Substring(prefix, midLen), DiffSegmentKind.Added));

        if (suffix > 0)
            result.Add(new DiffSegment(updated[(updated.Length - suffix)..], DiffSegmentKind.Equal));

        return result;
    }
}
