using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SmartMerge
{
    /// <summary>قراءة CSV والنص الملصوق. يكشف الترميز والفاصل، لأن Excel يفسد العربية في ملفات CSV كثيرة.</summary>
    public static class Delimited
    {
        /// <summary>BOM إن وُجد، ثم UTF-8 إن كان صالحًا، وإلا فترميز ويندوز العربي 1256.</summary>
        public static string Decode(byte[] b)
        {
            if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) return Encoding.UTF8.GetString(b, 3, b.Length - 3);
            if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE) return Encoding.Unicode.GetString(b, 2, b.Length - 2);
            if (b.Length >= 2 && b[0] == 0xFE && b[1] == 0xFF) return Encoding.BigEndianUnicode.GetString(b, 2, b.Length - 2);
            try { return new UTF8Encoding(false, true).GetString(b); }
            catch (DecoderFallbackException) { return Encoding.GetEncoding(1256).GetString(b); }
        }

        /// <summary>مصفوفة تبدأ من 1 كما يعيدها Excel، أو null إن كان النص فارغًا.</summary>
        public static object[,] Parse(string text)
        {
            char sep = Separator(text);
            List<List<string>> rows = new List<List<string>>();
            List<string> row = new List<string>();
            StringBuilder cell = new StringBuilder();
            bool quoted = false, wasQuoted = false;
            int cols = 0;
            HashSet<long> asText = new HashSet<long>();     // ما وُضع بين علامتي تنصيص يبقى نصًا
            for (int i = 0; i <= text.Length; i++)
            {
                char c = i < text.Length ? text[i] : '\n';
                if (quoted && i < text.Length)
                {
                    if (c != '"') cell.Append(c);
                    else if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                    else quoted = false;
                    continue;
                }
                if (c == '"' && cell.Length == 0) { quoted = wasQuoted = true; continue; }
                if (c != sep && c != '\n' && c != '\r') { cell.Append(c); continue; }
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                if (wasQuoted) asText.Add(((long)rows.Count << 20) | (uint)row.Count);
                row.Add(cell.ToString());
                cell.Length = 0;
                wasQuoted = false;
                if (c == sep) continue;
                if (row.Count > 1 || row[0].Length > 0) { rows.Add(row); cols = Math.Max(cols, row.Count); }
                row = new List<string>();
            }
            if (rows.Count == 0) return null;
            object[,] a = (object[,])Array.CreateInstance(typeof(object), new int[] { rows.Count, cols }, new int[] { 1, 1 });
            for (int r = 0; r < rows.Count; r++)
                for (int c = 0; c < rows[r].Count; c++)
                    a[r + 1, c + 1] = Typed(rows[r][c], asText.Contains(((long)r << 20) | (uint)c));
            return a;
        }

        /// <summary>رقم فقط إن لم نفقد شيئًا: "00123" والأرقام الطويلة تبقى نصًا.</summary>
        private static object Typed(string s, bool keepText)
        {
            if (s.Length == 0) return null;
            string t = s.Trim();
            double d;
            if (!keepText && t.Length > 0 && t.Length <= 15 && !(t.Length > 1 && t[0] == '0' && t[1] != '.') && t[0] != '+'
                && double.TryParse(t, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out d)) return d;
            return s;
        }

        private static char Separator(string text)
        {
            char best = ',';
            int top = 0;
            foreach (char sep in new char[] { '\t', ',', ';', '|' })
            {
                int lines = 0, total = 0, now = 0, min = int.MaxValue;
                bool quoted = false;
                for (int i = 0; i < text.Length && lines < 20; i++)
                {
                    char c = text[i];
                    if (c == '"') quoted = !quoted;
                    else if (quoted) continue;
                    else if (c == sep) now++;
                    else if (c == '\n') { lines++; total += now; min = Math.Min(min, now); now = 0; }
                }
                if (now > 0) { lines++; total += now; min = Math.Min(min, now); }
                int score = lines == 0 ? 0 : (min == int.MaxValue ? 0 : min) * 1000 + total;    // الفاصل الحقيقي موجود في كل سطر
                if (score > top) { top = score; best = sep; }
            }
            return best;
        }
    }
}
