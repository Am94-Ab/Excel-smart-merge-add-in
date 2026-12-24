using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using SmartMerge;

/// <summary>اختبارات مزايا النسخة 2.0.</summary>
static class Tests2
{
    static int _pass, _fail;
    static void Eq(object e, object a, string w) { if (Equals(e, a)) _pass++; else { _fail++; Console.WriteLine("  FAIL " + w + "  expected=[" + e + "] actual=[" + a + "]"); } }
    static void Ok(bool c, string w) { if (c) _pass++; else { _fail++; Console.WriteLine("  FAIL " + w); } }
    static object[] R(params object[] v) { return v; }
    static double D(int y, int m, int d) { return new DateTime(y, m, d).ToOADate(); }

    static TableData One(string head, params object[] v)
    {
        object[][] rows = new object[v.Length][];
        for (int i = 0; i < v.Length; i++) rows[i] = new object[] { v[i] };
        return Tests.Table("t", new string[] { head }, rows);
    }
    static MergeOptions Opt(params KeyPair[] keys) { MergeOptions o = new MergeOptions(); o.Keys.AddRange(keys); return o; }
    static MatchResult Run(TableData l, TableData r, MergeOptions o) { return new Matcher(l, r, o, null).Run(CancellationToken.None, null); }

    static void ValueTests()
    {
        foreach (object p in new object[] { "0770 123 4567", "+964 770 123 4567", "009647701234567", 7701234567.0, "٠٧٧٠١٢٣٤٥٦٧", "0770-1234567 / 0780 999 8888", "964 0770 1234567" })
            Eq("7701234567", Values.Phone(p), "phone " + p);
        double d = D(2001, 3, 5);
        foreach (object v in new object[] { d, d + .6, "5/3/2001", "05-03-2001", "2001-03-05", "٥/٣/٢٠٠١", "5.3.2001", "5 آذار 2001", "5 مارس 2001", "March 5, 2001", "5-Mar-01", "20010305" })
            Eq(d, Values.Date(v), "date " + v);
        Eq(D(2001, 3, 25), Values.Date("3/25/2001"), "month first only when it must be");
        Eq(D(1999, 10, 7), Values.Date("7 تشرين الأول 1999"), "tishreen 1"); Eq(D(1999, 11, 7), Values.Date("7 تشرين الثاني 1999"), "tishreen 2"); Eq(D(1999, 12, 7), Values.Date("7 كانون الأول 1999"), "kanun 1");
        foreach (object v in new object[] { "", null, "31/2/2001", "abc", "2001" }) Eq(null, Values.Date(v), "not a date " + v);
        object[] amounts = { "1,250.50", 1250.5, "1,250.50 د.ع", "١٬٢٥٠٫٥٠", "$1250.5", "1.250,50", "IQD 1 250.50" };
        foreach (object v in amounts) Eq(1250.5, Values.Amount(v), "amount " + v);
        Eq(-300.0, Values.Amount("(300)"), "negative"); Eq(null, Values.Amount("لا يوجد"), "no amount"); Eq(1250000.0, Values.Amount("1,250,000"), "thousands");
    }

    static void ToleranceTests()
    {
        TableData l = Tests.Table("L", new string[] { "مبلغ", "تاريخ" }, R(1000.0, D(2026, 1, 10)), R(500.0, D(2026, 1, 1)), R(70.0, D(2026, 2, 1)));
        TableData r = Tests.Table("R", new string[] { "مبلغ", "تاريخ" }, R("1,000.4", "12/1/2026"), R(500.0, "20/1/2026"), R(71.5, "1/2/2026"));
        KeyPair a = new KeyPair(0, 0, KeyKind.Amount) { Tolerance = 1 }, d = new KeyPair(1, 1, KeyKind.Date) { Tolerance = 3 };
        MatchResult m = Run(l, r, Opt(a, d));
        Ok(m.Matches[0].Accepted && m.Matches[0].Chosen.Right.Rows[0] == 0, "amount and date inside tolerance");
        Ok(!m.Matches[1].Accepted, "date outside tolerance"); Ok(!m.Matches[2].Accepted, "amount outside tolerance");
        m = Run(One("d", D(2026, 1, 10)), One("d", D(2026, 1, 10)), Opt(new KeyPair(0, 0, KeyKind.Date)));
        Ok(m.Matches[0].IsCertain, "zero tolerance is equality");
        m = Run(One("d", D(2026, 1, 10)), One("d", D(2026, 1, 11)), Opt(new KeyPair(0, 0, KeyKind.Date)));
        Ok(m.Matches[0].Chosen == null, "zero tolerance rejects the next day");
        m = Run(One("d", 9.9), One("d", 10.1), Opt(new KeyPair(0, 0, KeyKind.Amount) { Tolerance = .5 }));
        Ok(m.Matches[0].Chosen != null, "values on both sides of a slot edge still meet");
        MergeOptions off = Opt(new KeyPair(0, 0, KeyKind.Name)); off.Fuzzy = false;
        Ok(Run(One("n", "محمد خضير علي"), One("n", "محمد خظير علي"), off).Matches[0].Chosen == null, "fuzzy off means exact names only");
    }

    static void WeightAndOrderTests()
    {
        TableData l = Tests.Table("L", new string[] { "اسم", "قسم" }, R("محمد خضير الجبوري", "هندسة البرمجيات"));
        TableData r = Tests.Table("R", new string[] { "اسم", "قسم" }, R("محمد خظير الجبوري", "علوم الحاسوب"), R("زيد سالم", "x"));
        double even = Run(l, r, Opt(new KeyPair(0, 0, KeyKind.Name), new KeyPair(1, 1, KeyKind.Text))).Matches[0].Chosen == null ? 0 : 1;
        RowMatch heavy = Run(l, r, Opt(new KeyPair(0, 0, KeyKind.Name) { Weight = 5 }, new KeyPair(1, 1, KeyKind.Text) { Weight = .5 })).Matches[0];
        Eq(0.0, even, "equal weights: a different department blocks the match"); Ok(heavy.Chosen != null, "a heavy name column outweighs it");

        MergeOptions o = Opt(new KeyPair(0, 0, KeyKind.Name));
        TableData a = One("n", "الجبوري محمد علي"), b = One("n", "محمد علي الجبوري", "رنا فارس");
        Ok(!Run(a, b, o).Matches[0].Accepted, "order matters by default");
        o.AnyOrder = true; Ok(Run(a, b, o).Matches[0].Accepted, "family name first accepted when asked");

        o = Opt(new KeyPair(0, 0, KeyKind.Name)); a = One("n", "محمد خضير الجبوري"); b = One("n", "محمد خظير الجبوري");
        o.AutoAccept = 1; Ok(Run(a, b, o).Matches[0].State == MatchState.Review, "auto-accept threshold is honoured");
        o.MaxCandidates = 1; Eq(1, Run(One("n", "محمد خضير علي"), One("n", "محمد خظير علي", "محمد خذير علي"), o).Matches[0].Candidates.Count, "candidate limit is honoured");
    }

    static void WordTests()
    {
        string path = Path.Combine(Path.GetTempPath(), "sm-w-" + Guid.NewGuid().ToString("N"), "w.tsv");
        WordMap w = new WordMap(); w.Add("UoM", "جامعة الموصل"); w.Add("شركة", ""); w.Add(" المحدودة ", ""); w.Add("ج. الموصل", "جامعة الموصل"); w.Save(path);
        w = WordMap.Load(path); Eq(4, w.Entries.Count, "dictionary saved"); Directory.Delete(Path.GetDirectoryName(path), true);
        w.Prepare(true);
        Eq("جامعه الموصل", w.Apply("uom"), "synonym"); Eq("النور للتجاره", w.Apply("شركه النور للتجاره المحدوده"), "ignored words"); Eq("شركه", w.Apply("شركه"), "never erases the whole value");
        MergeOptions o = Opt(new KeyPair(0, 0, KeyKind.Text)); o.Words = w;
        MatchResult m = Run(One("c", "شركة النور للتجارة المحدودة", "ج. الموصل"), One("c", "النور للتجارة", "UoM"), o);
        Ok(m.Matches[0].IsCertain && m.Matches[1].IsCertain, "dictionary used in matching");
    }

    static void LatinTests()
    {
        string[] same =
        {
            "محمد علي الجبوري|Mohammed Ali Al-Jubouri", "أحمد حسين|Ahmed Hussein", "أحمد حسين|Ahmad Husain", "عبد الله حسن محمود|Abdullah Hassan Mahmood", "عبد الرحمن قاسم|Abdul Rahman Qasim",
            "عبد الرحمن قاسم|Abdulrahman Kassem", "نور الدين صالح|Nour Aldeen Salih", "فاطمة خالد يوسف|Fatimah Khaled Yousef", "زينب سعد|Zainab Saad", "مصطفى إبراهيم|Mostafa Ibraheem", "عمر فاروق الدليمي|Omar Farooq Al Dulaimi",
            "صلاح الدين يونس|Salahuddin Younis", "علي عبد الحسين كاظم|Ali Abdul Hussein Kadhim", "هدى رعد سالم الزبيدي|Huda Raad Salem Al-Zubaidi", "محمد بن سلمان|Mohammed bin Salman"
        };
        foreach (string s in same)
        {
            string[] p = s.Split('|');
            RowMatch m = Run(One("الاسم", p[0]), One("name", p[1], "Sinan Waad"), Opt(new KeyPair(0, 0, KeyKind.Name))).Matches[0];
            Ok(m.Accepted && m.State == MatchState.Confident, "cross script: " + s + " -> " + m.State + " " + (m.Chosen == null ? 0 : m.Chosen.Score));
        }
        string[] notAuto = { "حسن علي كاظم|Hussein Ali Kadhim", "حسين علي كاظم|Hassan Ali Kadhim", "عمار سعد|Omar Saad", "عمر سعد|Amer Saad", "سالم خالد نصر|Saleem Khalid Nasr", "أحمد علي حسن|Mohammed Ali Hassan" };
        foreach (string s in notAuto)
        {
            string[] p = s.Split('|');
            RowMatch m = Run(One("الاسم", p[0]), One("name", p[1], "Sinan Waad"), Opt(new KeyPair(0, 0, KeyKind.Name))).Matches[0];
            Ok(!m.Accepted, "cross script must not auto-accept: " + s + " -> " + m.State + " " + (m.Chosen == null ? 0 : m.Chosen.Score));
        }
        RowMatch g = Run(One("الاسم", "قتيبة وعد الطحان"), One("name", "Qutaiba Waad Al-Tahan", "Sinan Zaid"), Opt(new KeyPair(0, 0, KeyKind.Name))).Matches[0];
        Ok(!g.Accepted && g.Chosen != null, "unknown names are suggested, never auto-accepted: " + g.State + " " + (g.Chosen == null ? 0 : g.Chosen.Score));
        MergeOptions o = Opt(new KeyPair(0, 0, KeyKind.Name)); o.CrossScript = false;
        Ok(Run(One("الاسم", "محمد علي"), One("name", "Mohammed Ali"), o).Matches[0].Chosen == null, "switch off");
        KeyPair k = Advisor.Suggest(Tests.Table("A", new string[] { "ت", "الاسم" }, R(1.0, "محمد علي حسن"), R(2.0, "زينب سعد خالد")), Tests.Table("B", new string[] { "id", "Student name" }, R("X1", "Zainab Saad Khalid"), R("X2", "Mohammed Ali Hassan")));
        Ok(k != null && k.Left == 1 && k.Right == 1 && k.Kind == KeyKind.Name, "suggests Arabic name = English name columns");
    }

    static void DedupTests()
    {
        TableData t = Tests.Table("T", new string[] { "الاسم", "هاتف", "مدينة" },
            R("أحمد علي حسن", "0770", null), R("سعد عمر خالد", null, "الموصل"), R("احمد على حسن", null, "بغداد"), R("محمد خضير الجبوري", "1", null), R("محمد خظير الجبوري", null, "أربيل"), R(null, "9", "x"), R("رنا فارس زيد", null, null), R("رنا فارس زيد العاني", null, null));
        MergeOptions o = Opt(new KeyPair(0, 0, KeyKind.Name));
        MatchResult m = Run(t, t, o);
        Ok(m.Self, "self mode");
        int exact = 0, near = 0, review = 0; foreach (RowMatch x in m.Matches) { if (x.State == MatchState.Exact) exact++; if (x.State == MatchState.Confident) near++; if (x.State == MatchState.Review) review++; }
        Eq("1/1/1", exact + "/" + near + "/" + review, "one exact repeat, one typo pair, one to review");
        DedupBuilder b = new DedupBuilder(t, m);
        Eq(8L, b.CountRows(DedupMode.AllRows), "all rows"); Eq(4L, b.CountRows(DedupMode.OnlyRepeated), "repeated rows"); Eq(6L, b.CountRows(DedupMode.Unique), "unique rows");
        OutputTable u = b.Build(DedupMode.Unique, true);
        Eq("أحمد علي حسن|0770|بغداد|2", u.Cells[0, 0] + "|" + u.Cells[0, 1] + "|" + u.Cells[0, 2] + "|" + u.Cells[0, 3], "blanks completed from the copy");
        OutputTable all = b.Build(DedupMode.AllRows, false);
        Eq("1/1", all.Cells[0, 3] + "/" + all.Cells[2, 3], "same group number"); Eq(null, all.Cells[1, 3], "no number for single rows"); Eq("رقم المجموعة", all.Headers[3], "header");
        OutputTable only = b.Build(DedupMode.OnlyRepeated, false); Eq("احمد على حسن", only.Cells[1, 0], "copies sit together");
        foreach (RowMatch x in m.Matches) if (x.State == MatchState.Exact) x.Accepted = false;
        Eq(7L, b.CountRows(DedupMode.Unique), "two people with one name can be kept apart");
        foreach (RowMatch x in m.Matches) if (x.State == MatchState.Review) x.Accepted = true;
        Eq(6L, b.CountRows(DedupMode.Unique), "accepting a pair joins it");
        Ok(Advisor.Diagnose(t, t, o, m, JoinKind.LeftOuter, DuplicatePolicy.AllRows)[0].Warning, "diagnosis");
    }

    static void DelimitedTests()
    {
        string csv = "الاسم,الرمز,المبلغ\r\n\"الجبوري, محمد\",00123,1250.5\r\n\"قال \"\"نعم\"\"\",\"45\",-3\r\n\r\nسطر,,\n";
        object[,] a = Delimited.Parse(csv);
        Eq("4x3", a.GetLength(0) + "x" + a.GetLength(1), "size"); Eq(1, a.GetLowerBound(0), "starts at 1 like Excel");
        Eq("الجبوري, محمد", a[2, 1], "quoted comma"); Eq("00123", a[2, 2], "leading zeros"); Eq(1250.5, a[2, 3], "number"); Eq("قال \"نعم\"", a[3, 1], "escaped quote"); Eq("45", a[3, 2], "quoted number stays text"); Eq(null, a[4, 2], "empty cell");
        Eq("ب", Delimited.Parse("a;b\nا;ب\n")[2, 2], "semicolon"); Eq("y", Delimited.Parse("a\tb\nx, z\ty")[2, 2], "tab"); Eq("x, z", Delimited.Parse("a\tb\nx, z\ty")[2, 1], "comma inside a tab file");
        Eq(null, Delimited.Parse(""), "empty text"); Eq("سطر\nثان", Delimited.Parse("a,b\n\"سطر\nثان\",1")[2, 1], "line break in a cell");
        string ar = "الاسم,محمد";
        Eq(ar, Delimited.Decode(Encoding.UTF8.GetBytes(ar)), "utf-8 without BOM"); Eq(ar, Delimited.Decode(new UTF8Encoding(true).GetPreamble().Length == 3 ? Join(new byte[] { 0xEF, 0xBB, 0xBF }, Encoding.UTF8.GetBytes(ar)) : null), "utf-8 with BOM");
        Eq(ar, Delimited.Decode(Join(new byte[] { 0xFF, 0xFE }, Encoding.Unicode.GetBytes(ar))), "utf-16"); Eq(ar, Delimited.Decode(Encoding.GetEncoding(1256).GetBytes(ar)), "windows-1256");
    }
    static byte[] Join(byte[] a, byte[] b) { byte[] c = new byte[a.Length + b.Length]; a.CopyTo(c, 0); b.CopyTo(c, a.Length); return c; }

    static void ManyFieldTests()
    {
        TableData l = Tests.Table("L", new string[] { "الاسم", "هاتف", "رقم" },
            R("محمد خضير الجبوري", "0770 111 1111", "S1"), R("سعد عمر خالد", null, "S2"), R("زينب وليد ناصر", "07703333333", null), R("هدى رعد سالم", "07704444444", "S9"), R("كرار حيدر عادل", null, null));
        TableData r = Tests.Table("R", new string[] { "الاسم الكامل", "الموبايل", "الرقم" },
            R("محمد خظير الجبوري", "+9647701111111", "X1"), R("سعد عمر", null, "s2"), R("ليث فارس نصر", "07703333333", null), R("هدى رعد سالم", null, "S7"), R("كرار حيدر عادل", "0780", "S5"));
        KeyPair n = new KeyPair(0, 0, KeyKind.Name), p = new KeyPair(1, 1, KeyKind.Phone), c = new KeyPair(2, 2, KeyKind.Code);
        MergeOptions all = Opt(n, p, c), any = Opt(n, p, c); any.AnyKey = true;
        MatchResult every = Run(l, r, all); string who = ""; foreach (RowMatch x in every.Matches) if (x.Accepted) who += x.Left.Rows[0]; Eq("1", who, "all fields together: only the row that agrees on every field");
        Matcher mt = new Matcher(l, r, any, null); MatchResult m = mt.Run(CancellationToken.None, null);
        Ok(m.Matches[0].Chosen != null && m.Matches[0].Chosen.Right.Rows[0] == 0 && m.Matches[0].State == MatchState.Review, "phone agrees, code differs: goes to review");
        Ok(mt.Explain(m.Matches[0]).Contains("متفق: هاتف") && mt.Explain(m.Matches[0]).Contains("مختلف: رقم"), "says which field agrees: " + mt.Explain(m.Matches[0]));
        Ok(m.Matches[1].Accepted && m.Matches[1].Chosen.Right.Rows[0] == 1, "code is enough when the phone is missing " + m.Matches[1].State);
        Ok(!m.Matches[2].Accepted && m.Matches[2].State == MatchState.Review, "same phone, different person: review");
        Ok(m.Matches[4].Accepted && m.Matches[4].Chosen.Right.Rows[0] == 4, "name is enough when the rest is missing");
        any = Opt(new KeyPair(0, 0, KeyKind.Name), new KeyPair(1, 1, KeyKind.Phone)); any.AnyKey = true;
        m = Run(l, r, any); Ok(m.Matches[0].Accepted, "typo in the name, same phone: accepted"); Ok(m.Matches[3].Accepted, "empty phone on one side is ignored");
        MergeOptions codes = Opt(new KeyPair(1, 1, KeyKind.Phone), new KeyPair(2, 2, KeyKind.Code)); codes.AnyKey = true; codes.Fuzzy = false;
        Ok(Run(l, r, codes).Matches[1].Accepted, "works with codes only");
        TableData twice = Tests.Table("L", new string[] { "الاسم", "هاتف" }, R("محمد خضير", "07701111111"), R("محمد خظير", "07701111111")), one = Tests.Table("R", new string[] { "الاسم", "هاتف" }, R("محمد خضير", "07701111111"), R("x y", "1"));
        m = Run(twice, one, any); Ok(m.Matches[0].Accepted && m.Matches[1].Chosen != null, "several rows may share one record by phone");
        any.Fuzzy = true; m = Run(l, l, any); Ok(m.Self, "any-field works for duplicates too");

        // خمسة حقول معًا
        TableData f = Tests.Table("F", new string[] { "a", "b", "c", "d", "e" }, R("علي حسن", "X-1", "0770 1234567", "1/2/2001", 100.0)), g = Tests.Table("G", new string[] { "a", "b", "c", "d", "e" }, R("على حسن", "x-1", "7701234567", D(2001, 2, 1), "100.4"), R("علي حسن", "x-1", "7701234567", D(2001, 2, 1), 300.0));
        MergeOptions five = Opt(new KeyPair(0, 0, KeyKind.Name), new KeyPair(1, 1, KeyKind.Code), new KeyPair(2, 2, KeyKind.Phone), new KeyPair(3, 3, KeyKind.Date), new KeyPair(4, 4, KeyKind.Amount) { Tolerance = 1 });
        m = Run(f, g, five); Ok(m.Matches[0].Accepted && m.Matches[0].Chosen.Right.Rows[0] == 0 && m.Matches[0].Chosen.Right.Rows.Count == 1, "five fields together");

        // حقل مركب
        TableData split = Tests.Table("S", new string[] { "الاسم", "الأب", "اللقب", "درجة" }, R("أحمد", "علي ", "الجبوري", 70.0), R("سعد", null, "الطائي", 60.0)), full = Tests.Table("U", new string[] { "الاسم الكامل", "قسم" }, R("احمد على الجبورى", "برمجيات"), R("سعد الطائي", "شبكات"), R("رنا زيد", "ذكاء"));
        int v = split.Combine(new int[] { 0, 1, 2 });
        Eq(4, v, "combined column number"); Eq("الاسم + الأب + اللقب", split.HeaderOf(v), "combined header"); Eq("سعد الطائي", split[1, v], "empty parts skipped"); Eq(v, split.Combine(new int[] { 0, 1, 2 }), "not added twice"); Eq(KeyKind.Name, Advisor.GuessKind(split, v), "kind of a combined column");
        MergeOptions o = Opt(new KeyPair(v, 0, KeyKind.Name)); m = Run(split, full, o); Ok(m.Matches[0].IsCertain && m.Matches[1].IsCertain, "split name matches a full-name column");
        OutputTable t = new JoinBuilder(split, full, m, o).Build(JoinKind.LeftOuter, DuplicatePolicy.AllRows, new int[] { 1 }, false); Eq("الاسم|الأب|اللقب|درجة|قسم", string.Join("|", t.Headers), "combined column never appears in the result");
        MergeOptions back = Opt(new KeyPair(0, v, KeyKind.Name)); m = Run(full, split, back); t = new JoinBuilder(full, split, m, back).Build(JoinKind.FullOuter, DuplicatePolicy.AllRows, new int[] { 3 }, false);
        Eq("الاسم الكامل|قسم|الاسم|الأب|اللقب|درجة", string.Join("|", t.Headers), "key parts shown for rows that exist only in the second table");
        string saved = Recipe.NameOf(split, v); Eq(v, Recipe.ColumnOf(split, saved), "combined field saved by name"); Eq(-1, Recipe.ColumnOf(full, saved), "missing part detected");
        Advisor.Diagnose(split, full, o, Run(split, full, o), JoinKind.LeftOuter, DuplicatePolicy.AllRows);
    }

    // حالة المستخدم: جدول رباعي الأسماء مقابل نسخة ثلاثية منه بترتيب معكوس
    static void ShortNamesTest()
    {
        string[] full = { "احمد محمد علي الجبوري", "فاطمه جاسم خليل العبيدي", "عبدالله حسن محمود الطائي", "مصطفى  خالد يونس الحيالي ", "زينب سعد إبراهيم النعيمى", "علي خظير عباس الدليمي", "عبد الرحمان قاسم فتحي الراوي", "محمدعلي حسين طارق الشمري",
            "نورالدين صالح هاشم الحمداني", "مريم وليد ناصر", "حسين كاظم جواد الربيعي", "سارة عمر فاروق البدراني", "محمد علي حسن السعدي", "هدى رعد سالم الزبيدي", "يوسف ابراهيم موسي الحديدي", "رنا فارص زيد العاني", "محمود ثامر غانم اللهيبي", "دعاء بشار نزار الخفاجي", "كرار حيدر عادل الموسوي", "بلال أنور عدنان التميمي", "آية منير عماد السبعاوي" };
        string[] brief = { "آية منير عماد", "بلال أنور عدنان", "كرار حيدر عادل", "دعاء بشار نزار", "محمود ثامر غانم", "رنا فارص زيد", "يوسف إبراهيم موسى", "هدى رعد سالم", "محمد علي حسن", "سارة عمر فاروق", "حسين كاظم جواد", "مريم وليد ناصر", "نورالدين صالح هاشم",
            "محمدعلي حسين طارق", "عبد الرحمان قاسم فتحي", "علي خظير عباس", "زينب سعد إبراهيم", "مصطفى خالد يونس", "عبدالله حسن محمود", "فاطمه جاسم خليل", "احمد محمد علي" };
        MatchResult m = Run(One("الاسم", full), One("الاسم", brief), Opt(new KeyPair(0, 0, KeyKind.Name)));
        int merged = 0; foreach (RowMatch x in m.Matches) if (x.Accepted && brief[x.Chosen.Right.Rows[0]].Split(' ')[0] == x.Left.Display.Split(' ')[0]) merged++;
        Eq(21, merged, "every short name merges with its full name");
        object[][] a = new object[full.Length][], b = new object[brief.Length][];
        for (int i = 0; i < full.Length; i++) { a[i] = R((double)(i + 1), full[i], 50.0 + i); b[i] = R((double)(i + 1), brief[i], 50.0 + full.Length - 1 - i); }
        KeyPair k = Advisor.Suggest(Tests.Table("A", new string[] { "ت", "الاسم", "الدرجة" }, a), Tests.Table("B", new string[] { "ت", "الاسم", "الدرجة المعدلة" }, b));
        Eq("1/1/Name", k.Left + "/" + k.Right + "/" + k.Kind, "names suggested, not the equal grades");
        k = Advisor.Suggest(Tests.Table("A", new string[] { "رقم", "x" }, R(12.0, "p"), R(15.0, "q")), Tests.Table("B", new string[] { "الرقم", "y" }, R(15.0, "m"), R(12.0, "n")));
        Eq("0/0/Code", k.Left + "/" + k.Right + "/" + k.Kind, "small numbers under an id header are still a key");
        Ok(!Run(One("n", "محمد علي حسن"), One("n", "محمد علي حسن الجبوري", "محمد علي حسن الطائي"), Opt(new KeyPair(0, 0, KeyKind.Name))).Matches[0].Accepted, "short name with two possible owners still asks");
        MatchResult two = Run(One("n", "محمد علي حسن الجبوري", "محمد علي حسن الطائي"), One("n", "محمد علي حسن"), Opt(new KeyPair(0, 0, KeyKind.Name)));
        Ok(!two.Matches[0].Accepted && !two.Matches[1].Accepted && two.Matches[0].IsOpen, "two people claiming one short name still ask");
        TableData fam = One("n", "محمد علي حسن الجبوري", "محمد علي حسن", "محمد علي حسن الطائي");
        Eq(3L, new DedupBuilder(fam, Run(fam, fam, Opt(new KeyPair(0, 0, KeyKind.Name)))).CountRows(DedupMode.Unique), "a short name never glues two families together in duplicate search");
        Ok(!Run(One("n", "محمد علي حسن الجبوري"), One("n", "محمد علي حسين"), Opt(new KeyPair(0, 0, KeyKind.Name))).Matches[0].Accepted, "different name still asks");
        Ok(!Run(One("الاسم", "قتيبة وعد الطحان"), One("name", "Qutaiba Waad Al-Tahan", "Sinan Zaid"), Opt(new KeyPair(0, 0, KeyKind.Name))).Matches[0].Accepted, "guessed transliteration still asks");
    }

    static void NextFieldTest()
    {
        TableData l = Tests.Table("L", new string[] { "ت", "الاسم", "الهاتف" }, R(1.0, "احمد علي حسن", "0770-000-0001"), R(2.0, "سعد عمر خالد", null), R(3.0, "هدى رعد سالم", null), R(4.0, "رنا فارص زيد", "07700000004"));
        TableData r = Tests.Table("R", new string[] { "الموبايل", "اسم الطالب" }, R("07700000001", "أحمد علي حسن"), R("07700000002", "سعد عمر خالد"), R("07700000003", "هدى رعد سالم"), R("07700000004", "رنا فارس زيد"));
        KeyPair a = Advisor.Suggest(l, r); Eq("1/1/Name", a.Left + "/" + a.Right + "/" + a.Kind, "full column preferred over a half-empty one");
        KeyPair b = Advisor.Suggest(l, r, new List<KeyPair> { a }); Eq("2/0/Phone", b.Left + "/" + b.Right + "/" + b.Kind, "next field suggested");
        Eq(null, Advisor.Suggest(l, r, new List<KeyPair> { a, b }), "nothing left to suggest");
    }

    static void KindTests()
    {
        TableData t = Tests.Table("t", new string[] { "تاريخ الميلاد", "الهاتف", "المبلغ", "الرقم", "تاريخ" }, R("5/3/2001", "0770 123 4567", 1500.0, 2001.0, D(2020, 1, 1)), R("7-8-1999", "+9647809998888", 200.0, 2002.0, D(2021, 1, 1)));
        t.Formats[4] = "dd/mm/yyyy";
        Eq("Date Phone Amount Code Date", Advisor.GuessKind(t, 0) + " " + Advisor.GuessKind(t, 1) + " " + Advisor.GuessKind(t, 2) + " " + Advisor.GuessKind(t, 3) + " " + Advisor.GuessKind(t, 4), "column kinds detected");
    }

    public static int Run()
    {
        ValueTests(); ToleranceTests(); WeightAndOrderTests(); WordTests(); LatinTests(); DedupTests(); DelimitedTests(); KindTests(); ShortNamesTest(); NextFieldTest(); ManyFieldTests();
        Console.WriteLine("v2: passed " + _pass + ", failed " + _fail);
        return _fail;
    }
}
