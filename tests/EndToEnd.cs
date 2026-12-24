using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using System.Xml;
using SmartMerge;

/// <summary>يمر بالمسار الكامل كما يفعله المستخدم: زر الشريط ← النافذة ← تبديل اللغة ← مطابقة ← نتيجة في ورقة.</summary>
static class EndToEnd
{
    static object F(object o, string n) { return o.GetType().GetField(n, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(o); }
    static int _tick, _phase;
    sealed class L2 : List<string> { public new void Add(string s) { base.Add(s); Console.Error.WriteLine("  > " + s); } }
    static readonly L2 Log = new L2();

    static FSheet Fill(FBook wb, string sheet, string path, int offset)
    {
        FSheet s = wb.Add(sheet); s.DisplayRightToLeft = true;
        string[] lines = File.ReadAllLines(path);
        for (int r = 0; r < lines.Length; r++) { string[] v = lines[r].Split('\t'); for (int c = 0; c < v.Length; c++) { double d; if (v[c] != "") s.Put(r + 1 + offset, c + 1, r > 0 && double.TryParse(v[c], out d) ? (object)d : v[c]); } }
        return s;
    }

    static Button FindButton(Control c) { foreach (Control x in c.Controls) { Button b = x as Button ?? FindButton(x); if (b != null) return b; } return null; }

    static int Main()
    {
        string lang = Path.Combine(Path.GetDirectoryName(DecisionStore.DefaultPath), "language.txt");
        if (File.Exists(lang)) File.Delete(lang);
        if (File.Exists(DecisionStore.DefaultPath)) File.Delete(DecisionStore.DefaultPath);

        FApp app = new FApp(); FBook wb = new FBook { Name = "demo.xlsx" }; app.B.Add(wb);
        FSheet grades = Fill(wb, "الدرجات", "/tmp/prev/grades.tsv", 0); Fill(wb, "سجل الطلبة", "/tmp/prev/registry.tsv", 0);

        Connect addin = new Connect();
        Array none = new object[0];
        addin.OnConnection(app, 0, null, ref none);
        FRibbon ribbon = new FRibbon(); addin.OnRibbonLoad(ribbon);
        XmlDocument x = new XmlDocument(); x.LoadXml(addin.GetCustomUI("Microsoft.Excel.Workbook"));
        foreach (XmlAttribute a in x.SelectNodes("//@*"))
            if ((a.Name.StartsWith("get") || a.Name.StartsWith("on")) && typeof(Connect).GetMethod(a.Value) == null) { Console.WriteLine("missing ribbon callback " + a.Value); return 1; }
        Console.WriteLine("Excel UI language -> " + (Lang.Arabic ? "Arabic" : "English") + ", ribbon label: " + addin.GetLabel(null));

        Timer t = new Timer { Interval = 150 };
        t.Tick += delegate
        {
            if (++_tick > 400) { Console.WriteLine("timeout in phase " + _phase); Environment.Exit(1); }
            MainForm f = null; Form other = null;
            foreach (Form o in Application.OpenForms) if (o is MainForm) f = (MainForm)o; else other = o;
            if (_phase == 20 && f != null && f.Visible && F(f, "_result") != null && F(f, "_work") == null)
            {
                Log.Add("refresh opened at step " + F(f, "_step") + ", next=" + ((Button)F(f, "_next")).Text);
                if ((int)F(f, "_step") == 1) { ((Button)F(f, "_next")).PerformClick(); return; }
                _phase = 21; f.BeginInvoke((Action)delegate { ((Button)F(f, "_next")).PerformClick(); });
                return;
            }
            if (_phase == 21 && other != null) { Log.Add("confirm"); ((Button)other.AcceptButton ?? FindButton(other)).PerformClick(); _phase = 22; return; }
            if (other is OpenItemsForm) { if (other.DialogResult == DialogResult.None) { Log.Add("asked about undecided suggestions"); other.DialogResult = DialogResult.Yes; } return; }
            if (other != null) { Log.Add("message shown"); other.Close(); return; }
            if (f == null || !f.Visible) return;
            Button next = (Button)F(f, "_next");
            switch (_phase)
            {
                case 0: Log.Add("window: " + f.Text + " rtl=" + f.RightToLeft); ((StepBar)F(f, "_bar")).Language.PerformClick(); _phase++; break;
                case 1: if (Lang.Arabic) return; Log.Add("reopened: " + f.Text + " rtl=" + f.RightToLeft + " next=" + next.Text); next.PerformClick(); _phase++; break;
                case 2:
                    if (F(f, "_result") == null) return;
                    ((StepBar)F(f, "_bar")).Language.PerformClick(); _phase++; break;   // تبديل اللغة وسط المراجعة
                case 3: if (!Lang.Arabic) return; Log.Add("review kept after switch: " + (F(f, "_result") != null) + ", step=" + F(f, "_step")); _phase++; f.BeginInvoke((Action)delegate { next.PerformClick(); }); break;
                case 4: if ((int)F(f, "_step") != 2) return; Log.Add("rows=" + ((StepOutput)F(f, "_output")).RowsInResult); _phase++; f.BeginInvoke((Action)delegate { next.PerformClick(); }); break;
            }
        };
        t.Start();
        addin.OnMerge(null);
        t.Stop();
        foreach (string l in Log) Console.WriteLine(l);
        FSheet w = wb.S[wb.S.Count - 1];
        int rowsBefore = w.UsedRange.Rows.Count, accepted = 0;
        for (int r = 2; r <= rowsBefore; r++) if ((Equals(w.At(r, 2), "مريم وليد ناصر") && Equals(w.At(r, 5), "CS-1010")) || (Equals(w.At(r, 2), "حسين كاظم جواد الربيعي") && Equals(w.At(r, 5), "CS-1011"))) accepted++;
        Console.WriteLine("sheet: " + w.Name + ", rows=" + rowsBefore + ", accepted row found=" + accepted);
        bool ok = _phase == 5 && w.Name == "دمج" && rowsBefore == 24 && accepted == 2 && Log.Contains("asked about undecided suggestions");

        // زر التحديث على ورقة ليست نتيجة: رسالة فقط
        app.Current = grades; _phase = 10; Log.Clear(); t.Start(); addin.OnRefresh(null); t.Stop();
        ok &= Log.Contains("message shown");

        // تتغير البيانات ثم يُضغط «تحديث النتيجة»: القرار السابق محفوظ، والصف الجديد يظهر
        grades.Put(24, 1, 23.0); grades.Put(24, 2, "ليث نبيل سمير الكرخى"); grades.Put(24, 4, 77.0);
        int sheets = wb.S.Count;
        app.Current = w; _phase = 20; _tick = 0; Log.Clear(); t.Start(); addin.OnRefresh(null); t.Stop();
        bool added = false, kept = false;
        for (int r = 2; r <= w.UsedRange.Rows.Count; r++) { if (Equals(w.At(r, 5), "CS-1024")) added = true; if (Equals(w.At(r, 5), "CS-1011")) kept = true; }
        Console.WriteLine("refresh: rows=" + w.UsedRange.Rows.Count + ", new row matched=" + added + ", earlier decision kept=" + kept + ", sheets added=" + (wb.S.Count - sheets) + ", phase=" + _phase);
        ok &= added && kept && w.UsedRange.Rows.Count == 25 && wb.S.Count == sheets && _phase == 22;
        Console.WriteLine(ok ? "END TO END OK" : "END TO END FAILED");
        return ok ? 0 : 1;
    }
}
