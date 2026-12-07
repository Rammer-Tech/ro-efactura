namespace RoEFactura.Utilities;

/// <summary>
/// Counts characters the way XPath <c>string-length</c> does in the ANAF schematron: by code point.
/// </summary>
internal static class CharacterCount
{
    /// <summary>
    /// The number of code points in <paramref name="value"/>: a surrogate pair counts once, unlike
    /// <see cref="string.Length"/>. The caller applies its own trimming and whitespace normalization first.
    /// </summary>
    public static int Of(string value)
    {
        int count = 0;
        foreach (System.Text.Rune _ in value.EnumerateRunes())
        {
            count++;
        }

        return count;
    }
}
