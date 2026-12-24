using System;
using System.Collections.Generic;

namespace SmartMerge
{
    public enum DedupMode { AllRows, OnlyRepeated, Unique }

    /// <summary>يحوّل قرارات كشف التكرار إلى مجموعات، ثم إلى جدول نتيجة.</summary>
    public sealed class DedupBuilder
    {
        private readonly TableData _t;
        private readonly MatchResult _result;

        public DedupBuilder(TableData table, MatchResult result) { _t = table; _result = result; }

        /// <summary>مجموعات الصفوف بترتيب أول ظهور. الصف الوحيد مجموعة من صف واحد.</summary>
        public List<List<int>> Clusters()
        {
            int[] parent = new int[_t.RowCount];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;
            foreach (RowMatch m in _result.Matches)
            {
                bool self = m.Chosen != null && m.Chosen.Right == m.Left;
                if (!self || m.Accepted) foreach (int r in m.Left.Rows) Join(parent, m.Left.Rows[0], r);
                if (!self && m.Accepted && m.Chosen != null) Join(parent, m.Chosen.Right.Rows[0], m.Left.Rows[0]);
            }
            Dictionary<int, List<int>> map = new Dictionary<int, List<int>>();
            List<List<int>> all = new List<List<int>>();
            for (int r = 0; r < parent.Length; r++)
            {
                int root = Root(parent, r);
                List<int> list;
                if (!map.TryGetValue(root, out list)) { map[root] = list = new List<int>(); all.Add(list); }
                list.Add(r);
            }
            return all;
        }

        private static int Root(int[] p, int i)
        {
            while (p[i] != i) { p[i] = p[p[i]]; i = p[i]; }
            return i;
        }

        private static void Join(int[] p, int a, int b)
        {
            a = Root(p, a); b = Root(p, b);
            if (a < b) p[b] = a; else p[a] = b;
        }

        public long CountRows(DedupMode mode)
        {
            if (mode == DedupMode.AllRows) return _t.RowCount;
            long n = 0;
            foreach (List<int> c in Clusters()) if (mode == DedupMode.Unique) n++; else if (c.Count > 1) n += c.Count;
            return n;
        }

        /// <param name="fillBlanks">مع Unique: أكمل الخلايا الفارغة في الصف الباقي من مكرراته.</param>
        public OutputTable Build(DedupMode mode, bool fillBlanks)
        {
            List<List<int>> clusters = Clusters();
            int cols = _t.ColumnCount, extra = mode == DedupMode.Unique ? 1 : 2;
            OutputTable o = new OutputTable();
            o.Headers = new string[cols + extra];
            o.Formats = new string[cols + extra];
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int c = 0; c < cols; c++) { o.Headers[c] = _t.Headers[c]; o.Formats[c] = _t.Formats[c]; names.Add(_t.Headers[c]); }
            if (mode != DedupMode.Unique) o.Headers[cols] = Free(names, Lang.T("رقم المجموعة", "Group"));
            o.Headers[cols + extra - 1] = Free(names, Lang.T("عدد التكرار", "Copies"));

            o.RowCount = (int)CountRows(mode);
            o.Cells = new object[o.RowCount, cols + extra];
            int row = 0, number = 0;
            if (mode == DedupMode.AllRows)      // يبقى ترتيب الجدول كما هو
            {
                foreach (List<int> c in clusters)
                {
                    if (c.Count > 1) number++;
                    foreach (int r in c)
                    {
                        Copy(o, r, r);
                        if (c.Count > 1) o.Cells[r, cols] = (double)number;
                        o.Cells[r, cols + 1] = (double)c.Count;
                    }
                }
                return o;
            }
            foreach (List<int> c in clusters)
            {
                if (mode == DedupMode.OnlyRepeated)
                {
                    if (c.Count < 2) continue;
                    number++;
                    foreach (int r in c) { Copy(o, row, r); o.Cells[row, cols] = (double)number; o.Cells[row++, cols + 1] = (double)c.Count; }
                    continue;
                }
                int keep = Fullest(c);
                Copy(o, row, keep);
                if (fillBlanks)
                    for (int k = 0; k < cols; k++)
                        if (Blank(o.Cells[row, k]))
                            foreach (int r in c) if (!Blank(_t[r, k])) { o.Cells[row, k] = _t[r, k]; break; }
                o.Cells[row++, cols] = (double)c.Count;
            }
            return o;
        }

        /// <summary>الصف الأكمل بيانات، وعند التساوي الأول.</summary>
        private int Fullest(List<int> rows)
        {
            int best = rows[0], top = -1;
            foreach (int r in rows)
            {
                int n = 0;
                for (int c = 0; c < _t.ColumnCount; c++) if (!Blank(_t[r, c])) n++;
                if (n > top) { top = n; best = r; }
            }
            return best;
        }

        private static bool Blank(object v) { return Normalizer.Clean(Normalizer.CellText(v)).Length == 0; }

        private void Copy(OutputTable o, int to, int from) { for (int c = 0; c < _t.ColumnCount; c++) o.Cells[to, c] = _t[from, c]; }

        private static string Free(HashSet<string> names, string h)
        {
            string s = h;
            for (int i = 2; !names.Add(s); i++) s = h + " " + i;
            return s;
        }
    }
}
