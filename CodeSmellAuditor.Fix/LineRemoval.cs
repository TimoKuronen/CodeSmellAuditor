using System.Text;
using Microsoft.CodeAnalysis.Text;

namespace CodeSmellAuditor.Fix;

/// <summary>
/// Drops whole lines from a source text. Blank lines that a removal would leave next to another
/// blank line are dropped with it, so no double gap is left behind.
/// </summary>
internal static class LineRemoval
{
    /// <param name="removed">Zero-based numbers of the lines to drop.</param>
    public static string Rebuild(SourceText text, IReadOnlySet<int> removed)
    {
        var builder = new StringBuilder(text.Length);
        bool previousKeptBlank = true;
        bool afterRemoval = false;

        for (int i = 0; i < text.Lines.Count; i++)
        {
            TextLine line = text.Lines[i];
            if (removed.Contains(i))
            {
                afterRemoval = true;
                continue;
            }

            bool blank = string.IsNullOrWhiteSpace(line.ToString());
            if (afterRemoval && blank && previousKeptBlank)
            {
                continue;
            }

            afterRemoval &= blank;
            previousKeptBlank = blank;
            builder.Append(text.ToString(line.SpanIncludingLineBreak));
        }

        return builder.ToString();
    }
}
