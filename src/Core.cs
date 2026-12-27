using System;
using System.Text;
using System.Text.RegularExpressions;

namespace YangiAlifbo
{
    public enum Alifbo { Yangi, Eski, Kirill }

    /// <summary>O'zbek yozuvlari orasida o'girish. Har qanday aralash matnni tanlangan alifboga keltiradi.</summary>
    public static class Core
    {
        public const string Apostrophes = "'`\u2018\u2019\u02BB\u02BC\u00B4";
        const string OldMark = "\u2018";      // o‘ g‘
        const string OldTutuq = "\u2019";     // eski yozuvdagi tutuq belgisi
        const string NewTutuq = "\u02BC";     // yangi yozuvdagi tutuq belgisi
        const string Vowels = "aeiouöаеёиоуўэюяы";

        const string CyrFrom = "абвгдёжзийклмнопрстуфхчшщыэюяўқғҳ";
        static readonly string[] CyrTo = {
            "a","b","v","g","d","yo","j","z","i","y","k","l","m","n","o","p","r","s","t","u","f","x",
            "ç","ş","ş","i","e","yu","ya","ö","q","ğ","h" };

        const string LatFrom = "abcdefghijklmnopqrstuvwxyzşçöğ";
        const string LatTo = "абцдефгҳижклмнопқрстуввхйзшчўғ";

        // Manba: Latin/Kirill matnda URL, e-pochta va fayl nomlari o'zgarmaydi.
        static readonly Regex Protected = new Regex(
            @"\S*(?:://|@|www\.)\S*|\b[\w-]+(?:\.[\w-]+)*\.(?:uz|com|ru|org|net|io|exe|docx?|xlsx?|pdf|txt)\b(?:/\S*)?",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);
        static readonly Regex Word = new Regex(@"\p{L}[\p{L}" + Apostrophes + "]*", RegexOptions.Compiled);

        static readonly string[,] CyrMonths = {
            {"сентабр","сентябрь"}, {"октабр","октябрь"}, {"ноябр","ноябрь"}, {"декабр","декабрь"},
            {"январ","январь"}, {"феврал","февраль"}, {"апрел","апрель"} };

        public static bool IsApostrophe(char c) { return Apostrophes.IndexOf(c) >= 0; }
        public static bool IsCyrillic(char c) { return c >= '\u0400' && c <= '\u04FF'; }
        static char Low(char c) { return char.ToLowerInvariant(c); }
        static bool IsVowel(char c) { return Vowels.IndexOf(Low(c)) >= 0; }

        public static string Convert(string text, Alifbo target)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var sb = new StringBuilder(text.Length + 16);
            int pos = 0;
            foreach (Match m in Protected.Matches(text))
            {
                sb.Append(ConvertPlain(text.Substring(pos, m.Index - pos), target)).Append(m.Value);
                pos = m.Index + m.Length;
            }
            return sb.Append(ConvertPlain(text.Substring(pos), target)).ToString();
        }

        static string ConvertPlain(string text, Alifbo target)
        {
            return Word.Replace(text, delegate(Match m)
            {
                string w = m.Value, tail = "";
                // 'kino' kabi qo'shtirnoq ichidagi so'z: oxirgi belgi harfga tegishli emas.
                if (m.Index > 0 && w.Length > 1 && IsApostrophe(text[m.Index - 1]) && IsApostrophe(w[w.Length - 1]))
                {
                    tail = w.Substring(w.Length - 1);
                    w = w.Substring(0, w.Length - 1);
                }
                return ConvertWord(w, target) + tail;
            });
        }

        public static string ConvertWord(string w, Alifbo target)
        {
            return target == Alifbo.Kirill ? ToCyrillic(w) : ToLatin(w, target == Alifbo.Yangi);
        }

        /// <summary>Bir harf ikki harfga aylanganda (Ю → Yu/YU) ikkinchisi ham katta bo'ladimi?</summary>
        static bool Caps(string w, int i, int len)
        {
            if (!char.IsUpper(w[i])) return false;
            for (int j = i + len; j < w.Length; j++) if (char.IsLetter(w[j])) return char.IsUpper(w[j]);
            for (int j = i - 1; j >= 0; j--) if (char.IsLetter(w[j])) return char.IsUpper(w[j]);
            return false;
        }

        static string Case(string s, bool upper, bool allCaps)
        {
            if (s.Length == 0 || !upper) return s;
            if (allCaps) return s.ToUpperInvariant();
            return char.ToUpperInvariant(s[0]) + s.Substring(1);
        }

        static string ToLatin(string w, bool isNew)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < w.Length; i++)
            {
                char c = w[i], l = Low(c);
                char next = i + 1 < w.Length ? w[i + 1] : '\0';
                char prev = i > 0 ? w[i - 1] : '\0';
                bool up = char.IsUpper(c);

                if ((l == 's' || l == 'c') && Low(next) == 'h')
                {
                    if (isNew) sb.Append(Case(l == 's' ? "ş" : "ç", up, false));
                    else sb.Append(c).Append(next);
                    i++;
                    continue;
                }
                if ((l == 'o' || l == 'g') && IsApostrophe(next))
                {
                    if (isNew) sb.Append(Case(l == 'o' ? "ö" : "ğ", up, false));
                    else sb.Append(c).Append(OldMark);
                    i++;
                    continue;
                }

                string r;
                if (IsCyrillic(c))
                {
                    if (l == 'ь')
                    {
                        // бульон → bulyon
                        r = Low(next) == 'о' ? "y" : "";
                    }
                    else if (l == 'ъ')
                        r = next != '\0' && "еёюя".IndexOf(Low(next)) >= 0 ? "" : (isNew ? NewTutuq : OldTutuq);
                    else if (l == 'е')
                        r = i == 0 || IsVowel(prev) || Low(prev) == 'ъ' || Low(prev) == 'ь' ? "ye" : "e";
                    else if (l == 'ц')
                        r = i > 0 && IsVowel(prev) ? "ts" : "s";
                    else if (l == 'с' && Low(next) == 'ҳ')
                        r = "s" + (isNew ? NewTutuq : OldTutuq);     // Исҳоқ → Isʼhoq
                    else if (l == 'я' && i >= 3 && Low(next) == 'б' && EndsWithMonth(w, i))
                        r = "a";                                      // сентябрь → sentabr
                    else
                    {
                        int k = CyrFrom.IndexOf(l);
                        r = k >= 0 ? CyrTo[k] : l.ToString();
                    }
                }
                else r = l.ToString();

                bool caps = Caps(w, i, 1);
                if (!isNew)
                {
                    if (r == "ş") r = "sh";
                    else if (r == "ç") r = "ch";
                    else if (r == "ö") r = "o" + OldMark;
                    else if (r == "ğ") r = "g" + OldMark;
                }
                sb.Append(Case(r, up, caps));
            }
            return sb.ToString();
        }

        static bool EndsWithMonth(string w, int i)
        {
            string s = w.Substring(0, i).ToLowerInvariant();
            return s == "сент" || s == "окт";
        }

        static string ToCyrillic(string w)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < w.Length; i++)
            {
                char c = w[i], l = Low(c);
                char next = i + 1 < w.Length ? w[i + 1] : '\0';
                char n = Low(next);
                char after = i + 2 < w.Length ? w[i + 2] : '\0';
                bool up = char.IsUpper(c);
                char r; int skip = 0;

                if (IsCyrillic(c)) { sb.Append(c); continue; }

                if (l == 's' && n == 'h') { r = 'ш'; skip = 1; }
                else if (l == 'c' && n == 'h') { r = 'ч'; skip = 1; }
                else if (l == 'o' && IsApostrophe(next)) { r = 'ў'; skip = 1; }
                else if (l == 'g' && IsApostrophe(next)) { r = 'ғ'; skip = 1; }
                else if (l == 'y' && n == 'o' && !IsApostrophe(after)) { r = 'ё'; skip = 1; }
                else if (l == 'y' && n == 'u') { r = 'ю'; skip = 1; }
                else if (l == 'y' && n == 'a') { r = 'я'; skip = 1; }
                else if (l == 'y' && n == 'e') { r = 'е'; skip = 1; }
                else if (l == 'e') r = sb.Length == 0 || IsVowel(sb[sb.Length - 1]) ? 'э' : 'е';
                else if (IsApostrophe(c))
                {
                    if (n == 'h' && i > 0 && Low(w[i - 1]) == 's') continue;   // Is'hoq → Исҳоқ
                    r = 'ъ';
                    up = i > 0 && char.IsUpper(w[i - 1]) && Caps(w, i - 1, 1);
                }
                else
                {
                    int k = LatFrom.IndexOf(l);
                    if (k < 0) { sb.Append(c); continue; }
                    r = LatTo[k];
                }
                sb.Append(up ? char.ToUpperInvariant(r) : r);
                i += skip;
            }
            string s = FixPart(FixPart(sb.ToString(), "тсия", "ция"), "ксия", "кция");
            for (int m = 0; m < CyrMonths.GetLength(0); m++)
            {
                string a = CyrMonths[m, 0], b = CyrMonths[m, 1];
                string low = s.ToLowerInvariant();
                if (!low.StartsWith(a, StringComparison.Ordinal) || low.StartsWith(b, StringComparison.Ordinal)) continue;
                bool caps = char.IsUpper(s[1]);
                s = Case(b, char.IsUpper(s[0]), caps) + s.Substring(a.Length);
            }
            return s;
        }

        static string FixPart(string s, string from, string to)
        {
            int p = s.ToLowerInvariant().IndexOf(from, StringComparison.Ordinal);
            if (p < 0) return s;
            string t = char.IsUpper(s[p]) ? to.ToUpperInvariant() : to;
            return s.Substring(0, p) + t + s.Substring(p + from.Length);
        }
    }

    public struct Edit { public int Back; public string Add; }

    /// <summary>Hozir terilayotgan so'z: har bosishda qayta o'giriladi va ekrandagi farq qaytariladi.</summary>
    public class LiveWord
    {
        string raw = "", shown = "";
        public bool Empty { get { return raw.Length == 0; } }
        public string Shown { get { return shown; } }
        public void Reset() { raw = ""; shown = ""; }

        public Edit Type(char c, Alifbo target)
        {
            raw += c;
            string now = Core.ConvertWord(raw, target);
            int p = 0;
            while (p < now.Length && p < shown.Length && now[p] == shown[p]) p++;
            var e = new Edit { Back = shown.Length - p, Add = now.Substring(p) };
            shown = now;
            if (raw.Length > 60) Reset();
            return e;
        }

        public void Backspace(Alifbo target)
        {
            if (shown.Length <= 1) { Reset(); return; }
            string left = shown.Substring(0, shown.Length - 1);
            string popped = raw.Substring(0, raw.Length - 1);
            raw = Core.ConvertWord(popped, target) == left ? popped : left;
            shown = left;
        }
    }
}
