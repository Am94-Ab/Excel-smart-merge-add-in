using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using SmartMerge;

/// <summary>يشغّل النافذة الحقيقية ببيانات تجريبية دون Excel، ويلتقط صورًا لكل مرحلة.</summary>
static class Preview
{
    sealed class FakeHost : IWorkbookHost
    {
        static SourceInfo S(string title, string file, bool table)
        {
            return new SourceInfo { Title = title, TableName = title, KindAr = table ? "جدول" : "ورقة", KindEn = table ? "Table" : "Sheet", Handle = "/tmp/prev/" + file, Ref = new SourceRef { Workbook = "demo.xlsx", Sheet = title } };
        }
        public List<SourceInfo> ListSources() { return new List<SourceInfo> { S("الدرجات", "grades.tsv", true), S("سجل الطلبة", "registry.tsv", false), S("متبرعون", "contacts.tsv", true) }; }
        public SourceInfo PickRange(string prompt) { return null; }
        public SourceInfo Find(SourceRef w) { foreach (SourceInfo s in ListSources()) if (s.Ref.Same(w, true)) return s; return null; }
        public List<SourceInfo> Import(string path)
        {
            object[,] v = Delimited.Parse(Delimited.Decode(File.ReadAllBytes(path)));
            return new List<SourceInfo> { new SourceInfo { KindAr = "ملف", KindEn = "File", Title = Path.GetFileName(path), TableName = "import", Values = v, Formats = new string[v.GetLength(1)], Ref = new SourceRef { File = path } } };
        }
        public TableData Load(SourceInfo s, ref int headerRow) { return RangeReader.Parse(s.TableName, s.Values ?? Delimited.Parse(File.ReadAllText((string)s.Handle)), ref headerRow); }
        public string Write(OutputTable t, OutputTable r, SourceInfo near, Destination w, string recipe) { return "دمج"; }
    }

    static object F(object o, string n) { return o.GetType().GetField(n, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance).GetValue(o); }
    static void Call(object o, string n, params object[] a) { o.GetType().GetMethod(n, BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public).Invoke(o, a); }

    static void Mirror(Control c)   // Mono لا يعكس أعمدة DataGridView في وضع اليمين، أما ويندوز فيعكسها
    {
        DataGridView g = c as DataGridView;
        if (g != null)
        {
            int n = g.Columns.Count;
            for (int d = 0; d < n; d++) g.Columns[Lang.Arabic ? n - 1 - d : d].DisplayIndex = d;
            foreach (DataGridViewColumn k in g.Columns) k.DefaultCellStyle.Alignment = k.HeaderCell.Style.Alignment = Lang.Arabic ? DataGridViewContentAlignment.MiddleRight : DataGridViewContentAlignment.MiddleLeft;
        }
        foreach (Control x in c.Controls) Mirror(x);
    }
    static void Pump(int ms) { Stopwatch s = Stopwatch.StartNew(); while (s.ElapsedMilliseconds < ms) { Application.DoEvents(); Thread.Sleep(5); } }
    static string _p;
    static void Shot(Form f, string name)
    {
        Mirror(f); f.Refresh(); Pump(300);
        Process.Start("import", "-window root /tmp/prev/" + _p + name + ".png").WaitForExit();
    }
    static void Match(MainForm f)
    {
        Call(f, "Next");
        for (int i = 0; i < 200 && F(f, "_result") == null; i++) Pump(50);
        Pump(300);
    }
    static void Dialog(Form d, string name) { d.StartPosition = FormStartPosition.Manual; d.Location = new System.Drawing.Point(0, 0); d.Show(); Pump(200); Shot(d, name); d.Close(); }

    static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        _p = args[0];
        Lang.Arabic = _p == "ar";
        MainForm f = new MainForm(new FakeHost());
        f.StartPosition = FormStartPosition.Manual; f.Location = new System.Drawing.Point(0, 0);
        f.Show(); Pump(400);
        StepTables t = (StepTables)F(f, "_tables");
        ((Button)F(t, "_addKey")).PerformClick();
        ((ComboBox)F(t, "_logic")).SelectedIndex = 1; Pump(100);
        Shot(f, "1");
        Match(f); Shot(f, "2");
        Call(F(f, "_review"), "AcceptOpen"); Call(f, "Next"); Pump(200); Shot(f, "3");
        Call(f, "Go", 0); t.SetMode(true); t.First.Select((SourceInfo)t.First.Sources.Items[2], 0); Pump(200); Shot(f, "4");
        Match(f); Shot(f, "5"); Call(F(f, "_review"), "AcceptOpen"); Call(f, "Next"); Pump(200); Shot(f, "6");
        Call(f, "Go", 0); t.SetMode(false); t.First.Select((SourceInfo)t.First.Sources.Items[0], 0); Call(f, "Import", t.Second, new string[] { "/tmp/prev/demo-import.csv" }); Pump(200); Shot(f, "7"); Match(f); Call(F(f, "_review"), "ShowTab", 1); Shot(f, "8");
        if (File.Exists("/tmp/prev/short.csv"))
        {
            Call(f, "Go", 0); Call(f, "Import", t.Second, new string[] { "/tmp/prev/short.csv" }); Match(f); Call(F(f, "_review"), "ShowTab", 1); Shot(f, "9");
            List<RowMatch> all = ((MatchResult)F(f, "_result")).Matches.FindAll(delegate(RowMatch m) { return m.Chosen != null; });
            Dialog(new OpenItemsForm(all, false), "d4");
        }
        f.Hide();
        WordMap w = new WordMap(); w.Add("شركة", ""); w.Add("UoM", "جامعة الموصل");
        Dialog(new OptionsForm(new MergeOptions()), "d1"); Dialog(new WordsForm(w), "d2"); ColumnsForm cf = new ColumnsForm(t.First.Data); ((CheckedListBox)F(cf, "_list")).SetItemChecked(1, true); ((CheckedListBox)F(cf, "_list")).SetItemChecked(2, true); Dialog(cf, "d3");
        return 0;
    }
}
