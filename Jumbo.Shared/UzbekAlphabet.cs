using System.Text;
using System.Text.RegularExpressions;

namespace Jumbo.Shared;

/// <summary>
/// The new Uzbek alphabet (the one of the printed books and cards, the table of the Turkish-Uzbek books): the letters that were written with two signs
/// become one: o‘ → ö, g‘ → ğ, sh → ş, ch → ç. Nothing else changes (ng, the tutuq ’ and the rest stay as they are).
/// <see cref="ToNew"/> turns a text written in the old Latin alphabet into the new one. It is used to make the new-alphabet words, examples and
/// interface texts from the old ones (until the old Uzbek is removed), so it must never damage what is not Uzbek letters: HTML tags, addresses,
/// {0} placeholders and a few foreign names are left alone.
/// </summary>
public static class UzbekAlphabet
{
    // What is NOT converted: tags and entities, addresses and e-mails, {0}-style placeholders, and brand names that are spelled in English.
    private static readonly Regex Protected = new(
        @"<[^>]*>|&#?\w+;|https?://\S+|www\.\S+|\S+@\S+|\{[^}]*\}|\b(?:Chrome|Chromebook|Cloudflare|Shazam|WhatsApp|Dashboard)\b",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    // The signs that follow o or g and make it oʻ / gʻ: the Uzbek turned comma in all its spellings (‘ ʻ ` and the plain apostrophe).
    private static bool IsTurnedComma(char c) => c is '‘' or 'ʻ' or '`' or '\'';

    public static string ToNew(string? text)
    {
        if (string.IsNullOrEmpty(text)) return text ?? string.Empty;

        var sb = new StringBuilder(text.Length);
        var from = 0;
        foreach (Match m in Protected.Matches(text))
        {
            Convert(text.AsSpan(from, m.Index - from), sb);
            sb.Append(m.Value);
            from = m.Index + m.Length;
        }
        Convert(text.AsSpan(from), sb);
        return sb.ToString();
    }

    private static void Convert(ReadOnlySpan<char> s, StringBuilder sb)
    {
        for (var i = 0; i < s.Length; i++)
        {
            var c = s[i];
            var next = i + 1 < s.Length ? s[i + 1] : '\0';
            switch (c)
            {
                case 'o' or 'O' or 'g' or 'G' when IsTurnedComma(next):
                    sb.Append(c switch { 'o' => 'ö', 'O' => 'Ö', 'g' => 'ğ', _ => 'Ğ' });
                    i++;
                    break;
                case 's' or 'S' when next is 'h' or 'H':
                    sb.Append(c == 's' ? 'ş' : 'Ş');
                    i++;
                    break;
                case 'c' or 'C' when next is 'h' or 'H':
                    sb.Append(c == 'c' ? 'ç' : 'Ç');
                    i++;
                    break;
                default:
                    sb.Append(c);
                    break;
            }
        }
    }

    /// <summary>True when the text still has a sign of the old alphabet (a digraph or oʻ/gʻ): used to find texts that were not converted.</summary>
    public static bool HasOldLetters(string? text) => !string.IsNullOrEmpty(text) && ToNew(text) != text;
}
