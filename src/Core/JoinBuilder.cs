using System;
using System.Collections.Generic;

namespace SmartMerge
{
    public sealed class OutputTable
    {
        public string[] Headers;
        public string[] Formats;
        public object[,] Cells;
        public int RowCount;
        public int ScoreColumn = -1;
        /// <summary>عدد الأعمدة الأولى المأخوذة من الجدول الأول، وما بعدها هو الجديد.</summary>
        public int LeftColumns;
    }

    /// <summary>يحوّل قرارات المطابقة إلى صفوف النتيجة حسب نوع الربط.</summary>
    public sealed class JoinBuilder
    {
        private struct Line
        {
            public int Left, Right;   // ‎-1 = لا يوجد
            public RowMatch Match;
        }

        private readonly TableData _left, _right;
        private readonly MatchResult _result;
        private readonly MergeOptions _opt;

        public JoinBuilder(TableData left, TableData right, MatchResult result, MergeOptions options)
        {
            _left = left; _right = right; _result = result; _opt = options;
        }

        public long CountRows(JoinKind kind, DuplicatePolicy dup)
        {
            long paired = 0, leftAlone = _result.BlankLeft.Count, rightAlone = _result.BlankRight.Count;
            HashSet<int> used = new HashSet<int>();
            foreach (RowMatch m in _result.Matches)
            {
                if (!m.Accepted || m.Chosen == null) { leftAlone += m.Left.Rows.Count; continue; }
                used.Add(m.Chosen.Right.Id);
                paired += (long)m.Left.Rows.Count * (dup == DuplicatePolicy.AllRows ? m.Chosen.Right.Rows.Count : 1);
            }
            foreach (KeyGroup g in _result.RightGroups) if (!used.Contains(g.Id)) rightAlone += g.Rows.Count;
            switch (kind)
            {
                case JoinKind.LeftOuter: return paired + leftAlone;
                case JoinKind.Inner: return paired;
                case JoinKind.FullOuter: return paired + leftAlone + rightAlone;
                case JoinKind.RightOuter: return paired + rightAlone;
                case JoinKind.LeftAnti: return leftAlone;
                default: return rightAlone;
            }
        }

        public OutputTable Build(JoinKind kind, DuplicatePolicy dup, int[] rightColumns, bool addStatus)
        {
            List<Line> lines = Lines(kind, dup);
            bool rightOnlyRows = kind == JoinKind.FullOuter || kind == JoinKind.RightOuter || kind == JoinKind.RightAnti;
            List<int> rc = new List<int>(rightColumns);
            if (rightOnlyRows)   // صف بلا طرف أيمن يحتاج إلى مفتاحه كي يُعرف
                for (int i = _opt.Keys.Count - 1; i >= 0; i--)
                {
                    int[] parts = _right.Parts(_opt.Keys[i].Right);
                    for (int p = parts.Length - 1; p >= 0; p--) if (!rc.Contains(parts[p])) rc.Insert(0, parts[p]);
                }
            if (kind == JoinKind.LeftAnti) rc.Clear();
            int lc = kind == JoinKind.RightAnti ? 0 : _left.ColumnCount;
            bool anti = kind == JoinKind.LeftAnti || kind == JoinKind.RightAnti;
            if (anti) addStatus = false;

            int cols = lc + rc.Count + (addStatus ? 2 : 0);
            OutputTable o = new OutputTable();
            o.Headers = new string[cols];
            o.Formats = new string[cols];
            o.RowCount = lines.Count;
            o.LeftColumns = lc;
            o.Cells = new object[lines.Count, cols];

            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int c = 0; c < lc; c++) { o.Headers[c] = Unique(names, _left.Headers[c], null); o.Formats[c] = _left.Formats[c]; }
            for (int i = 0; i < rc.Count; i++)
            {
                o.Headers[lc + i] = Unique(names, _right.Headers[rc[i]], lc > 0 ? _right.Name : null);
                o.Formats[lc + i] = _right.Formats[rc[i]];
            }
            if (addStatus)
            {
                o.ScoreColumn = cols - 1;
                o.Headers[cols - 2] = Unique(names, Lang.T("حالة المطابقة", "Match status"), null);
                o.Headers[cols - 1] = Unique(names, Lang.T("درجة التطابق", "Match score"), null);
                o.Formats[cols - 1] = "0%";
            }

            for (int r = 0; r < lines.Count; r++)
            {
                Line x = lines[r];
                if (x.Left >= 0) for (int c = 0; c < lc; c++) o.Cells[r, c] = _left[x.Left, c];
                if (x.Right >= 0) for (int i = 0; i < rc.Count; i++) o.Cells[r, lc + i] = _right[x.Right, rc[i]];
                bool paired = x.Left >= 0 && x.Right >= 0;
                if (!addStatus) continue;
                o.Cells[r, cols - 2] = paired ? StatusText(x.Match) : x.Left >= 0 ? Lang.T("بلا مطابقة", "No match") : Lang.T("في الجدول الثاني فقط", "Second table only");
                if (paired) o.Cells[r, cols - 1] = Math.Round(x.Match.Chosen.Score, 2);
            }
            return o;
        }

        /// <summary>سجل كل ما ليس تطابقًا مؤكدًا: كل مرشح ودرجته وسببه وقرارك.</summary>
        public OutputTable BuildReport(Matcher matcher)
        {
            List<object[]> rows = new List<object[]>();
            foreach (RowMatch m in _result.Matches)
            {
                if (m.IsCertain) continue;
                if (m.Candidates.Count == 0 && !_result.Self) rows.Add(new object[] { m.Left.Display, (double)m.Left.Rows.Count, null, null, null, Lang.T("بلا مرشح", "No candidate"), matcher.Explain(m) });
                for (int i = 0; i < m.Candidates.Count; i++)
                {
                    Candidate c = m.Candidates[i];
                    bool chosen = m.Accepted && m.Chosen == c;
                    rows.Add(new object[] { m.Left.Display, (double)m.Left.Rows.Count, c.Right.Display, (double)(i + 1), Math.Round(c.Score, 2),
                        chosen ? Lang.T("مقبول", "Accepted") : Lang.T("غير مقبول", "Not accepted"), m.Chosen == c ? matcher.Explain(m) : matcher.Why(m.Left, c) });
                }
            }
            OutputTable o = new OutputTable();
            o.Headers = new string[] { Lang.T("القيمة", "Value"), Lang.T("عدد صفوفها", "Rows"), Lang.T("المرشح", "Candidate"), Lang.T("الترتيب", "Rank"), Lang.T("الدرجة", "Score"), Lang.T("القرار", "Decision"), Lang.T("السبب", "Why") };
            o.Formats = new string[] { null, null, null, null, "0%", null, null };
            o.ScoreColumn = 4;
            o.RowCount = rows.Count;
            o.Cells = new object[rows.Count, 7];
            for (int r = 0; r < rows.Count; r++) for (int c = 0; c < 7; c++) o.Cells[r, c] = rows[r][c];
            return o;
        }

        public static string StatusText(RowMatch m)
        {
            int n = m.Chosen.Right.Rows.Count;
            return Kind(m) + (n > 1 ? Lang.T("، مكرر ×", ", repeated ×") + n : "");
        }

        private static string Kind(RowMatch m)
        {
            if (m.State == MatchState.Exact) return Lang.T("تامة", "Exact");
            if (m.State == MatchState.Unified) return Lang.T("كتابة مختلفة", "Written differently");
            if (m.Manual) return Lang.T("اختيار يدوي", "Chosen by hand");
            if (m.FromMemory) return Lang.T("قرار سابق", "Earlier decision");
            return !m.Decided ? Lang.T("متقاربة", "Close") : Lang.T("متقاربة (وافقت عليها)", "Close (you approved)");
        }

        private List<Line> Lines(JoinKind kind, DuplicatePolicy dup)
        {
            RowMatch[] byRow = new RowMatch[_left.RowCount];
            HashSet<int> used = new HashSet<int>();
            foreach (RowMatch m in _result.Matches)
                if (m.Accepted && m.Chosen != null)
                {
                    foreach (int r in m.Left.Rows) byRow[r] = m;
                    used.Add(m.Chosen.Right.Id);
                }

            List<Line> lines = new List<Line>();
            bool pairs = kind != JoinKind.LeftAnti && kind != JoinKind.RightAnti;
            bool leftAlone = kind == JoinKind.LeftOuter || kind == JoinKind.FullOuter || kind == JoinKind.LeftAnti;
            bool rightAlone = kind == JoinKind.RightOuter || kind == JoinKind.FullOuter || kind == JoinKind.RightAnti;
            if (kind != JoinKind.RightAnti)
                for (int r = 0; r < byRow.Length; r++)
                {
                    RowMatch m = byRow[r];
                    if (m == null) { if (leftAlone) lines.Add(new Line { Left = r, Right = -1 }); continue; }
                    if (!pairs) continue;
                    foreach (int q in m.Chosen.Right.Rows)
                    {
                        lines.Add(new Line { Left = r, Right = q, Match = m });
                        if (dup == DuplicatePolicy.FirstRow) break;
                    }
                }
            if (rightAlone)
            {
                List<int> rest = new List<int>(_result.BlankRight);
                foreach (KeyGroup g in _result.RightGroups) if (!used.Contains(g.Id)) rest.AddRange(g.Rows);
                rest.Sort();
                foreach (int q in rest) lines.Add(new Line { Left = -1, Right = q });
            }
            return lines;
        }

        private static string Unique(HashSet<string> names, string header, string suffix)
        {
            string h = string.IsNullOrEmpty(header) ? Lang.T("عمود", "Column") : header;
            if (names.Add(h)) return h;
            if (!string.IsNullOrEmpty(suffix) && names.Add(h + " (" + suffix + ")")) return h + " (" + suffix + ")";
            for (int i = 2; ; i++) if (names.Add(h + " " + i)) return h + " " + i;
        }
    }
}
