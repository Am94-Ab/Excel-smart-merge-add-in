using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SmartMerge
{
    public static class Normalizer
    {
        /// <summary>يحوّل قيمة خلية إلى نص، بحيث يتساوى الرقم 123 مع النص "123".</summary>
        public static string CellText(object v)
        {
            if (v == null) return "";
            string s = v as string;
            if (s != null) return s;
            if (v is double)
            {
                double d = (double)v;
                if (d == Math.Floor(d) && Math.Abs(d) < 1e15) return d.ToString("0", CultureInfo.InvariantCulture);
                return d.ToString("R", CultureInfo.InvariantCulture);
            }
            if (v is bool) return (bool)v ? "TRUE" : "FALSE";
            if (v is int) return "";   // Value2 يعيد أخطاء الخلايا (#N/A) كعدد صحيح
            return Convert.ToString(v, CultureInfo.InvariantCulture);
        }

        public static bool IsError(object v) { return v is int; }

        /// <summary>محارف لا تُرى لكنها تُفشل المقارنة: علامات الاتجاه، المسافات الصفرية، BOM.</summary>
        public static bool IsHidden(char c)
        {
            return c == '\u200B' || c == '\u200C' || c == '\u200D' || c == '\u200E' || c == '\u200F'
                || (c >= '\u202A' && c <= '\u202E') || (c >= '\u2060' && c <= '\u2069')
                || c == '\uFEFF' || c == '\u061C' || c == '\u00AD' || (c < ' ' && !char.IsWhiteSpace(c));
        }

        /// <summary>تنظيف لا يغيّر الحروف: محارف خفية ومسافات زائدة فقط.</summary>
        public static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            StringBuilder sb = new StringBuilder(s.Length);
            bool space = false;
            foreach (char c in s)
            {
                if (IsHidden(c)) continue;
                if (char.IsWhiteSpace(c)) { space = sb.Length > 0; continue; }
                if (space) { sb.Append(' '); space = false; }
                sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>
        /// صيغة المقارنة: حروف صغيرة، أرقام موحدة، علامات الترقيم مسافات،
        /// ومع unifyArabic تُوحَّد الهمزات والتاء المربوطة والألف المقصورة ويُحذف التشكيل والتطويل.
        /// </summary>
        public static string Unify(string s, bool unifyArabic, bool keepPunctuation)
        {
            if (string.IsNullOrEmpty(s)) return "";
            bool ascii = true;
            foreach (char c in s) if (c > 127) { ascii = false; break; }
            if (!ascii) s = s.Replace("\uFDF2", "\u0627\u0644\u0644\u0647").Normalize(unifyArabic ? NormalizationForm.FormKD : NormalizationForm.FormKC);

            StringBuilder sb = new StringBuilder(s.Length);
            bool space = false;
            foreach (char raw in s)
            {
                char c = raw;
                if (IsHidden(c)) continue;
                if (c > 127)
                {
                    if (c >= '\u0660' && c <= '\u0669') c = (char)('0' + (c - '\u0660'));
                    else if (c >= '\u06F0' && c <= '\u06F9') c = (char)('0' + (c - '\u06F0'));
                    else if (unifyArabic)
                    {
                        if (c == '\u0640' || c == '\u0621') continue;               // ـ ء
                        if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                        switch (c)
                        {
                            case '\u0671': c = '\u0627'; break;                      // ٱ
                            case '\u0629': c = '\u0647'; break;                      // ة
                            case '\u0649': case '\u06CC': c = '\u064A'; break;       // ى ی
                            case '\u06A9': c = '\u0643'; break;                      // ک
                            case '\u06C1': case '\u06BE': case '\u06D5': c = '\u0647'; break;
                        }
                    }
                }
                bool separator = char.IsWhiteSpace(c) || (!keepPunctuation && !char.IsLetterOrDigit(c)
                    && CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark);
                if (separator) { space = sb.Length > 0; continue; }
                if (space) { sb.Append(' '); space = false; }
                sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }

        /// <summary>رمز أو رقم: بلا مسافات، ودون أصفار بادئة إن كان كله أرقامًا (Excel يحذفها).</summary>
        public static string Code(string s, bool unifyArabic)
        {
            string u = Unify(s, unifyArabic, true).Replace(" ", "");
            if (u.Length > 1 && u[0] == '0')
            {
                bool digits = true;
                foreach (char c in u) if (c < '0' || c > '9') { digits = false; break; }
                if (digits) { u = u.TrimStart('0'); if (u.Length == 0) u = "0"; }
            }
            return u;
        }

        private static readonly char[] Space = { ' ' };

        public static string[] Words(string unified)
        {
            return unified.Split(Space, StringSplitOptions.RemoveEmptyEntries);
        }

        /// <summary>
        /// كلمات الاسم بعد حذف الألقاب و«بن» وضم الأسماء المركبة:
        /// «د. عبد الله بن نور الدين» ← [عبدالله، نورالدين].
        /// </summary>
        public static string[] NameTokens(string unified)
        {
            string[] w = Words(unified);
            int start = 0;
            while (w.Length - start > 2 && ArabicNames.Titles.Contains(w[start])) start++;

            List<string> t = new List<string>(w.Length);
            for (int i = start; i < w.Length; i++)
            {
                string x = w[i];
                bool hasNext = i + 1 < w.Length;
                if (t.Count > 0 && hasNext && ArabicNames.Connectors.Contains(x)) continue;
                if (hasNext && x == "\u0627\u0644") { t.Add(x + w[++i]); continue; }   // «ال جبوري» و«آل سعود»
                if (hasNext && ArabicNames.Prefixes.Contains(x))
                {
                    if (x == "\u0627\u0628\u064A" || x == "\u0627\u0628\u0627") x = "\u0627\u0628\u0648"; // ابي/ابا ← ابو
                    t.Add(x + w[++i]);
                    continue;
                }
                if (t.Count > 0 && ArabicNames.Suffixes.Contains(x)) { t[t.Count - 1] += x; continue; }
                t.Add(x);
            }
            return t.ToArray();
        }

        /// <summary>يحذف «ال» التعريف: الجبوري ← جبوري.</summary>
        public static string StripAl(string t)
        {
            if (t.Length >= 5 && t[0] == '\u0627' && t[1] == '\u0644' && !ArabicNames.NotDefinite.Contains(t)) return t.Substring(2);
            return t;
        }
    }
}
