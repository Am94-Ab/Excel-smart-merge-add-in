using System;
using System.Collections.Generic;

namespace SmartMerge
{
    public sealed class Finding
    {
        public bool Warning;
        public string Text;
        public Finding(bool warning, string text) { Warning = warning; Text = text; }
    }

    /// <summary>يقترح أعمدة الربط، ويشرح للمستخدم مشاكل بياناته قبل الدمج.</summary>
    public static class Advisor
    {
        private const int Sample = 2000;

        public static bool MostlyArabic(TableData t, int col)
        {
            int seen = 0, arabic = 0;
            for (int r = 0; r < t.RowCount && seen < 200; r++)
            {
                string s = Normalizer.CellText(t[r, col]);
                foreach (char c in s)
                {
                    if (!char.IsLetter(c)) continue;
                    seen++;
                    if (c >= '\u0621' && c <= '\u06FF') arabic++;
                    break;
                }
            }
            return arabic * 2 > seen;
        }

        /// <summary>نوع المقارنة المناسب لزوج أعمدة: الأسماء اللاتينية في الجهتين نص عام، ومقابل العربية أسماء.</summary>
        public static KeyKind GuessPair(TableData l, int i, TableData r, int j)
        {
            KeyKind a = GuessKind(l, i), b = GuessKind(r, j);
            if (a == KeyKind.Name && b == KeyKind.Name && !MostlyArabic(l, i) && !MostlyArabic(r, j)) return KeyKind.Text;
            if (a != b && (a == KeyKind.Name || b == KeyKind.Name) && (a == KeyKind.Text || b == KeyKind.Text)) return KeyKind.Name;
            return a;
        }

        public static KeyKind GuessKind(TableData t, int col)
        {
            string format = col < t.ColumnCount ? t.Formats[col] ?? "" : "";
            string head = Normalizer.Unify(t.HeaderOf(col), true, false);
            int numbers = 0, dates = 0, phones = 0;
            int seen = 0, codes = 0, arabic = 0, latin = 0, words = 0;
            for (int r = 0; r < t.RowCount && seen < 300; r++)
            {
                string s = Normalizer.Clean(Normalizer.CellText(t[r, col]));
                if (s.Length == 0) continue;
                seen++;
                bool digit = false, ar = false, la = false;
                foreach (char c in s) { if (char.IsDigit(c)) digit = true; else if (c >= '\u0621' && c <= '\u064A') ar = true; else if (char.IsLetter(c)) la = true; }
                object v = t[r, col];
                if (v is double) numbers++;
                else if (digit && s.IndexOfAny(new char[] { '/', '-', '.' }) > 0 && Values.Date(v) != null) dates++;
                string p = Values.Phone(v);
                if (p.Length == 10 && p[0] == '7' && !la && !ar) phones++;
                if (la && !ar && !digit) latin++;
                int w = s.Split(' ').Length;
                if (digit && w <= 2) codes++;
                if (ar) arabic++;
                words += w;
            }
            if (seen == 0) return KeyKind.Text;
            string h = head;
            bool dateFormat = numbers > seen / 2 && (format.IndexOf("yy", StringComparison.OrdinalIgnoreCase) >= 0 || format.IndexOf("d", StringComparison.OrdinalIgnoreCase) >= 0 && format.IndexOf("m", StringComparison.OrdinalIgnoreCase) >= 0);
            if (dateFormat || dates >= seen * .7) return KeyKind.Date;
            if (phones >= seen * .8 && (h.Contains("هاتف") || h.Contains("موبايل") || h.Contains("جوال") || h.Contains("phone") || h.Contains("mobile") || phones > numbers)) return KeyKind.Phone;
            if (numbers >= seen * .7 && (h.Contains("مبلغ") || h.Contains("سعر") || h.Contains("راتب") || h.Contains("amount") || h.Contains("price") || h.Contains("total"))) return KeyKind.Amount;
            if (codes >= seen * .7) return KeyKind.Code;
            bool nameHeader = h.Contains("اسم") && !h.Contains("اسم الماده") && !h.Contains("اسم المنتج") && !h.Contains("اسم الشركه");
            double avg = words / (double)seen;
            if (arabic >= seen * .6 && (nameHeader || (avg >= 2 && avg <= 6 && h.IndexOf("عنوان", StringComparison.Ordinal) < 0))) return KeyKind.Name;
            if (latin >= seen * .6 && avg >= 2 && avg <= 6 && (h.Contains("name") || h.Contains("اسم") || h.Contains("student") || h.Contains("طالب"))) return KeyKind.Name;
            return KeyKind.Text;
        }

        /// <summary>عمود تسلسل (ت: 1، 2، 3…) يتطابق في كل الجداول ولا معنى للربط به.</summary>
        public static bool IsSerial(TableData t, int col)
        {
            if (t.RowCount < 2) return false;
            double prev = 0;
            for (int r = 0; r < t.RowCount && r < 200; r++)
            {
                object v = t[r, col];
                if (!(v is double)) return false;
                double d = (double)v;
                if (r == 0 ? d > 1 : d != prev + 1) return false;
                prev = d;
            }
            return true;
        }

        /// <summary>أفضل زوج أعمدة للربط، أو null إن لم يوجد تشابه.</summary>
        public static KeyPair Suggest(TableData l, TableData r) { return Suggest(l, r, new List<KeyPair>()); }

        /// <param name="used">حقول مختارة سابقًا، كي يُقترح غيرها عند إضافة حقل.</param>
        public static KeyPair Suggest(TableData l, TableData r, List<KeyPair> used)
        {
            KeyPair best = null;
            double top = .25;
            HashSet<string>[] rv = new HashSet<string>[r.ColumnCount];
            KeyKind[] rk = new KeyKind[r.ColumnCount];
            for (int j = 0; j < r.ColumnCount; j++) { int j1 = j; rk[j] = GuessKind(r, j); if (!IsSerial(r, j) && !used.Exists(delegate(KeyPair k) { return Array.IndexOf(r.Parts(k.Right), j1) >= 0; })) rv[j] = Distinct(r, j, rk[j], 20000); }

            for (int i = 0; i < l.ColumnCount; i++)
            {
                int i1 = i;
                if (IsSerial(l, i) || used.Exists(delegate(KeyPair k) { return Array.IndexOf(l.Parts(k.Left), i1) >= 0; })) continue;
                KeyKind lk = GuessKind(l, i);
                HashSet<string> lv = Distinct(l, i, lk, Sample);
                if (lv.Count == 0) continue;
                int scan = Math.Min(l.RowCount, Sample);
                double distinct = lv.Count / (double)scan, filled = FillRate(l, i);
                string lh = Normalizer.Unify(l.Headers[i], true, false);
                for (int j = 0; j < r.ColumnCount; j++)
                {
                    if (rv[j] == null || rv[j].Count == 0 || lk != rk[j]) continue;
                    int hit = 0;
                    foreach (string s in lv) if (rv[j].Contains(s)) hit++;
                    double overlap = hit / (double)Math.Min(lv.Count, rv[j].Count);
                    if (lk == KeyKind.Name) overlap = Math.Max(overlap, .8 * SharedStarts(lv, rv[j]));     // ثلاثي مقابل رباعي
                    string rh = Normalizer.Unify(r.Headers[j], true, false);
                    double header = lh.Length == 0 || rh.Length == 0 ? 0 : lh == rh ? .3 : lh.Contains(rh) || rh.Contains(lh) ? .2 : 0;
                    double score = Math.Min(1, overlap) * Math.Min(1, .2 + distinct) * filled + header * (.3 + distinct);
                    if (lk == KeyKind.Name) score += .2;
                    if (lk == KeyKind.Code && IsMeasure(l, i)) score *= .3;                           // درجات وأعمار تتساوى بين أشخاص مختلفين
                    if (lk == KeyKind.Date || lk == KeyKind.Amount) score *= .5;      // تتكرر بين أشخاص مختلفين، فهي تؤكد ولا تعرّف
                    if (score > top) { top = score; best = new KeyPair(i, j, GuessPair(l, i, r, j)); }
                }
            }
            return best;
        }

        /// <summary>نسبة الأسماء التي يبدأ مثلها (الاسم واسم الأب) في الجدول الآخر.</summary>
        private static double SharedStarts(HashSet<string> a, HashSet<string> b)
        {
            HashSet<string> starts = new HashSet<string>(StringComparer.Ordinal);
            foreach (string s in b) starts.Add(Start(s));
            int hit = 0;
            foreach (string s in a) if (starts.Contains(Start(s))) hit++;
            return hit / (double)Math.Max(1, Math.Min(a.Count, b.Count));
        }

        private static string Start(string name)
        {
            int i = name.IndexOf(' ');
            i = i < 0 ? -1 : name.IndexOf(' ', i + 1);
            return i < 0 ? name : name.Substring(0, i);
        }

        /// <summary>أرقام صغيرة بلا عنوان يدل على رقم تعريفي: قياس (درجة، عمر، كمية) لا هوية.</summary>
        private static bool IsMeasure(TableData t, int col)
        {
            string h = " " + Normalizer.Unify(t.HeaderOf(col), true, false) + " ";
            foreach (string id in new string[] { "رقم", "رمز", "كود", "هويه", "تسلسل", " id ", "code", "number", " no " }) if (h.Contains(id)) return false;
            for (int r = 0; r < t.RowCount && r < 300; r++)
            {
                object v = t[r, col];
                if (v != null && (!(v is double) || Math.Abs((double)v) >= 10000)) return false;
            }
            return true;
        }

        /// <summary>عمود نصفه فارغ لا يصلح مفتاحًا وحده.</summary>
        private static double FillRate(TableData t, int col)
        {
            int n = 0, rows = Math.Min(t.RowCount, Sample);
            for (int r = 0; r < rows; r++) if (Normalizer.CellText(t[r, col]).Length > 0) n++;
            return rows == 0 ? 0 : n / (double)rows;
        }

        /// <summary>العمود الأنسب لكشف التكرار: الاسم أولًا، ثم الهاتف، ثم أكثر الأعمدة تنوعًا.</summary>
        public static KeyPair SuggestOne(TableData t)
        {
            KeyPair best = null;
            double top = -1;
            for (int c = 0; c < t.ColumnCount; c++)
            {
                if (IsSerial(t, c)) continue;
                KeyKind k = GuessKind(t, c);
                double distinct = Distinct(t, c, k, Sample).Count / (double)Math.Max(1, Math.Min(t.RowCount, Sample));
                double score = distinct + (k == KeyKind.Name ? 1 : k == KeyKind.Phone ? .6 : k == KeyKind.Text ? .3 : 0);
                if (score > top) { top = score; best = new KeyPair(c, c, k == KeyKind.Name && !MostlyArabic(t, c) ? KeyKind.Text : k); }
            }
            return best;
        }

        private static HashSet<string> Distinct(TableData t, int col, KeyKind kind, int limit)
        {
            HashSet<string> set = new HashSet<string>(StringComparer.Ordinal);
            for (int r = 0; r < t.RowCount && r < limit; r++)
            {
                string raw = Normalizer.CellText(t[r, col]);
                string s;
                double? n;
                switch (kind)
                {
                    case KeyKind.Code: s = Normalizer.Code(raw, true); break;
                    case KeyKind.Phone: s = Values.Phone(raw); break;
                    case KeyKind.Date: n = Values.Date(t[r, col]); s = n == null ? "" : n.ToString(); break;
                    case KeyKind.Amount: n = Values.Amount(t[r, col]); s = n == null ? "" : n.ToString(); break;
                    default: s = Normalizer.Unify(raw, true, false); break;
                }
                if (kind == KeyKind.Name)
                {
                    bool guess;
                    if (LatinNames.IsLatin(s)) s = LatinNames.ToArabic(s, out guess);
                    s = string.Join(" ", Normalizer.NameTokens(s));
                }
                if (s.Length > 0) set.Add(s);
            }
            return set;
        }

        /// <summary>التشخيص المعروض أعلى شاشة المراجعة. الأهم أولًا.</summary>
        public static List<Finding> Diagnose(TableData l, TableData r, MergeOptions opt, MatchResult m, JoinKind kind, DuplicatePolicy dup)
        {
            List<Finding> f = new List<Finding>();
            if (m.Self) { Repeats(f, l, opt, m); return f; }
            int groups = 0, rows = 0;
            foreach (RowMatch x in m.Matches)
                if (x.Accepted && x.Chosen != null && x.Chosen.Right.Rows.Count > 1) { groups++; rows += x.Chosen.Right.Rows.Count; }
            if (groups > 0)
                f.Add(new Finding(true, dup == DuplicatePolicy.AllRows
                    ? Lang.T("مفاتيح مكررة في الجدول الثاني: " + N(groups) + " (في " + N(rows) + " من صفوفه). سيتكرر صف الجدول الأول بعددها. قد يكون تشابه أسماء، فتحقق منها.",
                             "Repeated keys in the second table: " + N(groups) + " (across " + N(rows) + " of its rows). First-table rows will repeat for each one. They may be different people with the same name, so check them.")
                    : Lang.T("مفاتيح مكررة في الجدول الثاني: " + N(groups) + ". سيؤخذ أول صف فقط ويُهمل الباقي.",
                             "Repeated keys in the second table: " + N(groups) + ". Only the first row is used; the rest are ignored.")));

            long outRows = new JoinBuilder(l, r, m, opt).CountRows(kind, dup);
            if (kind == JoinKind.LeftOuter && outRows > l.RowCount)
                f.Add(new Finding(true, Lang.T("النتيجة أكبر من الجدول الأول: " + N(outRows) + " صف بدل " + N(l.RowCount) + ".",
                                               "The result is larger than the first table: " + N(outRows) + " rows instead of " + N(l.RowCount) + ".")));
            if (m.BlankLeft.Count > 0) f.Add(new Finding(true, Lang.T("صفوف بلا مفتاح في الجدول الأول: " + N(m.BlankLeft.Count) + " (لن تُطابق).",
                                                                       "Rows with no key in the first table: " + N(m.BlankLeft.Count) + " (never matched).")));
            if (m.BlankRight.Count > 0) f.Add(new Finding(true, Lang.T("صفوف بلا مفتاح في الجدول الثاني: " + N(m.BlankRight.Count) + " (لن تُطابق).",
                                                                        "Rows with no key in the second table: " + N(m.BlankRight.Count) + " (never matched).")));

            foreach (KeyPair k in opt.Keys)
            {
                Column(f, l, k.Left, Lang.T("الأول", "first"));
                Column(f, r, k.Right, Lang.T("الثاني", "second"));
                if (k.Kind == KeyKind.Code && MostlyNumbers(l, k.Left) != MostlyNumbers(r, k.Right))
                    f.Add(new Finding(false, Lang.T("«" + l.HeaderOf(k.Left) + "»: أرقام في جدول ونصوص في الآخر. عولج الفرق تلقائيًا.",
                        "\u201C" + l.HeaderOf(k.Left) + "\u201D: numbers in one table, text in the other. Handled automatically.")));
            }
            int unified = m.CountRows(MatchState.Unified);
            if (unified > 0) f.Add(new Finding(false, Lang.T("طوبقت رغم اختلاف الكتابة (همزات، تاء مربوطة، مسافات…): " + N(unified) + " صف.",
                "Matched despite different writing (hamza, ta marbuta, spaces\u2026): " + N(unified) + " rows.")));
            return f;
        }

        private static void Repeats(List<Finding> f, TableData t, MergeOptions opt, MatchResult m)
        {
            int same = 0, extra = 0, review = 0;
            foreach (RowMatch x in m.Matches)
            {
                if (x.Left.Rows.Count > 1) { same++; extra += x.Left.Rows.Count - 1; }
                if (x.State == MatchState.Review) review++;
            }
            if (same > 0) f.Add(new Finding(true, Lang.T("قيم مكررة بعد توحيد الكتابة: " + N(same) + "، والصفوف الزائدة: " + N(extra) + ".",
                "Values repeated once spelling is unified: " + N(same) + ". Extra rows: " + N(extra) + ".")));
            if (review > 0) f.Add(new Finding(true, Lang.T("أزواج متشابهة تحتاج قرارك: " + N(review) + ".", "Similar pairs that need your decision: " + N(review) + ".")));
            if (m.BlankLeft.Count + m.BlankRight.Count > 0) f.Add(new Finding(true, Lang.T("صفوف بلا قيمة في عمود المقارنة: " + N(m.BlankRight.Count) + " (تبقى كما هي).",
                "Rows with an empty comparison column: " + N(m.BlankRight.Count) + " (left as they are).")));
            foreach (KeyPair k in opt.Keys) Column(f, t, k.Left, Lang.T("المحدد", "selected"));
            if (f.Count == 0) f.Add(new Finding(false, Lang.T("لم يُعثر على تكرار تام.", "No exact repeats found.")));
        }

        private static void Column(List<Finding> f, TableData t, int key, string which)
        {
            foreach (int col in t.Parts(key)) RealColumn(f, t, col, which);
        }

        private static void RealColumn(List<Finding> f, TableData t, int col, string which)
        {
            int messy = 0, errors = 0;
            for (int r = 0; r < t.RowCount; r++)
            {
                object v = t[r, col];
                if (Normalizer.IsError(v)) errors++;
                string s = v as string;
                if (s != null && s.Length > 0 && Normalizer.Clean(s) != s) messy++;
            }
            if (errors > 0) f.Add(new Finding(true, Lang.T("خلايا فيها خطأ مثل \u200E#N/A في «" + t.HeaderOf(col) + "» بالجدول " + which + ": " + N(errors) + ".",
                "Error cells such as #N/A in \u201C" + t.HeaderOf(col) + "\u201D, " + which + " table: " + N(errors) + ".")));
            if (messy > 0) f.Add(new Finding(false, Lang.T("مسافات زائدة أو محارف خفية في «" + t.HeaderOf(col) + "» بالجدول " + which + ": " + N(messy) + ". عولجت أثناء المقارنة.",
                "Extra spaces or hidden characters in \u201C" + t.HeaderOf(col) + "\u201D, " + which + " table: " + N(messy) + ". Handled during matching.")));
        }

        private static bool MostlyNumbers(TableData t, int col)
        {
            int n = 0, seen = 0;
            for (int r = 0; r < t.RowCount && seen < 500; r++) { object v = t[r, col]; if (v == null) continue; seen++; if (v is double) n++; }
            return n * 2 > seen;
        }

        public static string N(long n) { return n.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture); }
    }
}
