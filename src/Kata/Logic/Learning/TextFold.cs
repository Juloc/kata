// Stopgap: learning module, to be handed to base when piano needs it.
using System.Text;

namespace Kata.Logic.Learning;

/// <summary>
/// NFKC for the answer check. The app runs with invariant globalization (no ICU), where <c>string.Normalize</c> may leave non-ASCII text as it is,
/// so the cases that matter here are folded by hand after it: full-width letters, ligatures, no-break spaces, and a decomposed letter + accent
/// (typed on some phones and Macs) joined to the one letter.
/// </summary>
internal static class TextFold
{
    private static readonly Dictionary<string, char> Composed = Build();

    public static string Nfkc(string value)
    {
        string text;
        try { text = value.Normalize(NormalizationForm.FormKC); }
        catch (ArgumentException) { text = value; }

        var sb = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c is >= '！' and <= '～') { sb.Append((char)(c - 0xFEE0)); continue; }   // full-width ASCII
            if (c is '　' or ' ' or ' ') { sb.Append(' '); continue; }
            switch (c)
            {
                case 'ﬀ': sb.Append("ff"); continue;
                case 'ﬁ': sb.Append("fi"); continue;
                case 'ﬂ': sb.Append("fl"); continue;
                case 'ﬃ': sb.Append("ffi"); continue;
                case 'ﬄ': sb.Append("ffl"); continue;
                case 'ﬅ' or 'ﬆ': sb.Append("st"); continue;
            }
            if (i + 1 < text.Length && Composed.TryGetValue($"{c}{text[i + 1]}", out var joined))
            {
                sb.Append(joined);
                i++;
                continue;
            }
            sb.Append(c);
        }
        return sb.ToString();
    }

    private static Dictionary<string, char> Build()
    {
        // base letter + combining mark: grave 0300, acute 0301, circumflex 0302, tilde 0303, diaeresis 0308, ring 030A, cedilla 0327
        var map = new Dictionary<string, char>();
        void Add(char mark, string bases, string composed)
        {
            for (var i = 0; i < bases.Length; i++) map[$"{bases[i]}{mark}"] = composed[i];
        }
        Add('\u0308', "aouAOUeiyEI", "äöüÄÖÜëïÿËÏ");
        Add('\u0301', "aeiouyAEIOUY", "áéíóúýÁÉÍÓÚÝ");
        Add('\u0300', "aeiouAEIOU", "àèìòùÀÈÌÒÙ");
        Add('\u0302', "aeiouAEIOU", "âêîôûÂÊÎÔÛ");
        Add('\u0303', "anoANO", "ãñõÃÑÕ");
        Add('\u030A', "aA", "åÅ");
        Add('\u0327', "cC", "çÇ");
        return map;
    }
}
