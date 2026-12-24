using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using SmartMerge;

/// <summary>
/// نموذج صغير لكائنات Excel في الذاكرة، لاختبار منطق القراءة والكتابة في ExcelHost.
/// لا يغني عن التجربة داخل Excel نفسه.
/// </summary>
public class FApp
{
    public List<FBook> B = new List<FBook>();
    public FBooks Workbooks { get { return new FBooks { L = B, App = this }; } }
    public FBook ActiveWorkbook { get { return B[0]; } }
    public FSheet Current;
    public FSheet ActiveSheet { get { return Current ?? B[0].S[0]; } }
    public bool EnableEvents { get { return _events; } set { _events = value; } }
    bool _events = true;
    public int AutomationSecurity { get; set; }
    public FFunctions WorksheetFunction { get { return new FFunctions(); } }
    public bool ScreenUpdating { get; set; }
    public bool DisplayAlerts { get; set; }
    public object Next;
    public int Hwnd { get { return 0; } }
    public FLang LanguageSettings { get { return new FLang(); } }
    public object InputBox(object p, object t, [Optional, DefaultParameterValue(null)] object d, [Optional, DefaultParameterValue(null)] object l, [Optional, DefaultParameterValue(null)] object to, [Optional, DefaultParameterValue(null)] object h, [Optional, DefaultParameterValue(null)] object hc, object type) { return Next; }
    public FRange Intersect(FRange a, FRange b)
    {
        int r1 = Math.Max(a.R1, b.R1), c1 = Math.Max(a.C1, b.C1), r2 = Math.Min(a.R2, b.R2), c2 = Math.Min(a.C2, b.C2);
        return r1 > r2 || c1 > c2 ? null : new FRange(a.Worksheet, r1, c1, r2, c2);
    }
}
public class FLang { public int LanguageID(int kind) { return 1025; } }
public class FRibbon { public int Invalidated; public void Invalidate() { Invalidated++; } }
public class FFunctions { public double CountA(FRange r) { int n = 0; foreach (long k in r.Worksheet.V.Keys) { int y = (int)(k >> 20), x = (int)(k & 0xFFFFF); if (y >= r.R1 && y <= r.R2 && x >= r.C1 && x <= r.C2) n++; } return n; } }
public class FProp { public string Name { get; set; } public string Value { get; set; } }
public class FProps { public List<FProp> L; public int Count { get { return L.Count; } } public FProp Item(int i) { return L[i - 1]; } public FProp Add(string n, string v) { FProp p = new FProp { Name = n, Value = v }; L.Add(p); return p; } }
public class FBooks { public FApp App; public static Dictionary<string, FBook> Files = new Dictionary<string, FBook>(); public static string Seen;
    public FBook Add() { FBook b = new FBook { Name = "Book" + (L.Count + 1) }; b.Add("Sheet1"); L.Add(b); return b; }
    public FBook Open(string path, object links, bool readOnly, [Optional, DefaultParameterValue(null)] object f, string pw, string wpw, bool ig, [Optional, DefaultParameterValue(null)] object o, [Optional, DefaultParameterValue(null)] object d, bool e, bool n, [Optional, DefaultParameterValue(null)] object c, bool mru)
    {
        Seen = "events=" + App.EnableEvents + " security=" + App.AutomationSecurity + " readonly=" + readOnly;
        string id = System.IO.File.ReadAllText(path);
        if (id == "locked") throw new COMException("password");
        FBook b = Files[id]; L.Add(b); b.Owner = L; return b;
    }
    public List<FBook> L; public int Count { get { return L.Count; } } public FBook Item(int i) { return L[i - 1]; } }
public class FWindow { public bool Visible { get { return true; } } }
public class FWindows { public int Count { get { return 1; } } public FWindow Item(int i) { return new FWindow(); } }
public class FBook
{
    public List<FBook> Owner; public bool Closed, WasActivated;
    public void Close(bool save) { Closed = true; if (Owner != null) Owner.Remove(this); }
    public void Activate() { WasActivated = true; }
    public string Name { get; set; }
    public List<FSheet> S = new List<FSheet>();
    public bool ProtectStructure { get; set; }
    public FWindows Windows { get { return new FWindows(); } }
    public FSheets Worksheets { get { return new FSheets { Wb = this }; } }
    public FSheets Sheets { get { return new FSheets { Wb = this }; } }
    public FSheet Add(string name) { FSheet s = new FSheet { Name = name, Parent = this }; S.Add(s); return s; }
}
public class FSheets
{
    public FBook Wb;
    public int Count { get { return Wb.S.Count; } }
    public FSheet Item(int i) { return Wb.S[i - 1]; }
    public FSheet Add([Optional, DefaultParameterValue(null)] object before, FSheet after) { return Wb.Add("Sheet" + (Wb.S.Count + 1)); }
}
public class FSheet
{
    public string Name { get; set; }
    public FBook Parent { get; set; }
    public bool DisplayRightToLeft { get; set; }
    public int Visible { get { return -1; } }
    public Dictionary<long, object> V = new Dictionary<long, object>();
    public Dictionary<long, string> F = new Dictionary<long, string>();
    public List<FTable> T = new List<FTable>();
    public bool Activated;
    public bool FilterMode { get; set; } public bool ProtectContents { get; set; }
    readonly List<FProp> _props = new List<FProp>();
    public FProps CustomProperties { get { return new FProps { L = _props }; } }
    public FRange Range(string a1) { int r1 = int.Parse(a1.Substring(1, a1.IndexOf('C') - 1)); return new FRange(this, r1, int.Parse(a1.Substring(a1.IndexOf('C') + 1)), 1048576, 16384); }
    public FTables ListObjects { get { return new FTables { Ws = this }; } }
    public FRange UsedRange { get { int r = 1, c = 1; foreach (long k in V.Keys) { r = Math.Max(r, (int)(k >> 20)); c = Math.Max(c, (int)(k & 0xFFFFF)); } return new FRange(this, 1, 1, r, c); } }
    public FRange Cells { get { return new FRange(this, 1, 1, 1048576, 16384); } }
    public FRange Range(FRange a, FRange b) { return new FRange(this, a.R1, a.C1, b.R2, b.C2); }
    public void Activate() { Activated = true; }
    public void Delete() { Parent.S.Remove(this); }
    public void Put(int r, int c, object v, string f = null) { V[Key(r, c)] = v; if (f != null) F[Key(r, c)] = f; }
    public object At(int r, int c) { object v; return V.TryGetValue(Key(r, c), out v) ? v : null; }
    public static long Key(int r, int c) { return ((long)r << 20) | (uint)c; }
}
public class FTables
{
    public FSheet Ws;
    public int Count { get { return Ws.T.Count; } }
    public FTable Item(int i) { return Ws.T[i - 1]; }
    public FTable Add(int type, FRange r, [Optional, DefaultParameterValue(null)] object m, int yes) { FTable t = new FTable { Name = "T" + (Ws.T.Count + 1), R = r }; Ws.T.Add(t); return t; }
}
public class FTable
{
    public string Name { get; set; } public string TableStyle { get; set; } public bool ShowTotals { get; set; } public FRange R;
    public FRange Range { get { return R; } }
    public void Delete() { R.Worksheet.T.Remove(this); }
    public void Resize(FRange r) { R = r; }
    public FSheet Parent { get { return R.Worksheet; } }
    public FRange HeaderRowRange { get { return new FRange(R.Worksheet, R.R1, R.C1, R.R1, R.C2); } }
    public FRange DataBodyRange { get { return new FRange(R.Worksheet, R.R1 + 1, R.C1, R.R2, R.C2); } }
}
public class FAreas { public FRange R; public FRange Item(int i) { return R; } }
public class FRule { static readonly FInterior I = new FInterior(); public FInterior Interior { get { return I; } } }
public class FInterior { public int Color { get; set; } }
public class FRules { public FRule Add(int t, int o, string a, string b) { return new FRule(); } }
public class FRows { public int Count { get; set; } }
public class FColumns { public FRange R; public void AutoFit() { } public FRange Item(int i) { return new FRange(R.Worksheet, R.R1, R.C1 + i - 1, R.R2, R.C1 + i - 1); } }
public class FRange
{
    public int R1, C1, R2, C2;
    public FSheet Worksheet { get; private set; }
    public FRange(FSheet w, int r1, int c1, int r2, int c2) { Worksheet = w; R1 = r1; C1 = c1; R2 = r2; C2 = c2; }
    public int Row { get { return R1; } } public int Column { get { return C1; } }
    public void Clear() { for (int r = R1; r <= R2; r++) for (int c = C1; c <= C2; c++) { Worksheet.V.Remove(FSheet.Key(r, c)); Worksheet.F.Remove(FSheet.Key(r, c)); } }
    public FAreas Areas { get { return new FAreas { R = this }; } }
    public FRange Cells { get { return this; } }
    public FRange Item(int r, int c) { return new FRange(Worksheet, R1 + r - 1, C1 + c - 1, R1 + r - 1, C1 + c - 1); }
    public FRows Rows { get { return new FRows { Count = R2 - R1 + 1 }; } }
    public FColumns Columns { get { return new FColumns { R = this }; } }
    public FRules FormatConditions { get { return new FRules(); } }
    public double ColumnWidth { get; set; }
    public string Address(bool a, bool b) { return "R" + R1 + "C" + C1; }
    public string NumberFormat
    {
        get { string f; return Worksheet.F.TryGetValue(FSheet.Key(R1, C1), out f) ? f : "General"; }
        set { for (int r = R1; r <= R2; r++) for (int c = C1; c <= C2; c++) Worksheet.F[FSheet.Key(r, c)] = value; }
    }
    public object Value2
    {
        get
        {
            if (R1 == R2 && C1 == C2) return Worksheet.At(R1, C1);
            object[,] a = (object[,])Array.CreateInstance(typeof(object), new int[] { R2 - R1 + 1, C2 - C1 + 1 }, new int[] { 1, 1 });
            for (int r = R1; r <= R2; r++) for (int c = C1; c <= C2; c++) a[r - R1 + 1, c - C1 + 1] = Worksheet.At(r, c);
            return a;
        }
        set
        {
            if (Worksheet.Parent.Name == "fail.xlsx") throw new COMException("disk full");
            object[,] a = (object[,])value;
            if (a.GetLength(0) != R2 - R1 + 1 || a.GetLength(1) != C2 - C1 + 1) throw new COMException("size mismatch");
            for (int r = 0; r < a.GetLength(0); r++) for (int c = 0; c < a.GetLength(1); c++)
                { object x = a[a.GetLowerBound(0) + r, a.GetLowerBound(1) + c]; if (x != null) Worksheet.Put(R1 + r, C1 + c, Coerce(x, Worksheet, R1 + r, C1 + c)); }
        }
    }
    // Excel الحقيقي يحوّل النص الذي يشبه رقمًا، ويأكل الفاصلة العليا
    static object Coerce(object v, FSheet w, int r, int c)
    {
        string s = v as string, f;
        if (s == null) return v;
        w.F.TryGetValue(FSheet.Key(r, c), out f);
        if (f == "@") return s;
        if (s.StartsWith("'")) return s.Substring(1);
        double d;
        if (s.StartsWith("=")) return "FORMULA!";
        return double.TryParse(s, out d) ? (object)d : s;
    }
}

static class HostTests
{
    static int _fail, _pass;
    static void Eq(object e, object a, string w) { if (Equals(e, a)) _pass++; else { _fail++; Console.WriteLine("  FAIL " + w + " expected=[" + e + "] actual=[" + a + "]"); } }

    public static int Run()
    {
        FApp app = new FApp();
        FBook wb = new FBook { Name = "a.xlsx" }; app.B.Add(wb);
        FSheet g = wb.Add("الدرجات"); g.DisplayRightToLeft = true;
        string[] h = { "الاسم", "التاريخ", "الرمز", "قيمة" };
        for (int i = 0; i < 4; i++) g.Put(3, i + 2, h[i]);
        g.Put(1, 2, "كلية علوم الحاسوب");                        // سطر ترويسة فوق الجدول
        g.Put(4, 2, "أحمد علي حسن"); g.Put(4, 3, 45000.0, "yyyy-mm-dd"); g.Put(4, 4, "00123"); g.Put(4, 5, "=1+1");
        g.Put(5, 2, "سعد عمر"); g.Put(5, 3, 45001.0, "yyyy-mm-dd"); g.Put(5, 4, "00456"); g.Put(5, 5, -2146826246);
        FSheet r = wb.Add("السجل");
        r.Put(1, 1, "اسم الطالب"); r.Put(1, 2, "القسم"); r.Put(2, 1, "احمد على حسن"); r.Put(2, 2, "برمجيات"); r.Put(3, 1, "سعد عمر"); r.Put(3, 2, "1-2");
        r.T.Add(new FTable { Name = "Reg", R = new FRange(r, 1, 1, 3, 2) });
        wb.Add("فارغة");
        FBook other = new FBook { Name = "b.xlsx" }; app.B.Add(other); FSheet o = other.Add("x"); o.Put(1, 1, "a"); o.Put(2, 1, "b");

        ExcelHost host = new ExcelHost(app);
        List<SourceInfo> list = host.ListSources();
        Eq(3, list.Count, "sources: empty sheet skipped");
        Eq("ورقة: الدرجات", list[0].ToString(), "active sheet first"); Eq("جدول: Reg (السجل)", list[1].ToString(), "table title"); Eq("ورقة: x \u2014 b.xlsx", list[2].ToString(), "other workbook named");

        int row = 0;
        TableData L = host.Load(list[0], ref row);
        Eq(3, row, "header row found under a title line"); Eq(2, L.RowCount, "rows"); Eq("الاسم", L.Headers[1], "header"); Eq("yyyy-mm-dd", L.Formats[2], "date format kept");
        int row2 = 0;
        TableData R = host.Load(list[1], ref row2);
        Eq(2, R.RowCount, "table rows"); Eq("القسم", R.Headers[1], "table header");
        KeyPair k = Advisor.Suggest(L, R);
        Eq("1/0/Name", k.Left + "/" + k.Right + "/" + k.Kind, "suggested key");

        MergeOptions opt = new MergeOptions(); opt.Keys.Add(k);
        MatchResult m = new Matcher(L, R, opt, null).Run(CancellationToken.None, null);
        OutputTable t = new JoinBuilder(L, R, m, opt).Build(JoinKind.LeftOuter, DuplicatePolicy.AllRows, new int[] { 1 }, true);
        string name = host.Write(t, null, list[0], Destination.NewSheet, "x");
        FSheet w = wb.S[wb.S.Count - 1];
        Eq("دمج", name, "sheet name"); Eq(true, w.DisplayRightToLeft, "direction follows source"); Eq(true, w.Activated, "activated"); Eq(true, app.ScreenUpdating, "screen updating restored");
        Eq("أحمد علي حسن", w.At(2, 2), "value"); Eq(45000.0, w.At(2, 3), "date value"); Eq("yyyy-mm-dd", w.F[FSheet.Key(2, 3)], "date format written");
        Eq("00123", w.At(2, 4), "leading zeros survive"); Eq("=1+1", w.At(2, 5), "text that looks like a formula stays text");
        Eq("ErrorWrapper", w.At(3, 5).GetType().Name, "cell errors stay errors"); Eq("1-2", w.At(3, 6), "text that looks like a date stays text");
        Eq("دمج 2", host.Write(t, null, list[1], Destination.NewSheet, null), "second run gets a new name");
        Eq("00123", g.At(4, 4), "source untouched");

        app.Next = false; Eq(null, host.PickRange("x"), "cancelled pick");
        app.Next = new FRange(r, 1, 1, 1048576, 2);
        SourceInfo p = host.PickRange("x"); int row3 = 0;
        Eq(2, host.Load(p, ref row3).RowCount, "whole columns are cut to used cells");

        wb.ProtectStructure = true; bool threw = false; int before = wb.S.Count;
        try { host.Write(t, null, list[0], Destination.NewSheet, "x"); } catch (InvalidOperationException) { threw = true; }
        Eq(true, threw, "protected workbook message"); wb.ProtectStructure = false;
        wb.Name = "fail.xlsx"; threw = false;
        try { host.Write(t, null, list[0], Destination.NewSheet, "x"); } catch (COMException) { threw = true; }
        Eq(true, threw, "write error surfaces"); Eq(before, wb.S.Count, "no half-written sheet left"); Eq(true, app.ScreenUpdating, "restored after failure");
        wb.Name = "a.xlsx";

        // ---- 2.0: الاستيراد ----
        string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "sm-h-" + Guid.NewGuid().ToString("N")); System.IO.Directory.CreateDirectory(dir);
        FBook ext = new FBook { Name = "ext" }; FSheet e1 = ext.Add("طلبة");
        e1.Put(1, 1, "الاسم"); e1.Put(1, 2, "الميلاد"); e1.Put(1, 3, "الرمز"); e1.Put(2, 1, "احمد على حسن"); e1.Put(2, 2, 37000.0, "dd/mm/yyyy"); e1.Put(2, 3, "007"); e1.Put(3, 1, "سعد عمر"); e1.Put(3, 2, 37001.0, "dd/mm/yyyy"); e1.Put(3, 3, "008");
        FSheet e2 = ext.Add("أقسام"); e2.Put(1, 1, "a"); e2.Put(2, 1, "b"); e2.T.Add(new FTable { Name = "Dept", R = new FRange(e2, 1, 1, 2, 1) });
        FBooks.Files["ext"] = ext;
        string fx = System.IO.Path.Combine(dir, "طلبة 2026.xlsx"), fc = System.IO.Path.Combine(dir, "a.csv"), fl = System.IO.Path.Combine(dir, "locked.xlsx");
        System.IO.File.WriteAllText(fx, "ext"); System.IO.File.WriteAllText(fl, "locked"); System.IO.File.WriteAllBytes(fc, System.Text.Encoding.GetEncoding(1256).GetBytes("الاسم;رمز\nسعد عمر;0012\n"));
        int books = app.B.Count;
        List<SourceInfo> im = host.Import(fx);
        Eq(2, im.Count, "sheet and table imported"); Eq("ورقة: طلبة \u2014 طلبة 2026.xlsx", im[0].ToString(), "file name shown"); Eq(true, ext.Closed && app.B.Count == books, "file closed again");
        Eq("events=False security=3 readonly=True", FBooks.Seen, "opened read-only with macros and events off"); Eq("True/0/True/True", app.EnableEvents + "/" + app.AutomationSecurity + "/" + app.ScreenUpdating + "/" + wb.WasActivated, "Excel state restored");
        Eq(0, System.IO.Directory.GetFiles(System.IO.Path.GetTempPath(), "SmartMerge-*").Length, "temporary copy deleted");
        int hr = 0; TableData X = host.Load(im[0], ref hr); Eq(2, X.RowCount, "imported rows"); Eq("dd/mm/yyyy", X.Formats[1], "date format kept after closing"); hr = 0; Eq("a", host.Load(im[1], ref hr).Headers[0], "imported table headers");
        List<SourceInfo> ic = host.Import(fc); hr = 0; TableData C = host.Load(ic[0], ref hr); Eq("سعد عمر", C[0, 0], "Arabic Windows CSV"); Eq("0012", C[0, 1], "CSV leading zeros");
        string msg = ""; try { host.Import(fl); } catch (InvalidOperationException ex) { msg = ex.Message; } Eq(true, msg.Contains("كلمة مرور"), "password message"); Eq(true, app.EnableEvents && app.ScreenUpdating, "state restored after a locked file");

        // ---- 2.0: بجانب الجدول ----
        MatchResult mx;
        opt = new MergeOptions(); opt.Keys.Add(new KeyPair(1, 0, KeyKind.Name)); mx = new Matcher(L, X, opt, null).Run(CancellationToken.None, null);
        OutputTable near = new JoinBuilder(L, X, mx, opt).Build(JoinKind.LeftOuter, DuplicatePolicy.FirstRow, new int[] { 1, 2 }, true);
        row = 0; host.Load(list[0], ref row); before = wb.S.Count;
        Eq("الدرجات", host.Write(near, null, list[0], Destination.BesideFirst, null), "written on the same sheet"); Eq(before, wb.S.Count, "no new sheet");
        Eq("الميلاد/37000/007", g.At(3, 6) + "/" + g.At(4, 6) + "/" + g.At(4, 7), "new columns aligned with their rows"); Eq("أحمد علي حسن", g.At(4, 2), "old columns untouched");
        msg = ""; try { host.Write(near, null, list[0], Destination.BesideFirst, null); } catch (InvalidOperationException ex) { msg = ex.Message; } Eq(true, msg.Contains("ليست فارغة"), "never overwrites neighbours");
        g.FilterMode = true; msg = ""; try { host.Write(near, null, list[0], Destination.BesideFirst, null); } catch (InvalidOperationException ex) { msg = ex.Message; } Eq(true, msg.Contains("التصفية"), "filtered sheet refused"); g.FilterMode = false;
        row = 0; TableData RT = host.Load(list[1], ref row); MergeOptions o3 = new MergeOptions(); o3.Keys.Add(new KeyPair(0, 0, KeyKind.Name));
        host.Write(new JoinBuilder(RT, X, new Matcher(RT, X, o3, null).Run(CancellationToken.None, null), o3).Build(JoinKind.LeftOuter, DuplicatePolicy.FirstRow, new int[] { 2 }, false), null, list[1], Destination.BesideFirst, null);
        Eq("الرمز/007/3", r.At(1, 3) + "/" + r.At(2, 3) + "/" + r.T[0].R.C2, "official table grows to include the column");

        // ---- 2.0: مصنف جديد، تقرير، وصفة، تحديث ----
        Matcher mm = new Matcher(L, X, opt, null); mx = mm.Run(CancellationToken.None, null);
        OutputTable rep = new JoinBuilder(L, X, mx, opt).BuildReport(mm);
        host.Write(near, rep, im[0], Destination.NewWorkbook, "SmartMerge 1"); FBook nb = app.B[app.B.Count - 1]; Eq("دمج", nb.S[0].Name, "new workbook, first sheet used");
        Recipe rc = new Recipe { First = list[0].Ref, Second = im[0].Ref, Join = JoinKind.Inner, Report = true, Threshold = .7 }; rc.Keys.Add(new Recipe.Key { Left = "الاسم", Right = "اسم\tغريب%\n", Kind = KeyKind.Date, Weight = 3, Tolerance = 2.5 }); rc.Columns.Add("القسم");
        Recipe back = Recipe.Load(rc.Save()); Eq(rc.Save(), back.Save(), "recipe round trip"); Eq("اسم\tغريب%\n", back.Keys[0].Right, "odd header survives"); Eq(null, Recipe.Load("junk"), "junk is not a recipe"); rc.AutoAccept = .9; Eq(Matcher.DefaultAccept, Recipe.Load(rc.Save().Replace("SmartMerge 2", "SmartMerge 1")).AutoAccept, "results saved by 2.0 get the new default"); Eq(.9, Recipe.Load(rc.Save()).AutoAccept, "a chosen 0.90 is respected"); Eq(null, Recipe.Load("SmartMerge 1\nkey\tx"), "damaged recipe refused");
        Eq(list[0].Handle == null, host.Find(back.First) == null, "live source found again"); Eq("طلبة 2026.xlsx", System.IO.Path.GetFileName(host.Find(back.Second).Ref.File), "file source read again");
        wb.Name = "renamed.xlsx"; Eq(true, host.Find(back.First) != null, "found after the workbook was renamed"); wb.Name = "a.xlsx"; back.First.Sheet = "x"; back.First.Table = "gone"; Eq(null, host.Find(back.First), "missing source reported");

        OutputTable small = new OutputTable { Headers = new string[] { "أ", "ب" }, Formats = new string[2], RowCount = 1, Cells = new object[,] { { "قديم", 1.0 } } };
        OutputTable big = new OutputTable { Headers = new string[] { "أ", "ب" }, Formats = new string[2], RowCount = 3, Cells = new object[,] { { "ج1", 1.0 }, { "ج2", 2.0 }, { "ج3", 3.0 } } };
        host.Write(small, null, list[0], Destination.NewSheet, "SmartMerge 1\nR1"); FSheet res = wb.S[wb.S.Count - 1]; res.Put(1, 5, "ملاحظتي"); app.Current = res;
        Eq("SmartMerge 1\nR1", host.ReadRecipe(), "recipe read from the sheet"); before = wb.S.Count;
        host.Write(big, null, list[0], Destination.SameSheet, "SmartMerge 1\nR2");
        Eq("ج3/ملاحظتي/" + before + "/1", res.At(4, 1) + "/" + res.At(1, 5) + "/" + wb.S.Count + "/" + res.T.Count, "refreshed in place, notes beside it kept"); Eq("SmartMerge 1\nR2", host.ReadRecipe(), "recipe updated, not duplicated"); Eq(1, res.CustomProperties.Count, "one recipe");
        host.Write(small, null, list[0], Destination.SameSheet, null); Eq(null, res.At(3, 1), "smaller refresh leaves no old rows");
        res.Put(4, 1, "بيانات تحت الجدول"); msg = ""; try { host.Write(big, null, list[0], Destination.SameSheet, null); } catch (InvalidOperationException ex) { msg = ex.Message; } Eq(true, msg.Contains("مكانها"), "refuses to overwrite data below"); Eq("قديم", res.At(2, 1), "old result restored after refusal");
        app.Current = null; System.IO.Directory.Delete(dir, true);

        foreach (string s in new string[] { "احمد", "Ali Hassan", "CS-1001", "مادة 5" }) Eq(s, ExcelHost.SafeText(s), "plain text untouched: " + s);
        foreach (string s in new string[] { "007", "+964", "=x", "TRUE", "May 5", "-", "1/2", "@a" }) Eq("'" + s, ExcelHost.SafeText(s), "protected: " + s);
        Console.WriteLine("host: passed " + _pass + ", failed " + _fail);
        return _fail;
    }
}
