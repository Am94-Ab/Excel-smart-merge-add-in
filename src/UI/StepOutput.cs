using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace SmartMerge
{
    /// <summary>المرحلة الثالثة: ما الصفوف والأعمدة التي تظهر في النتيجة، وأين تُكتب.</summary>
    internal sealed class StepOutput : Panel
    {
        private readonly Label _rowsTitle = Ui.Text("أي الصفوف تريد؟", "Which rows do you want?", Ui.Bold, Ui.Ink);
        private readonly JoinTile[] _joins =
        {
            new JoinTile(JoinKind.LeftOuter, "كل الجدول الأول", "All of the first table", "مع بيانات الثاني حيث توجد مطابقة", "plus second-table data where matched"),
            new JoinTile(JoinKind.Inner, "المتطابق فقط", "Matched only", "الصفوف الموجودة في الجدولين", "rows found in both tables"),
            new JoinTile(JoinKind.FullOuter, "كل شيء", "Everything", "كل صفوف الجدولين", "all rows of both tables"),
            new JoinTile(JoinKind.LeftAnti, "الناقص من الثاني", "Missing from second", "صفوف الأول التي لا مطابقة لها", "first-table rows with no match"),
            new JoinTile(JoinKind.RightAnti, "الناقص من الأول", "Missing from first", "صفوف الثاني التي لا مطابقة لها", "second-table rows with no match"),
            new JoinTile(JoinKind.RightOuter, "كل الجدول الثاني", "All of the second table", "مع بيانات الأول حيث توجد مطابقة", "plus first-table data where matched")
        };
        private readonly DedupTile[] _repeats =
        {
            new DedupTile(DedupMode.AllRows, "كل الصفوف", "All rows", "مع رقم مجموعة لكل مكرر", "with a group number on each duplicate"),
            new DedupTile(DedupMode.OnlyRepeated, "المكرر فقط", "Duplicates only", "كل مجموعة متجاورة للمراجعة", "each group together for checking"),
            new DedupTile(DedupMode.Unique, "بلا تكرار", "Without duplicates", "الصف الأكمل من كل مجموعة", "the fullest row of each group")
        };
        private readonly Panel _joinHost = new Panel(), _repeatHost = new Panel();      // حاويتان كي تعمل كل مجموعة أزرار مستقلة

        private readonly Label _colsTitle = Ui.Text("أي الأعمدة تأخذ من الجدول الثاني؟", "Columns from the second table", Ui.Bold, Ui.Ink);
        private readonly CheckedListBox _cols = new CheckedListBox { Font = Ui.Body, CheckOnClick = true, IntegralHeight = false, BorderStyle = BorderStyle.None, BackColor = Color.White };
        private readonly Card _colsFrame;
        private readonly Button _allCols, _noCols;
        private readonly Label _dupLabel = Ui.Text("إذا تكرر المفتاح في الجدول الثاني", "If a key repeats in the second table", Ui.Body, Ui.Ink);
        private readonly ComboBox _dup = Ui.Combo();
        private readonly Label _whereLabel = Ui.Text("أين تُكتب النتيجة؟", "Where should the result go?", Ui.Body, Ui.Ink);
        private readonly ComboBox _where = Ui.Combo();
        private readonly CheckBox _status = Ui.Check("أضف عمودي «حالة المطابقة» و«درجة التطابق»", "Add \u201CMatch status\u201D and \u201CMatch score\u201D columns");
        private readonly CheckBox _report = Ui.Check("أضف ورقة تقرير بكل المرشحين وأسبابهم", "Add a report sheet with every candidate and why");
        private readonly CheckBox _fill = Ui.Check("أكمل الخلايا الفارغة من الصفوف المكررة", "Fill empty cells from the duplicate rows");
        private readonly Card _summary = new Card();
        private readonly Label _count = Ui.Text(Ui.Title, Ui.Accent);
        private readonly Label _note = Ui.Text(Ui.Body, Ui.Muted);

        private JoinBuilder _builder;
        private DedupBuilder _dedup;
        private MatchResult _result;
        private int _leftRows;
        private bool _firstIsLive;

        public long RowsInResult;
        /// <summary>سبب منع التنفيذ، أو null.</summary>
        public string Problem;
        public event EventHandler Changed;

        public StepOutput(bool refreshing)
        {
            _joins[0].Checked = _repeats[0].Checked = true;
            _report.Checked = false;
            Ui.Items(_dup, "أحضر كل الصفوف المكررة", "Bring all repeated rows", "خذ أول صف فقط", "Take the first row only");
            _dup.SelectedIndex = 0;
            _dup.AccessibleName = "If a key repeats";
            if (refreshing) Ui.Items(_where, "ورقة جديدة", "A new sheet", "مصنف جديد", "A new workbook", "أعمدة بجانب الجدول الأول", "Columns next to the first table", "تحديث الورقة نفسها", "Update this same sheet");
            else Ui.Items(_where, "ورقة جديدة", "A new sheet", "مصنف جديد", "A new workbook", "أعمدة بجانب الجدول الأول", "Columns next to the first table");
            _where.SelectedIndex = refreshing ? (int)Destination.SameSheet : 0;
            _where.AccessibleName = "Destination";
            _allCols = Ui.Btn("تحديد الكل", "Select all", false, delegate { CheckAll(true); });
            _noCols = Ui.Btn("إلغاء الكل", "Clear all", false, delegate { CheckAll(false); });
            EventHandler recount = delegate { Recount(); };
            foreach (JoinTile t in _joins) t.CheckedChanged += delegate(object s, EventArgs e) { if (((RadioButton)s).Checked) Recount(); };
            foreach (DedupTile t in _repeats) t.CheckedChanged += delegate(object s, EventArgs e) { if (((RadioButton)s).Checked) Recount(); };
            _dup.SelectedIndexChanged += recount;
            _where.SelectedIndexChanged += recount;
            _colsFrame = Ui.Frame(_cols);
            _summary.Controls.AddRange(new Control[] { _count, _note });
            _summary.BackColor = Ui.AccentSoft;
            _joinHost.Controls.AddRange(_joins);
            _repeatHost.Controls.AddRange(_repeats);
            Controls.AddRange(new Control[] { _rowsTitle, _joinHost, _repeatHost, _colsTitle, _allCols, _noCols, _colsFrame, _dupLabel, _dup, _whereLabel, _where, _status, _report, _fill, _summary });
        }

        private bool Dedup { get { return _result != null && _result.Self; } }

        protected override void OnLayout(LayoutEventArgs e) { base.OnLayout(e); LayoutAll(); }

        private void LayoutAll()
        {
            if (_summary == null || _where == null || _joinHost == null || ClientSize.Width < Ui.S(600)) return;
            int w = ClientSize.Width, g = Ui.S(10), h = Ui.S(28), tw = (w - 2 * g) / 3, th = Ui.S(74);
            Ui.Place(_rowsTitle, 0, 0, w, h);
            Ui.Place(_joinHost, 0, Ui.S(32), w, 2 * th + g);
            Ui.Place(_repeatHost, 0, Ui.S(32), w, th);
            for (int i = 0; i < _joins.Length; i++) Ui.Place(_joins[i], (i % 3) * (tw + g), (i / 3) * (th + g), tw, th);
            for (int i = 0; i < _repeats.Length; i++) Ui.Place(_repeats[i], i * (tw + g), 0, tw, th);
            _joinHost.Visible = !Dedup; _repeatHost.Visible = Dedup;
            foreach (Control c in new Control[] { _colsTitle, _allCols, _noCols, _colsFrame, _dupLabel, _dup, _status }) c.Visible = !Dedup;
            _fill.Visible = Dedup;

            int y = Ui.S(32) + (Dedup ? th : 2 * th + g) + Ui.S(14);
            int half = (w - Ui.S(20)) / 2, x = Dedup ? 0 : half + Ui.S(20);
            Ui.Place(_colsTitle, 0, y, half - Ui.S(200), h);
            Ui.Place(_noCols, half - Ui.S(95), y, Ui.S(95), h);
            Ui.Place(_allCols, half - Ui.S(198), y, Ui.S(97), h);
            Ui.Place(_colsFrame, 0, y + Ui.S(34), half, ClientSize.Height - y - Ui.S(34));

            int col = (half - g) / 2;
            Ui.Place(_dupLabel, x, y, col + g, h);
            Ui.Place(_dup, x, y + Ui.S(28), col, h);
            int wx = Dedup ? x : x + col + g;
            Ui.Place(_whereLabel, wx, y, col, h);
            Ui.Place(_where, wx, y + Ui.S(28), col, h);
            Ui.Place(_status, x, y + Ui.S(66), half, h);
            Ui.Place(_fill, x, y + Ui.S(66), half, h);
            Ui.Place(_report, x, y + Ui.S(94), half, h);
            Ui.Place(_summary, x, y + Ui.S(132), half, Ui.S(96));
            Ui.Place(_count, Ui.S(14), Ui.S(8), half - Ui.S(28), Ui.S(32));
            Ui.Place(_note, Ui.S(14), Ui.S(42), half - Ui.S(28), Ui.S(46));
            _note.TextAlign = ContentAlignment.TopLeft;
        }

        public JoinKind Kind { get { foreach (JoinTile t in _joins) if (t.Checked) return t.Kind; return JoinKind.LeftOuter; } }
        public DedupMode Mode { get { foreach (DedupTile t in _repeats) if (t.Checked) return t.Mode; return DedupMode.AllRows; } }
        public DuplicatePolicy Duplicates { get { return (DuplicatePolicy)_dup.SelectedIndex; } }
        public Destination Where { get { return (Destination)_where.SelectedIndex; } }
        public bool WantsReport { get { return _report.Checked && _report.Enabled; } }

        public void Fill(TableData left, TableData right, MergeOptions options, MatchResult result, bool firstIsLive)
        {
            _result = result;
            _firstIsLive = firstIsLive;
            _leftRows = left.RowCount;
            _builder = result.Self ? null : new JoinBuilder(left, right, result, options);
            _dedup = result.Self ? new DedupBuilder(left, result) : null;
            if (_cols.Tag != right)   // لا نفقد اختيار المستخدم عند الرجوع والتقدم
            {
                _cols.Tag = right;
                _cols.Items.Clear();
                for (int c = 0; c < right.ColumnCount; c++)
                {
                    int col = c;
                    bool key = options.Keys.Exists(delegate(KeyPair k) { return Array.IndexOf(right.Parts(k.Right), col) >= 0; });
                    _cols.Items.Add(right.Headers[c], _wanted != null ? _wanted.Contains(right.Headers[c]) : !key && !Advisor.IsSerial(right, c));
                }
                _wanted = null;
            }
            LayoutAll();
            Recount();
        }

        private void CheckAll(bool on) { for (int i = 0; i < _cols.Items.Count; i++) _cols.SetItemChecked(i, on); }

        public void Recount()
        {
            if (_result == null || Ui.Relabeling) return;
            long n = Dedup ? _dedup.CountRows(Mode) : _builder.CountRows(Kind, Duplicates);
            RowsInResult = n;
            _count.Text = Lang.T("النتيجة: " + Advisor.N(n) + " صف", "Result: " + Advisor.N(n) + " rows");
            int pending = 0;
            foreach (RowMatch m in _result.Matches) if (m.State == MatchState.Review && !m.Accepted) pending += Dedup ? 1 : m.Left.Rows.Count;

            bool grows = !Dedup && Kind == JoinKind.LeftOuter && n > _leftRows, anti = Kind == JoinKind.LeftAnti || Kind == JoinKind.RightAnti;
            string note;
            if (grows) note = Lang.T("أكثر من الجدول الأول بـ " + Advisor.N(n - _leftRows) + " بسبب المفاتيح المكررة", Advisor.N(n - _leftRows) + " more than the first table, because of repeated keys");
            else if (Dedup && Mode == DedupMode.Unique) note = Lang.T("سيُحذف من النسخة الجديدة: " + Advisor.N(_leftRows - n) + " صف مكرر", "Duplicate rows left out of the new copy: " + Advisor.N(_leftRows - n));
            else if (pending > 0) note = Lang.T("اقتراحات تركتها دون دمج: ", "Suggestions left unmerged: ") + Advisor.N(pending);
            else note = "";

            bool beside = Where == Destination.BesideFirst;
            Problem = null;
            if (n == 0) Problem = Lang.T("لا توجد صفوف في هذا الاختيار", "This choice has no rows");
            else if (n > 1048575) Problem = Lang.T("النتيجة أكبر من سعة ورقة Excel", "The result does not fit in one Excel sheet");
            else if (beside && !_firstIsLive) Problem = Lang.T("الجدول الأول مستورد من ملف. اختر ورقة جديدة.", "The first table came from a file. Choose a new sheet.");
            else if (beside && (Dedup ? Mode != DedupMode.AllRows : Kind != JoinKind.LeftOuter))
                Problem = Dedup ? Lang.T("الكتابة بجانب الجدول تعمل مع «كل الصفوف» فقط", "Writing next to the table works with \u201CAll rows\u201D only") : Lang.T("الكتابة بجانب الجدول تعمل مع «كل الجدول الأول» فقط", "Writing next to the table works with \u201CAll of the first table\u201D only");
            else if (beside && grows) Problem = Lang.T("توجد مفاتيح مكررة. اختر «خذ أول صف فقط» أو ورقة جديدة.", "Some keys repeat. Choose \u201CTake the first row only\u201D or a new sheet.");
            if (Where == Destination.SameSheet && note.Length == 0) note = Lang.T("يُستبدل جدول النتيجة الحالي، وما عدّلته داخله يدويًا يُفقد", "Replaces the current result table. Manual changes inside it are lost.");
            else if (beside && note.Length == 0) note = Lang.T("تُضاف الأعمدة الجديدة فقط، ولا تتغير أعمدتك الحالية", "Only new columns are added. Your existing columns stay as they are.");
            else if (note.Length == 0) note = Lang.T("بياناتك الأصلية لا تتغير", "Your original data stays unchanged.");
            _note.Text = Problem ?? note;
            _note.ForeColor = Problem != null || grows || pending > 0 || Where == Destination.SameSheet ? Ui.Warn : Ui.Muted;

            _dup.Enabled = _status.Enabled = !anti;
            _fill.Enabled = Mode == DedupMode.Unique;
            _report.Enabled = !beside;
            if (Changed != null) Changed(this, EventArgs.Empty);
        }

        public OutputTable Build()
        {
            if (Dedup)
            {
                OutputTable o = _dedup.Build(Mode, _fill.Checked);
                o.LeftColumns = o.Headers.Length - 2;
                return o;
            }
            int[] cols = new int[_cols.CheckedIndices.Count];
            _cols.CheckedIndices.CopyTo(cols, 0);
            return _builder.Build(Kind, Duplicates, cols, _status.Checked);
        }

        public OutputTable BuildReport(TableData left, TableData right, MergeOptions options, Matcher matcher)
        {
            return WantsReport ? new JoinBuilder(left, right, _result, options).BuildReport(matcher) : null;
        }

        // ---- الوصفة ----

        private List<string> _wanted;

        public void Save(Recipe r)
        {
            r.Join = Kind; r.Duplicates = Duplicates; r.Status = _status.Checked; r.Report = _report.Checked; r.Mode = Mode; r.FillBlanks = _fill.Checked;
            foreach (object c in _cols.CheckedItems) r.Columns.Add((string)c);
        }

        public void Restore(Recipe r)
        {
            foreach (JoinTile t in _joins) if (t.Kind == r.Join) t.Checked = true;
            foreach (DedupTile t in _repeats) if (t.Mode == r.Mode) t.Checked = true;
            _dup.SelectedIndex = (int)r.Duplicates;
            _status.Checked = r.Status; _report.Checked = r.Report; _fill.Checked = r.FillBlanks;
            _wanted = new List<string>(r.Columns);
        }
    }
}
