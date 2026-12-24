using System;
using System.Collections.Generic;

namespace SmartMerge
{
    /// <summary>نتيجة مقارنة قيمتين. السبب يُبنى عند العرض فقط (explain) لأنه مكلف ويتبع لغة الواجهة.</summary>
    public struct Comparison
    {
        public double Score;
        public bool Conflict;   // اسمان معروفان مختلفان، أو رقمان مختلفان: لا يُقبل تلقائيًا
        public string Reason;
    }

    public static class Similarity
    {
        private const double GivenNameWeight = 1.4;  // الاسم الأول هو الشخص، والبقية آباؤه
        private const double GapCost = 0.45;         // اسم ناقص في أحد الجدولين
        private const double SameToken = 0.5;        // أقل من ذلك: كلمتان مختلفتان
        private const double SureTypo = 0.7;         // بين الاثنين: قد يكون خطأً إملائيًا وقد يكون اسمًا آخر، فالقرار للمستخدم

        // ---- المسافة بين كلمتين ----

        private static readonly Dictionary<int, double> Confusable = BuildConfusable();

        private static Dictionary<int, double> BuildConfusable()
        {
            Dictionary<int, double> d = new Dictionary<int, double>();
            // تشابه في النطق
            Pair(d, "ضظ", .2); Pair(d, "ضذ", .3); Pair(d, "ظذ", .3); Pair(d, "ذز", .3); Pair(d, "ثس", .3); Pair(d, "صس", .3); Pair(d, "طت", .3);
            Pair(d, "ذد", .4); Pair(d, "ثت", .4); Pair(d, "قك", .4); Pair(d, "غق", .4); Pair(d, "ظز", .4);
            Pair(d, "ضد", .5); Pair(d, "هح", .5); Pair(d, "ها", .5); Pair(d, "ايو", .5);
            Pair(d, "چج", .2); Pair(d, "گك", .2); Pair(d, "ڤف", .2); Pair(d, "پب", .2);
            // تشابه في الرسم (النقاط)
            Pair(d, "بتثن", .6); Pair(d, "جحخ", .5); Pair(d, "رز", .5); Pair(d, "سش", .5);
            Pair(d, "عغ", .5); Pair(d, "فق", .5); Pair(d, "صض", .5); Pair(d, "طظ", .5);
            return d;
        }

        private static void Pair(Dictionary<int, double> d, string letters, double cost)
        {
            for (int i = 0; i < letters.Length; i++)
                for (int j = 0; j < letters.Length; j++)
                    if (i != j)
                    {
                        int key = (letters[i] << 16) | letters[j];
                        double old;
                        if (!d.TryGetValue(key, out old) || cost < old) d[key] = cost;
                    }
        }

        private static double Substitute(char a, char b)
        {
            if (a == b) return 0;
            double c;
            return Confusable.TryGetValue((a << 16) | b, out c) ? c : 1;
        }

        private static double Drop(string s, int i)
        {
            char c = s[i];
            if (i > 0 && s[i - 1] == c) return .3;                              // حرف مكرر
            if (c == '\u0627' || c == '\u0648' || c == '\u064A') return .5;     // حرف مد
            if (c == '\u0647' && i == s.Length - 1) return .5;                  // تاء مربوطة ساقطة
            return 1;
        }

        /// <summary>مسافة تحرير موزونة (مع تبديل حرفين متجاورين).</summary>
        public static double Distance(string a, string b)
        {
            int n = a.Length, m = b.Length;
            double[] prev2 = new double[m + 1], prev = new double[m + 1], cur = new double[m + 1];
            for (int j = 1; j <= m; j++) prev[j] = prev[j - 1] + Drop(b, j - 1);
            for (int i = 1; i <= n; i++)
            {
                double dropA = Drop(a, i - 1);
                cur[0] = prev[0] + dropA;
                for (int j = 1; j <= m; j++)
                {
                    double v = Math.Min(prev[j] + dropA, Math.Min(cur[j - 1] + Drop(b, j - 1),
                                        prev[j - 1] + Substitute(a[i - 1], b[j - 1])));
                    if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                        v = Math.Min(v, prev2[j - 2] + .7);
                    cur[j] = v;
                }
                double[] t = prev2; prev2 = prev; prev = cur; cur = t;
            }
            return prev[m];
        }

        private static double Closeness(string a, string b)
        {
            int max = Math.Max(a.Length, b.Length);
            if (max == 0) return 1;
            int diff = Math.Abs(a.Length - b.Length);
            if (diff * 2 > max) return 0;
            return Math.Max(0, 1 - Distance(a, b) / max);
        }

        // ---- كلمات الأسماء ----

        private static readonly string Abd = "\u0639\u0628\u062F";

        /// <summary>تشابه كلمتين من اسمين. conflict = اسمان معروفان مختلفان.</summary>
        public static double NameToken(string a, string b, out bool conflict)
        {
            conflict = false;
            if (a == b) return 1;
            string x = Normalizer.StripAl(a), y = Normalizer.StripAl(b);
            if (x == y) return .98;

            if (x.StartsWith(Abd, StringComparison.Ordinal) && y.StartsWith(Abd, StringComparison.Ordinal))
            {
                string p = AfterAbd(x), q = AfterAbd(y);
                if (p == q) return .98;
                if (ArabicNames.AbdParts.Contains(p) && ArabicNames.AbdParts.Contains(q)) { conflict = true; return .25; }
            }
            if (ArabicNames.Known.Contains(x) && ArabicNames.Known.Contains(y)) { conflict = true; return .25; }

            // «نورالدين» و«صلاحالدين» يشتركان في اللاحقة فقط، فالمقارنة لما قبلها
            foreach (string end in ArabicNames.Suffixes)
                if (x.Length > end.Length && y.Length > end.Length && x.EndsWith(end, StringComparison.Ordinal) && y.EndsWith(end, StringComparison.Ordinal))
                    return NameToken(x.Substring(0, x.Length - end.Length), y.Substring(0, y.Length - end.Length), out conflict);

            double s = Closeness(x, y);
            conflict = s < SureTypo;
            return s < SameToken ? 0 : s;
        }

        private static string AfterAbd(string t)
        {
            string r = t.Substring(3);
            return r.Length >= 4 && r[0] == '\u0627' && r[1] == '\u0644' && r != "\u0627\u0644\u0644\u0647" ? r.Substring(2) : r;
        }

        /// <summary>
        /// مقارنة اسمين كاملين بمحاذاة تحافظ على الترتيب (الابن ثم الأب ثم الجد)،
        /// وتسمح بأسماء ناقصة وبكلمتين كُتبتا متصلتين.
        /// </summary>
        public static Comparison Names(string[] a, string[] b, bool explain)
        {
            Comparison r = new Comparison();
            int n = a.Length, m = b.Length;
            if (n == 0 || m == 0) return r;

            // gain = مجموع أوزان التطابق − كلفة الأسماء الناقصة
            double[,] best = new double[n + 1, m + 1];
            byte[,] move = new byte[n + 1, m + 1]; // 1 قطري، 2 نقص من ب، 3 نقص من أ، 4 كلمتان من أ مقابل واحدة، 5 العكس
            for (int i = 1; i <= n; i++) { best[i, 0] = best[i - 1, 0] - Gap(i - 1); move[i, 0] = 2; }
            for (int j = 1; j <= m; j++) { best[0, j] = best[0, j - 1] - Gap(j - 1); move[0, j] = 3; }
            bool c;
            for (int i = 1; i <= n; i++)
                for (int j = 1; j <= m; j++)
                {
                    double v = best[i - 1, j - 1] + Weight(i - 1, j - 1) * NameToken(a[i - 1], b[j - 1], out c);
                    byte mv = 1;
                    double t = best[i - 1, j] - Gap(i - 1);
                    if (t > v) { v = t; mv = 2; }
                    t = best[i, j - 1] - Gap(j - 1);
                    if (t > v) { v = t; mv = 3; }
                    if (i > 1 && Joined(a[i - 2], a[i - 1], b[j - 1]))
                    {
                        t = best[i - 2, j - 1] + (Weight(i - 2, j - 1) + 1) * .97;
                        if (t > v) { v = t; mv = 4; }
                    }
                    if (j > 1 && Joined(b[j - 2], b[j - 1], a[i - 1]))
                    {
                        t = best[i - 1, j - 2] + (Weight(i - 1, j - 2) + 1) * .97;
                        if (t > v) { v = t; mv = 5; }
                    }
                    best[i, j] = v;
                    move[i, j] = mv;
                }

            double got = 0, total = 0;
            int pairs = 0;
            List<string> spelling = null, different = null, missing = null;
            if (explain) { spelling = new List<string>(); different = new List<string>(); missing = new List<string>(); }
            for (int i = n, j = m; i > 0 || j > 0;)
            {
                switch (move[i, j])
                {
                    case 1:
                        i--; j--;
                        double w = Weight(i, j), s = NameToken(a[i], b[j], out c);
                        got += w * s; total += w; pairs++;
                        if (c) r.Conflict = true;
                        if (explain && c) different.Insert(0, a[i] + " \u2194 " + b[j]);
                        else if (explain && s < .97) spelling.Insert(0, a[i] + " \u2194 " + b[j]);
                        break;
                    case 2: i--; total += Gap(i); if (explain) missing.Insert(0, a[i]); break;
                    case 3: j--; total += Gap(j); if (explain) missing.Insert(0, b[j]); break;
                    case 4: i -= 2; j--; w = Weight(i, j) + 1; got += w * .97; total += w; pairs += 2; break;
                    default: i--; j -= 2; w = Weight(i, j) + 1; got += w * .97; total += w; pairs += 2; break;
                }
            }
            r.Score = total <= 0 ? 0 : Math.Max(0, got / total);
            if (pairs < 2 && (n > 1 || m > 1)) r.Score = Math.Min(r.Score, .5);  // اسم واحد مشترك لا يكفي

            if (!explain) return r;

            List<string> why = new List<string>();
            if (different.Count > 0) why.Add(Lang.T("اسم مختلف: ", "Different name: ") + List(different));
            if (spelling.Count > 0) why.Add(Lang.T("إملاء: ", "Spelling: ") + List(spelling));
            if (missing.Count > 0) why.Add(Lang.T("اسم ناقص: ", "Missing name: ") + List(missing));
            r.Reason = why.Count > 0 ? string.Join(" | ", why.ToArray()) : Lang.T("اختلاف في المسافات أو «ال»", "Spacing or \u201Cal-\u201D differs");
            return r;
        }

        private static string List(List<string> items) { return string.Join(Lang.T("، ", ", "), items.ToArray()); }

        private static double Weight(int i, int j) { return i == 0 && j == 0 ? GivenNameWeight : 1; }
        private static double Gap(int i) { return i == 0 ? GivenNameWeight : GapCost; }

        private static bool Joined(string first, string second, string whole)
        {
            return first.Length + second.Length == whole.Length
                && whole.StartsWith(first, StringComparison.Ordinal) && whole.EndsWith(second, StringComparison.Ordinal);
        }

        /// <summary>كالسابقة، لكن تقبل اللقب في أول الاسم أو آخره.</summary>
        public static Comparison NamesAnyOrder(string[] a, string[] b, bool explain)
        {
            Comparison best = Names(a, b, explain);
            if (a.Length < 2 || b.Length < 2) return best;
            foreach (string[] turned in new string[][] { Turn(b, 1), Turn(b, b.Length - 1) })
            {
                Comparison c = Names(a, turned, explain);
                if (c.Score <= best.Score) continue;
                best = c;
                if (explain && c.Score >= .97) best.Reason = Lang.T("ترتيب مختلف", "Different order");
            }
            return best;
        }

        private static string[] Turn(string[] t, int by)
        {
            string[] r = new string[t.Length];
            for (int i = 0; i < t.Length; i++) r[i] = t[(i + by) % t.Length];
            return r;
        }

        // ---- نصوص عامة (شركات، عناوين) ----

        /// <summary>تشابه نصين بغض النظر عن ترتيب الكلمات. weight يعطي الكلمات النادرة وزنًا أعلى.</summary>
        public static Comparison Texts(string[] a, string[] b, Func<string, double> weight, bool explain)
        {
            Comparison r = new Comparison();
            if (a.Length == 0 || b.Length == 0) return r;
            if (string.Concat(a) == string.Concat(b)) { r.Score = .98; r.Reason = Lang.T("اختلاف في المسافات", "Spacing differs"); return r; }

            bool[] used = new bool[b.Length];
            double got = 0, total = 0;
            List<string> onlyA = new List<string>(), onlyB = new List<string>(), spelling = new List<string>();
            foreach (string x in a)
            {
                int at = -1;
                double top = 0;
                for (int j = 0; j < b.Length; j++)
                {
                    if (used[j]) continue;
                    double s = TextToken(x, b[j]);
                    if (s > top) { top = s; at = j; }
                }
                if (at < 0 || top < .6) { onlyA.Add(x); continue; }
                used[at] = true;
                double w = (weight(x) + weight(b[at])) / 2;
                got += w * top; total += w;
                if (top < 1) spelling.Add(x + " \u2194 " + b[at]);
            }
            for (int j = 0; j < b.Length; j++) if (!used[j]) onlyB.Add(b[j]);

            // كلمات زائدة في طرف واحد (نقص) أخف من كلمات متعارضة في الطرفين
            bool clash = onlyA.Count > 0 && onlyB.Count > 0;
            double cost = clash ? 1 : .5;
            foreach (string x in onlyA) { total += cost * weight(x); if (clash || HasDigit(x)) r.Conflict = true; }
            foreach (string x in onlyB) { total += cost * weight(x); if (clash || HasDigit(x)) r.Conflict = true; }

            r.Score = total <= 0 ? 0 : got / total;
            if (!explain) return r;
            List<string> why = new List<string>();
            if (clash) why.Add(Lang.T("كلمات مختلفة: ", "Different words: ") + string.Join(" ", onlyA.ToArray()) + " \u2194 " + string.Join(" ", onlyB.ToArray()));
            if (spelling.Count > 0) why.Add(Lang.T("إملاء: ", "Spelling: ") + List(spelling));
            if (!clash && onlyA.Count + onlyB.Count > 0) why.Add(Lang.T("كلمات ناقصة: ", "Missing words: ") + string.Join(" ", (onlyA.Count > 0 ? onlyA : onlyB).ToArray()));
            r.Reason = why.Count > 0 ? string.Join(" | ", why.ToArray()) : Lang.T("اختلاف في ترتيب الكلمات", "Word order differs");
            return r;
        }

        private static double TextToken(string a, string b)
        {
            if (a == b) return 1;
            if (HasDigit(a) || HasDigit(b)) return 0;              // 12 ليست خطأً إملائيًا لـ 13
            string x = Normalizer.StripAl(a), y = Normalizer.StripAl(b);
            if (x == y) return .97;
            string s = x.Length < y.Length ? x : y, l = x.Length < y.Length ? y : x;
            if (s.Length >= 3 && l.StartsWith(s, StringComparison.Ordinal)) return Math.Max(.85, Closeness(x, y));  // Corp / Corporation
            return Closeness(x, y);
        }

        private static bool HasDigit(string s)
        {
            foreach (char c in s) if (c >= '0' && c <= '9') return true;
            return false;
        }

        // ---- مفتاح صوتي للبحث السريع عن المرشحين ----

        /// <summary>يطوي الحروف المتشابهة ويحذف حروف المد: «خضير» و«خظير» يعطيان المفتاح نفسه.</summary>
        public static string Phonetic(string token)
        {
            string t = Normalizer.StripAl(token);
            char[] buf = new char[t.Length];
            int n = 0;
            foreach (char raw in t)
            {
                char c = raw;
                switch (c)
                {
                    case 'ا': case 'و': case 'ي': case 'ه': continue;
                    case 'a': case 'e': case 'i': case 'o': case 'u': case 'y': case 'h':
                        if (n > 0) continue; break;
                    case 'ض': case 'ظ': case 'ذ': c = 'ز'; break;
                    case 'ث': case 'ص': c = 'س'; break;
                    case 'ط': c = 'ت'; break;
                    case 'ق': case 'غ': case 'گ': c = 'ك'; break;
                    case 'چ': c = 'ج'; break;
                    case 'ڤ': c = 'ف'; break;
                    case 'پ': c = 'ب'; break;
                }
                if (n > 0 && buf[n - 1] == c) continue;
                buf[n++] = c;
            }
            return n == 0 ? t : new string(buf, 0, n);
        }
    }
}
