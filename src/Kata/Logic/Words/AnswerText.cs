using System.Text;

namespace Kata.Words;

/// <summary>
/// The form in which an answer is compared (PLAN.md, "word_answers"): Unicode NFKC, trimmed, lower case, any run of white space one space. Pure: the same text always gives the same result,
/// so what a learner types and what the list holds meet in one form.
/// </summary>
public static class AnswerText
{
    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var s = text.Normalize(NormalizationForm.FormKC).ToLowerInvariant();
        var b = new StringBuilder(s.Length);
        var space = false;
        foreach (var ch in s.Trim())
        {
            if (char.IsWhiteSpace(ch)) { space = true; continue; }
            if (space && b.Length > 0) b.Append(' ');
            space = false;
            b.Append(ch);
        }
        return b.ToString();
    }
}
