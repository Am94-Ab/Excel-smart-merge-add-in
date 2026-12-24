using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SmartMerge
{
    /// <summary>تحويل قيم الخلايا إلى هاتف أو تاريخ أو مبلغ، مهما كانت طريقة كتابتها.</summary>
    public static class Values
    {
        private static readonly char[] PhoneSplit = { '/', '\\', ',', ';', '|', '\u060C', '\n' };

        /// <summary>آخر عشرة أرقام من أول هاتف في الخلية: ‎+964 770 123 4567 = 07701234567.</summary>
        public static string Phone(object v)
        {
            string s = Normalizer.Unify(Normalizer.CellText(v), true, true);
            string first = s;
            foreach (string part in s.Split(PhoneSplit)) if (Digits(part).Length >= 6) { first = part; break; }
            string d = Digits(first).TrimStart('0');
            return d.Length > 10 ? d.Substring(d.Length - 10) : d;
        }

        private static string Digits(string s)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in s) if (c >= '0' && c <= '9') sb.Append(c);
            return sb.ToString();
        }

        /// <summary>المبلغ كرقم: "1,250.50 د.ع" و"١٢٥٠٫٥" و"(300)" كلها مفهومة.</summary>
        public static double? Amount(object v)
        {
            if (v is double) return (double)v;
            string s = Normalizer.Unify(Normalizer.CellText(v).Replace('\u066B', '.').Replace("\u066C", ""), true, true);
            if (s.Length == 0) return null;
            bool negative = s.StartsWith("(") && s.EndsWith(")") || s.StartsWith("-") || s.EndsWith("-");
            StringBuilder n = new StringBuilder();
            bool started = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c >= '0' && c <= '9') { n.Append(c); started = true; }
                else if (started && (c == '.' || c == ',') && i + 1 < s.Length && char.IsDigit(s[i + 1])) n.Append(c);
                else if (started && (c == ' ' || c == '\u060C') && i + 1 < s.Length && char.IsDigit(s[i + 1])) continue;
                else if (started) break;
            }
            string t = n.ToString();
            int comma = t.LastIndexOf(','), dot = t.LastIndexOf('.');
            // 1.250,50 أوروبية: الفاصلة بعد النقطة وبعدها رقمان
            if (comma > dot && t.Length - comma - 1 <= 2 && t.IndexOf(',') == comma) t = t.Replace(".", "").Replace(',', '.');
            else t = t.Replace(",", "");
            double d;
            if (!double.TryParse(t, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out d)) return null;
            return negative ? -d : d;
        }

        private static readonly Dictionary<string, int> Months = BuildMonths();

        private static Dictionary<string, int> BuildMonths()
        {
            Dictionary<string, int> m = new Dictionary<string, int>(StringComparer.Ordinal);
            string[] sets =
            {
                "كانون الثاني|شباط|آذار|نيسان|أيار|حزيران|تموز|آب|أيلول|تشرين الأول|تشرين الثاني|كانون الأول",
                "يناير|فبراير|مارس|أبريل|مايو|يونيو|يوليو|أغسطس|سبتمبر|أكتوبر|نوفمبر|ديسمبر",
                "january|february|march|april|may|june|july|august|september|october|november|december",
                "jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec"
            };
            foreach (string set in sets)
            {
                string[] names = set.Split('|');
                for (int i = 0; i < 12; i++) m[Normalizer.Unify(names[i], true, false)] = i + 1;
            }
            return m;
        }

        /// <summary>التاريخ كرقم Excel التسلسلي. عند الالتباس يُقدَّم اليوم على الشهر (5/3/2001 = 5 آذار).</summary>
        public static double? Date(object v)
        {
            if (v is double) return Math.Floor((double)v);
            string s = Normalizer.Unify(Normalizer.CellText(v), true, false);
            if (s.Length == 0) return null;
            List<int> nums = new List<int>();
            StringBuilder word = new StringBuilder();
            foreach (string w in s.Split(' '))
            {
                int n;
                if (w.Length <= 4 && int.TryParse(w, NumberStyles.None, CultureInfo.InvariantCulture, out n)) { if (nums.Count < 3) nums.Add(n); }
                else if (w.Length == 8 && int.TryParse(w, NumberStyles.None, CultureInfo.InvariantCulture, out n)) { nums.Add(n / 10000); nums.Add(n / 100 % 100); nums.Add(n % 100); }
                else if (char.IsLetter(w[0])) word.Append(word.Length > 0 ? " " : "").Append(w);
            }
            int month = 0;
            string text = word.ToString();
            if (text.Length > 0)
                foreach (KeyValuePair<string, int> m in Months)
                    if (text == m.Key || (" " + text + " ").Contains(" " + m.Key + " ")) { month = m.Value; if (text == m.Key) break; }
            if (month > 0)
            {
                if (nums.Count < 2) return null;
                return nums[0] > 31 ? Serial(nums[0], month, nums[1]) : Serial(nums[1], month, nums[0]);
            }
            if (nums.Count < 3) return null;
            if (nums[0] > 31) return Serial(nums[0], nums[1], nums[2]);
            return Serial(nums[2], nums[1], nums[0]) ?? Serial(nums[2], nums[0], nums[1]);
        }

        private static double? Serial(int y, int m, int d)
        {
            if (y < 100) y += y < 40 ? 2000 : 1900;
            if (y < 1900 || y > 2200 || m < 1 || m > 12 || d < 1 || d > DateTime.DaysInMonth(y, m)) return null;
            return new DateTime(y, m, d).ToOADate();
        }
    }
}
