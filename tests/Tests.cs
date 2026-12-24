using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using SmartMerge;

static class Tests
{
    static int _pass, _fail;

    static void Check(bool ok, string what)
    {
        if (ok) _pass++; else { _fail++; Console.WriteLine("  FAIL: " + what); }
    }
    static void Eq(object expected, object actual, string what) { Check(Equals(expected, actual), what + "  expected=[" + expected + "] actual=[" + actual + "]"); }

    // مصفوفة تبدأ من 1 كما يعيدها Excel
    public static TableData Table(string name, string[] headers, params object[][] rows)
    {
        object[,] a = (object[,])Array.CreateInstance(typeof(object), new int[] { rows.Length + 1, headers.Length }, new int[] { 1, 1 });
        for (int c = 0; c < headers.Length; c++) a[1, c + 1] = headers[c];
        for (int r = 0; r < rows.Length; r++) for (int c = 0; c < headers.Length; c++) a[r + 2, c + 1] = rows[r][c];
        return new TableData(name, headers, a, 1, rows.Length);
    }
    static object[] R(params object[] v) { return v; }

    static TableData Names(params string[] names)
    {
        object[][] rows = new object[names.Length][];
        for (int i = 0; i < names.Length; i++) rows[i] = new object[] { names[i], (double)(i + 1) };
        return Table("t", new string[] { "الاسم", "رقم" }, rows);
    }
    static MergeOptions NameOpt() { MergeOptions o = new MergeOptions(); o.Keys.Add(new KeyPair(0, 0, KeyKind.Name)); return o; }
    static MatchResult Run(TableData l, TableData r, MergeOptions o) { return new Matcher(l, r, o, null).Run(CancellationToken.None, null); }
    static RowMatch One(string a, params string[] b) { return Run(Names(a), Names(b), NameOpt()).Matches[0]; }

    static void Same(string a, string b)
    {
        RowMatch m = One(a, b, "سنان وعد قتيبة");
        Check(m.IsCertain, "same person: " + a + " = " + b + " (got " + m.State + " " + (m.Chosen == null ? 0 : m.Chosen.Score) + ")");
    }
    static void Auto(string a, string b)
    {
        RowMatch m = One(a, b, "سنان وعد قتيبة");
        Check(m.State == MatchState.Confident && m.Accepted, "auto-accept typo: " + a + " ~ " + b + " (got " + m.State + " " + (m.Chosen == null ? 0 : m.Chosen.Score) + ")");
    }
    static void NotAuto(string a, string b)
    {
        RowMatch m = One(a, b, "سنان وعد قتيبة");
        Check(!m.Accepted, "must NOT auto-accept: " + a + " / " + b + " (got " + m.State + " " + (m.Chosen == null ? 0 : m.Chosen.Score) + ")");
    }
    static void Suggested(string a, string b)
    {
        RowMatch m = One(a, b, "سنان وعد قتيبة");
        Check(m.State == MatchState.Review && !m.Accepted && m.Chosen.Right.Display == b, "review: " + a + " ? " + b + " (got " + m.State + " " + (m.Chosen == null ? 0 : m.Chosen.Score) + ")");
    }

    static void NormalizerTests()
    {
        Eq("احمد", Normalizer.Unify("أحْمَـــد", true, false), "hamza, tashkeel, tatweel");
        Eq("فاطمه موسي", Normalizer.Unify("  فاطمة\u00A0 موسى\u200F ", true, false), "ta marbuta, alef maqsura, nbsp, RLM");
        Eq("علي", Normalizer.Unify("علی", true, false), "persian yeh");
        Eq("2024", Normalizer.Unify("٢٠٢٤", true, false), "arabic digits");
        Eq("فايز مويد", Normalizer.Unify("فائز مؤيد", true, false), "hamza on seat");
        Eq("الله", Normalizer.Unify("\uFDF2", true, false), "ligature");
        Eq("أحمد", Normalizer.Unify("أحمد", false, false), "option off keeps letters");
        Eq("123", Normalizer.CellText(123.0), "number to text");
        Eq("0.1", Normalizer.CellText(0.1), "decimal");
        Eq("123", Normalizer.Code("00123", true), "leading zeros");
        Eq("0", Normalizer.Code("000", true), "all zeros");
        Eq("ab-12", Normalizer.Code(" AB-1 2", true), "code");
        Eq("عبدالله|نورالدين", string.Join("|", Normalizer.NameTokens(Normalizer.Unify("د. عبد الله بن نور الدين", true, false))), "compound tokens");
        Eq("ابوبكر|علي", string.Join("|", Normalizer.NameTokens("ابي بكر علي")), "abi=abu");
        Eq("عبد", string.Join("|", Normalizer.NameTokens("عبد")), "lonely abd");
        Eq("", Normalizer.Unify("", true, false), "empty");
        Eq("الياس", Normalizer.StripAl("الياس"), "Elias is not definite");
    }

    static void NameTests()
    {
        Same("أحمد محمد علي", "احمد محمد على");
        Same("عبد الله حسن", "عبدالله حسن");
        Same("محمد بن علي الجبوري", "محمد علي الجبورى");
        Same("د. سعاد خليل ابراهيم", "سعاد خليل إبراهيم");
        Same("نور الدين محمود", "نورالدين محمود");
        Same("فاطمة  جاسم", "فاطمه جاسم ");
        Same("عبد الرحمن أبو بكر", "عبدالرحمن ابوبكر");

        Auto("محمد خضير الجبوري", "محمد خظير الجبوري");
        Auto("عبد الرحمن قاسم حسن", "عبد الرحمان قاسم حسن");
        Auto("محمدعلي حسن الطائي", "محمد علي حسن الطائي");
        Auto("مصطفى احمد يونس", "مصطفي احمد يونص");
        Auto("محمد علي الجبوري", "محمد علي جبوري");

        NotAuto("محمد علي حسن", "احمد علي حسن");        // أخوان
        NotAuto("محمد علي حسن", "محمد علي حسين");
        NotAuto("محمد علي حسن", "محمد حسن علي");        // ترتيب مختلف
        NotAuto("عبد الرحمن خالد سعد", "عبد الرحيم خالد سعد");
        NotAuto("زينب سعد محمود", "زينب سعيد محمود");
        NotAuto("محمد", "محمد علي حسن");
        NotAuto("علي عمر سالم", "علي عمار سالم");

        Auto("محمد علي حسن", "محمد علي حسن الجبوري");        // ثلاثي مقابل رباعي، ولا منافس
        Suggested("محمد علي", "محمد علي حسن الجبوري");        // ثنائي مقابل رباعي: دليل ضعيف
        Suggested("محمد علي حسن", "محمد علي حسين");

        RowMatch two = One("محمد خضير علي", "محمد خظير علي", "محمد خذير علي");
        Check(two.State == MatchState.Review && two.Candidates.Count == 2, "two close candidates go to review");

        MatchResult t = Run(Names("محمد خضير علي", "محمد خظير علي"), Names("محمد خضير علي"), NameOpt());
        Check(t.Matches[1].State == MatchState.Review, "record already matched exactly is not auto-taken by another name");

        MatchResult c = Run(Names("محمد خضير علي", "محمد خذير علي"), Names("محمد خظير علي"), NameOpt());
        Check(!c.Matches[0].Accepted && !c.Matches[1].Accepted, "two names claiming one record go to review");
        Matcher mx = new Matcher(Names("محمد خضير الجبوري"), Names("محمد خظير الجبوري"), NameOpt(), null);
        RowMatch why = mx.Run(CancellationToken.None, null).Matches[0];
        Check(mx.Explain(why).StartsWith("إملاء: خضير"), "reason in Arabic: " + mx.Explain(why));
        Lang.Arabic = false;
        Check(mx.Explain(why).StartsWith("Spelling: خضير"), "same reason in English after switching: " + mx.Explain(why));
        Lang.Arabic = true;
    }

    static void TextAndCodeTests()
    {
        MergeOptions o = new MergeOptions(); o.Keys.Add(new KeyPair(0, 0, KeyKind.Text));
        Func<string, string, RowMatch> go = delegate(string a, string b) { return Run(Names(a), Names(b, "Zed Oil", "Blue Sky"), o).Matches[0]; };
        Check(go("Sayers, John", "John Sayers").Chosen != null, "word order ignored for text");
        Check(!go("First National Bank", "First Republic Bank").Accepted, "different key word is not accepted");
        Check(!go("شارع 12", "شارع 13").Accepted, "different numbers never accepted");
        Check(go("Micro soft", "Microsoft").Accepted, "missing space");
        Check(go("ACME", "acme").IsCertain, "case");

        MergeOptions k = new MergeOptions(); k.Keys.Add(new KeyPair(0, 0, KeyKind.Code));
        MatchResult m = Run(Table("a", new string[] { "id" }, R(123.0), R("0045"), R("x-1")), Table("b", new string[] { "id" }, R(" 123"), R(45.0), R("X-2")), k);
        Check(m.Matches[0].IsCertain && m.Matches[1].IsCertain, "number vs text ids");
        Check(m.Matches[2].State == MatchState.None, "codes are never fuzzy");

        // اسم + تاريخ ميلاد: التاريخ يجب أن يتساوى
        MergeOptions two = new MergeOptions(); two.Keys.Add(new KeyPair(0, 0, KeyKind.Name)); two.Keys.Add(new KeyPair(1, 1, KeyKind.Code));
        MatchResult x = Run(Table("a", new string[] { "n", "d" }, R("محمد خضير علي", 1990.0)),
                            Table("b", new string[] { "n", "d" }, R("محمد خظير علي", 1985.0), R("محمد خظير علي", 1990.0)), two);
        Check(x.Matches[0].Accepted && x.Matches[0].Chosen.Right.Rows[0] == 1, "second key column must be equal");
    }

    static void JoinTests()
    {
        TableData l = Table("L", new string[] { "الاسم", "عمر" }, R("علي حسن", 20.0), R("سعد عمر", 30.0), R(null, 40.0), R("علي حسن", 50.0));
        TableData r = Table("R", new string[] { "الاسم", "راتب" }, R("على حسن", 1.0), R("علي حسن", 2.0), R("هدى وليد", 3.0), R(null, 4.0));
        MergeOptions o = NameOpt();
        MatchResult m = Run(l, r, o);
        Eq(1, m.BlankLeft.Count, "blank left"); Eq(1, m.BlankRight.Count, "blank right");
        JoinBuilder j = new JoinBuilder(l, r, m, o);
        int[] all = { 0, 1 };
        long[,] want = { { 6, 4, 8, 6, 2, 2 }, { 4, 2, 6, 4, 2, 2 } };
        for (int d = 0; d < 2; d++)
            for (int k = 0; k < 6; k++)
            {
                Eq(want[d, k], j.CountRows((JoinKind)k, (DuplicatePolicy)d), "count " + (JoinKind)k + "/" + (DuplicatePolicy)d);
                Eq((int)want[d, k], j.Build((JoinKind)k, (DuplicatePolicy)d, all, true).RowCount, "build " + (JoinKind)k + "/" + (DuplicatePolicy)d);
            }
        OutputTable t = j.Build(JoinKind.LeftOuter, DuplicatePolicy.AllRows, new int[] { 0, 1 }, true);
        Eq("الاسم|عمر|الاسم (R)|راتب|حالة المطابقة|درجة التطابق", string.Join("|", t.Headers), "headers never collide");
        Eq(20.0, t.Cells[0, 1], "left value"); Eq(1.0, t.Cells[0, 3], "right value"); Eq(2.0, t.Cells[1, 3], "right dup value");
        Eq(null, t.Cells[2, 3], "unmatched is empty"); Eq("بلا مطابقة", t.Cells[2, 4], "status");
        OutputTable f = j.Build(JoinKind.RightAnti, DuplicatePolicy.AllRows, new int[] { 1 }, true);
        Eq("الاسم|راتب", string.Join("|", f.Headers), "right anti keeps key"); Eq("هدى وليد", f.Cells[0, 0], "right only row");
        List<Finding> d2 = Advisor.Diagnose(l, r, o, m, JoinKind.LeftOuter, DuplicatePolicy.AllRows);
        Check(d2.Count >= 3 && d2[0].Warning && d2[0].Text.Contains("مكررة"), "diagnosis warns about duplicates first");
    }

    static void AdvisorTests()
    {
        TableData l = Table("L", new string[] { "ت", "اسم الطالب", "المعدل" }, R(1.0, "أحمد علي حسن", 70.5), R(2.0, "سعد محمود خالد", 81.0), R(3.0, "هدى وليد عمر", 66.0));
        TableData r = Table("R", new string[] { "ت", "القسم", "الاسم الكامل" }, R(1.0, "برمجيات", "سعد محمود خالد"), R(2.0, "حاسوب", "احمد علي حسن"), R(3.0, "برمجيات", "رنا فارس زيد"));
        KeyPair k = Advisor.Suggest(l, r);
        Check(k != null && k.Left == 1 && k.Right == 2 && k.Kind == KeyKind.Name, "suggests the name columns, not the serial number");
        TableData a = Table("A", new string[] { "رقم الموظف", "x" }, R("E100", "a"), R("E200", "b"), R("E300", "c"));
        TableData b = Table("B", new string[] { "الرقم", "y" }, R("e200", "q"), R("e300", "w"), R("e100", "z"));
        k = Advisor.Suggest(a, b);
        Check(k != null && k.Left == 0 && k.Right == 0 && k.Kind == KeyKind.Code, "suggests code columns");
        Check(Advisor.Suggest(Table("A", new string[] { "a" }, R("p"), R("q")), Table("B", new string[] { "b" }, R("m"), R("n"))) == null, "no false suggestion");
    }

    static void MemoryTests()
    {
        string path = Path.Combine(Path.GetTempPath(), "sm-test-" + Guid.NewGuid().ToString("N"), "d.tsv");
        DecisionStore s = new DecisionStore(path, "الاسم=الاسم");
        TableData l = Names("محمد علي حسن الطائي", "رنا سعد خالد"), r = Names("محمد علي حسين الطائي", "رنا سعد خالد العبيدي");
        MatchResult m = new Matcher(l, r, NameOpt(), s).Run(CancellationToken.None, null);
        s.Set(m.Matches[0].Left.Memory, m.Matches[0].Chosen.Right.Memory);
        s.Set(m.Matches[1].Left.Memory, "");
        s.Save();
        m = new Matcher(l, r, NameOpt(), new DecisionStore(path, "الاسم=الاسم")).Run(CancellationToken.None, null);
        Check(m.Matches[0].Accepted && m.Matches[0].FromMemory, "accepted decision recalled");
        Check(!m.Matches[1].Accepted && m.Matches[1].FromMemory, "rejected decision recalled");
        m = new Matcher(l, r, NameOpt(), new DecisionStore(path, "آخر")).Run(CancellationToken.None, null);
        Check(!m.Matches[0].Accepted, "other scope not affected");
        DecisionStore z = new DecisionStore(path, "الاسم=الاسم"); Eq(2, z.CountInScope, "count"); z.ClearScope(); z.Save();
        Eq(0, new DecisionStore(path, "الاسم=الاسم").CountInScope, "cleared");
        Directory.Delete(Path.GetDirectoryName(path), true);
    }

    static void CancelTest()
    {
        CancellationTokenSource c = new CancellationTokenSource(); c.Cancel();
        bool stopped = false;
        try { new Matcher(Names("ا ب"), Names("ج د"), NameOpt(), null).Run(c.Token, null); } catch (OperationCanceledException) { stopped = true; }
        Check(stopped, "cancellation");
    }

    static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "bench") { Bench.Run(args); return 0; }
        NormalizerTests(); NameTests(); TextAndCodeTests(); JoinTests(); AdvisorTests(); MemoryTests(); CancelTest();
        Console.WriteLine("passed " + _pass + ", failed " + _fail);
        return _fail + HostTests.Run() + Tests2.Run() == 0 ? 0 : 1;
    }
}
