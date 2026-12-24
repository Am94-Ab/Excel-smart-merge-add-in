using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SmartMerge
{
    /// <summary>من أين جاء جدول، بما يكفي لإيجاده لاحقًا.</summary>
    public sealed class SourceRef
    {
        public string File = "";        // مسار ملف مستورد، أو فارغ لمصنف مفتوح
        public string Workbook = "";
        public string Sheet = "";
        public string Table = "";
        public string Address = "";     // لنطاق حدده المستخدم
        public int HeaderRow;

        /// <summary>هل هما المصدر نفسه؟ عنوان النطاق يهم فقط لما حُدد يدويًا.</summary>
        public bool Same(SourceRef o, bool ignoreWorkbook)
        {
            StringComparison c = StringComparison.OrdinalIgnoreCase;
            return string.Equals(File, o.File, c) && (ignoreWorkbook || File.Length > 0 || string.Equals(Workbook, o.Workbook, c))
                && string.Equals(Table, o.Table, c) && (Table.Length > 0 || string.Equals(Sheet, o.Sheet, c)) && string.Equals(Address, o.Address, c);
        }

        public override string ToString()
        {
            return (File.Length > 0 ? File : Workbook) + " / " + (Table.Length > 0 ? Table : Sheet) + (Address.Length > 0 ? "!" + Address : "");
        }
    }

    /// <summary>
    /// كل ما يلزم لإعادة العملية نفسها بعد تغيّر البيانات. تُحفظ داخل ورقة النتيجة،
    /// والأعمدة تُحفظ بأسمائها لا بأرقامها كي لا يضر تغيير ترتيبها.
    /// </summary>
    public sealed class Recipe
    {
        /// <summary>يفصل بين أسماء أعمدة الحقل المركب.</summary>
        public const char Plus = '\u001F';

        public static string NameOf(TableData t, int col) { return string.Join(Plus.ToString(), Array.ConvertAll(t.Parts(col), delegate(int c) { return t.Headers[c]; })); }

        /// <summary>رقم العمود من اسمه المحفوظ، أو -1 إن فُقد أحد أعمدته.</summary>
        public static int ColumnOf(TableData t, string name)
        {
            int[] cols = Array.ConvertAll(name.Split(Plus), delegate(string h) { return Array.IndexOf(t.Headers, h); });
            return Array.IndexOf(cols, -1) >= 0 ? -1 : t.Combine(cols);
        }

        public sealed class Key { public string Left, Right; public KeyKind Kind; public double Weight = 1, Tolerance; }

        public bool Dedup;
        public SourceRef First = new SourceRef(), Second = new SourceRef();
        public List<Key> Keys = new List<Key>();
        public bool AnyKey;
        public bool Fuzzy = true, UnifyArabic = true, AnyOrder, CrossScript = true;
        public double Threshold = Matcher.Balanced, AutoAccept = Matcher.DefaultAccept;
        public int MaxCandidates = 6;
        public JoinKind Join;
        public DuplicatePolicy Duplicates;
        public List<string> Columns = new List<string>();
        public bool Status = true, Report;
        public DedupMode Mode;
        public bool FillBlanks = true;

        public string Save()
        {
            StringBuilder b = new StringBuilder("SmartMerge 2\n");
            Put(b, "dedup", Dedup ? "1" : "0");
            Source(b, "first", First);
            Source(b, "second", Second);
            foreach (Key k in Keys) Put(b, "key", k.Left, k.Right, k.Kind.ToString(), N(k.Weight), N(k.Tolerance));
            Put(b, "match", Bit(Fuzzy), Bit(UnifyArabic), Bit(AnyOrder), Bit(CrossScript), N(Threshold), N(AutoAccept), N(MaxCandidates), Bit(AnyKey));
            Put(b, "join", Join.ToString(), Duplicates.ToString(), Bit(Status), Bit(Report));
            foreach (string c in Columns) Put(b, "column", c);
            Put(b, "repeats", Mode.ToString(), Bit(FillBlanks));
            return b.ToString();
        }

        /// <summary>null إذا لم يكن النص وصفة صالحة.</summary>
        public static Recipe Load(string text)
        {
            if (text == null || !text.StartsWith("SmartMerge ", StringComparison.Ordinal)) return null;
            Recipe r = new Recipe();
            try
            {
                foreach (string line in text.Split('\n'))
                {
                    string[] p = line.Split('\t');
                    for (int i = 1; i < p.Length; i++) p[i] = Uri.UnescapeDataString(p[i]);
                    switch (p[0])
                    {
                        case "dedup": r.Dedup = p[1] == "1"; break;
                        case "first": r.First = Source(p); break;
                        case "second": r.Second = Source(p); break;
                        case "key": r.Keys.Add(new Key { Left = p[1], Right = p[2], Kind = Pick<KeyKind>(p[3]), Weight = D(p[4]), Tolerance = D(p[5]) }); break;
                        case "match":
                            r.Fuzzy = p[1] == "1"; r.UnifyArabic = p[2] == "1"; r.AnyOrder = p[3] == "1"; r.CrossScript = p[4] == "1";
                            r.Threshold = D(p[5]); r.AutoAccept = D(p[6]); r.MaxCandidates = (int)D(p[7]); r.AnyKey = p[8] == "1";
                            break;
                        case "join": r.Join = Pick<JoinKind>(p[1]); r.Duplicates = Pick<DuplicatePolicy>(p[2]); r.Status = p[3] == "1"; r.Report = p[4] == "1"; break;
                        case "column": r.Columns.Add(p[1]); break;
                        case "repeats": r.Mode = Pick<DedupMode>(p[1]); r.FillBlanks = p[2] == "1"; break;
                    }
                }
            }
            catch (IndexOutOfRangeException) { return null; }
            catch (FormatException) { return null; }
            catch (ArgumentException) { return null; }
            // نتائج 2.0 حُفظت بالحد القديم (0.90) الذي كان يترك الأسماء الثلاثية دون دمج
            if (text.StartsWith("SmartMerge 1", StringComparison.Ordinal) && r.AutoAccept == .9) r.AutoAccept = Matcher.DefaultAccept;
            return r.Keys.Count == 0 ? null : r;
        }

        private static void Source(StringBuilder b, string name, SourceRef s) { Put(b, name, s.File, s.Workbook, s.Sheet, s.Table, s.Address, N(s.HeaderRow)); }

        private static SourceRef Source(string[] p)
        {
            return new SourceRef { File = p[1], Workbook = p[2], Sheet = p[3], Table = p[4], Address = p[5], HeaderRow = (int)D(p[6]) };
        }

        private static void Put(StringBuilder b, string name, params string[] values)
        {
            b.Append(name);
            foreach (string v in values)
            {
                // الأساسيات فقط: النص العربي يبقى مقروءًا داخل الملف
                b.Append('\t').Append(v.Replace("%", "%25").Replace("\t", "%09").Replace("\n", "%0A").Replace("\r", "%0D"));
            }
            b.Append('\n');
        }

        private static string Bit(bool v) { return v ? "1" : "0"; }
        private static string N(double v) { return v.ToString("R", CultureInfo.InvariantCulture); }
        private static double D(string s) { return double.Parse(s, CultureInfo.InvariantCulture); }
        private static T Pick<T>(string s) { return (T)Enum.Parse(typeof(T), s); }
    }
}
