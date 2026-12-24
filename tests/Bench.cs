using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using SmartMerge;

/// <summary>
/// قياس على أسماء مولَّدة نعرف مطابقاتها الصحيحة. التشويهات تمثل أخطاء إدخال شائعة،
/// والأسماء الدخيلة تختلف باسم واحد حقيقي (إخوة وتشابه أسماء).
/// </summary>
static class Bench
{
    static Random rnd;
    static readonly string[] First = ("محمد أحمد علي حسن حسين عمر خالد سعد مصطفى يوسف إبراهيم عبد_الله عبد_الرحمن كرار حيدر مهند ليث زيد أنس بلال طه ياسر وليد " +
        "فاطمة زينب مريم نور هدى سارة رنا آية زهراء رغد شهد إسراء دعاء هبة أسماء شيماء").Split(' ');
    static readonly string[] Father = ("محمد أحمد علي حسن حسين جاسم كاظم خليل إسماعيل محمود صالح عبد_الكريم عبد_القادر فاضل رعد سالم ناصر طارق قاسم هاشم خضير يونس عزيز شاكر " +
        "نجم مزهر دحام شلال مطلك ذياب عطية جبار فرحان صباح غانم فتحي سلطان لطيف نوري نور_الدين صلاح_الدين").Split(' ');
    static readonly string[] Family = ("الجبوري العبيدي الطائي الدليمي الشمري الحمداني الزبيدي النعيمي الحيالي السعدي الخفاجي الربيعي الموسوي التميمي الراوي العاني " +
        "الحديدي البدراني اللهيبي الجحيشي السبعاوي الطحان الملاح القصاب الصفار العمري الحسيني الأعرجي الخزرجي الكرخي").Split(' ');

    static string Pick(string[] a) { return a[rnd.Next(a.Length)].Replace('_', ' '); }

    static string[] Person() { return new string[] { Pick(First), Pick(Father), Pick(Father), Pick(Family) }; }

    static string Spelling(string s)     // اختلاف كتابة لا يغيّر الاسم
    {
        switch (rnd.Next(6))
        {
            case 0: return s.Replace('أ', 'ا').Replace('إ', 'ا').Replace('آ', 'ا');
            case 1: return s.Replace('ة', 'ه');
            case 2: return s.Replace('ى', 'ي');
            case 3: return s.Replace("عبد ", "عبد").Replace(" الدين", "الدين");
            case 4: return s.Replace(" ", "  ") + " ";
            default: return s.EndsWith("ي") ? s.Substring(0, s.Length - 1) + "ى" : s;
        }
    }

    static string Typo(string s)         // خطأ إملائي واحد
    {
        for (int tries = 0; tries < 30; tries++)
        {
            int i = rnd.Next(1, s.Length - 1);
            char c = s[i];
            if (c == ' ') continue;
            int k = rnd.Next(4);
            string swaps = "ضظ ذز صس طت حه قغ جخ رز سش";
            if (k == 0) { foreach (string p in swaps.Split(' ')) { int at = p.IndexOf(c); if (at >= 0) return s.Substring(0, i) + p[1 - at] + s.Substring(i + 1); } continue; }
            if (k == 1 && "اوي".IndexOf(c) >= 0) return s.Remove(i, 1);
            if (k == 2) return s.Insert(i, c.ToString());
            if (k == 3 && s[i + 1] != ' ' && s[i + 1] != c) return s.Substring(0, i) + s[i + 1] + c + s.Substring(i + 2);
        }
        return s;
    }

    static double Jaccard(string a, string b)
    {
        HashSet<string> x = Grams(a), y = Grams(b);
        int both = 0; foreach (string g in x) if (y.Contains(g)) both++;
        return both / (double)(x.Count + y.Count - both);
    }
    static HashSet<string> Grams(string s)
    {
        HashSet<string> h = new HashSet<string>(); s = " " + Normalizer.Clean(s).ToLowerInvariant() + " ";
        for (int i = 0; i + 2 <= s.Length; i++) h.Add(s.Substring(i, 2)); return h;
    }

    public static void Run(string[] args)
    {
        int n = args.Length > 1 ? int.Parse(args[1]) : 5000;
        rnd = new Random(args.Length > 2 ? int.Parse(args[2]) : 7);
        List<string[]> people = new List<string[]>();
        HashSet<string> seen = new HashSet<string>();
        while (people.Count < n) { string[] p = Person(); if (seen.Add(string.Join(" ", p))) people.Add(p); }

        List<object[]> left = new List<object[]>(); List<int> truth = new List<int>(); List<string> type = new List<string>();
        for (int i = 0; i < n; i++)
        {
            string[] p = people[i]; string s = string.Join(" ", p); int k = rnd.Next(100); int t = i;
            string y;
            if (k < 35) y = "تام";
            else if (k < 60) { s = Spelling(Spelling(s)); y = "كتابة"; }
            else if (k < 80) { s = Typo(s); y = "إملاء"; }
            else if (k < 88) { s = rnd.Next(2) == 0 ? p[0] + " " + p[1] + " " + p[3] : p[0] + " " + p[1] + " " + p[2]; y = "ناقص"; }
            else if (k < 92)      // اسم ثلاثي لشخص غير موجود في الجدول الثاني
            {
                string[] q; do q = Person(); while (seen.Contains(string.Join(" ", q)));
                s = q[0] + " " + q[1] + " " + q[2]; y = "غريب"; t = -1;
            }
            else
            {
                string[] q = (string[])p.Clone(); int w = rnd.Next(3); string old = q[w];
                while (q[w] == old) q[w] = w == 0 ? Pick(First) : Pick(Father);
                s = string.Join(" ", q); y = "دخيل"; t = seen.Contains(s) ? people.FindIndex(delegate(string[] z) { return string.Join(" ", z) == s; }) : -1;
            }
            left.Add(new object[] { s }); truth.Add(t); type.Add(y);
        }
        object[][] rr = new object[n][]; for (int i = 0; i < n; i++) rr[i] = new object[] { string.Join(" ", people[i]) };
        TableData L = Tests.Table("L", new string[] { "الاسم" }, left.ToArray()), R = Tests.Table("R", new string[] { "الاسم" }, rr);
        MergeOptions o = new MergeOptions(); if (args.Length > 3) o.AutoAccept = double.Parse(args[3], System.Globalization.CultureInfo.InvariantCulture); o.Keys.Add(new KeyPair(0, 0, KeyKind.Name));

        Stopwatch sw = Stopwatch.StartNew();
        MatchResult m = new Matcher(L, R, o, null).Run(CancellationToken.None, null);
        sw.Stop();

        Dictionary<string, int[]> by = new Dictionary<string, int[]>();
        int autoOk = 0, autoBad = 0, should = 0, found = 0; int shownBad = 0;
        foreach (RowMatch x in m.Matches)
            foreach (int row in x.Left.Rows)
            {
                int[] c; if (!by.TryGetValue(type[row], out c)) by[type[row]] = c = new int[5];
                c[0]++;
                int t = truth[row];
                bool right = x.Chosen != null && t >= 0 && x.Chosen.Right.Rows.Contains(t);
                if (t >= 0) should++;
                if (x.Accepted) { if (right) { autoOk++; found++; c[1]++; } else { autoBad++; c[2]++; if (shownBad++ < 6) Console.WriteLine("   خطأ مقبول: " + x.Left.Display + "  ←  " + x.Chosen.Right.Display + "  " + x.Chosen.Score.ToString("0.00")); } }
                else if (right) { found++; c[3]++; }
                else c[4]++;
            }
        Console.WriteLine("صفوف: {0}×{0}  الزمن: {1:0.0} ث", n, sw.Elapsed.TotalSeconds);
        Console.WriteLine("المقبول تلقائيًا: صحيح {0}، خاطئ {1}، الدقة {2:0.00}%", autoOk, autoBad, 100.0 * autoOk / Math.Max(1, autoOk + autoBad));
        Console.WriteLine("وُجدت المطابقة الصحيحة (مقبولة أو مقترحة أولى): {0:0.0}% من {1}", 100.0 * found / should, should);
        foreach (KeyValuePair<string, int[]> kv in by) Console.WriteLine("   {0,-8} عدد {1,5} | مقبول صحيح {2,5} | مقبول خاطئ {3,3} | للمراجعة صحيح {4,5} | غير ذلك {5,5}", kv.Key, kv.Value[0], kv.Value[1], kv.Value[2], kv.Value[3], kv.Value[4]);

        if (n <= 3000)   // خط أساس: Jaccard على ثنائيات الحروف بعتبة 0.8، أعلى مرشح
        {
            HashSet<string>[] g = new HashSet<string>[n]; for (int i = 0; i < n; i++) g[i] = Grams((string)rr[i][0]);
            int ok = 0, bad = 0;
            for (int i = 0; i < n; i++)
            {
                HashSet<string> a = Grams((string)left[i][0]); double top = 0; int at = -1;
                for (int j = 0; j < n; j++) { int both = 0; foreach (string z in a) if (g[j].Contains(z)) both++; double s = both / (double)(a.Count + g[j].Count - both); if (s > top) { top = s; at = j; } }
                if (top >= .8) { if (at == truth[i]) ok++; else bad++; }
            }
            Console.WriteLine("خط أساس Jaccard≥0.80 دون فهم للعربية: صحيح {0}، خاطئ {1}، الدقة {2:0.00}%، التغطية {3:0.0}%", ok, bad, 100.0 * ok / Math.Max(1, ok + bad), 100.0 * ok / should);
        }
    }
}
