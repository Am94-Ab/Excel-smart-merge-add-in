using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace SmartMerge
{
    /// <summary>المرحلة الثانية: التشخيص، ثم قبول المطابقات أو رفضها أو استبدالها.</summary>
    internal sealed class StepReview : Panel
    {
        private string[] TabNames
        {
            get
            {
                if (Self) return new string[] { Lang.T("تحتاج قرارك", "Your decision"), Lang.T("متشابهة", "Similar"), Lang.T("فريدة", "Unique"), Lang.T("مكررة", "Repeated") };
                return new string[] { Lang.T("تحتاج قرارك", "Your decision"), Lang.T("متقاربة ستُدمج", "Close, will merge"), Lang.T("بلا مطابقة", "No match"), Lang.T("متطابقة", "Same") };
            }
        }

        private bool Self { get { return _result != null && _result.Self; } }

        private readonly FindingsView _findings = new FindingsView();
        private readonly Button[] _tabs = new Button[4];
        private readonly DataGridView _grid = Ui.Grid();
        private readonly Button _all, _none;
        private readonly CheckBox _remember = Ui.Check("تذكّر قراراتي للمرة القادمة", "Remember my decisions");
        private readonly Button _forget;
        private readonly Card _side = new Card();
        private readonly Label _sideTitle = Ui.Text(Ui.Bold, Ui.Ink);
        private readonly TextBox _search = new TextBox { Font = Ui.Body };
        private readonly Label _searchLabel = Ui.Text(Ui.Body, Ui.Muted);
        private readonly ListBox _options = new ListBox { Font = Ui.Body, IntegralHeight = false, BorderStyle = BorderStyle.None, DrawMode = DrawMode.OwnerDrawFixed };
        private readonly Label _record = Ui.Text(Ui.Body, Ui.Muted);
        private readonly Button _use;
        private readonly Card _gridFrame, _optionsFrame;

        private readonly List<RowMatch>[] _lists = new List<RowMatch>[4];
        private List<RowMatch> _view = new List<RowMatch>();
        private int _tab;
        private Matcher _matcher;
        private MatchResult _result;
        private TableData _right;

        public bool Remember { get { return _remember.Checked; } }
        public event EventHandler Changed;
        public event EventHandler ForgetRequested;

        public StepReview()
        {
            for (int i = 0; i < _tabs.Length; i++)
            {
                int t = i;
                _lists[i] = new List<RowMatch>();
                _tabs[i] = Ui.Btn("", "", false, delegate { ShowTab(t); });
            }
            _all = Ui.Btn("قبول كل المعروض", "Accept all shown", false, delegate { SetAll(true); });
            _none = Ui.Btn("إلغاء قبول المعروض", "Reject all shown", false, delegate { SetAll(false); });
            _forget = Ui.Btn("مسح القرارات المحفوظة", "Clear saved decisions", false, delegate { if (ForgetRequested != null) ForgetRequested(this, EventArgs.Empty); });
            _use = Ui.Btn("استخدم المحدد", "Use selected", true, delegate { UseSelected(); });

            _grid.VirtualMode = true;
            _grid.ReadOnly = true;
            _grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "ok" });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "left" });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "right" });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "score" });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "why" });
            foreach (DataGridViewColumn c in _grid.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;
            _grid.CellValueNeeded += CellValue;
            _grid.CellFormatting += CellColor;
            _grid.CellContentClick += delegate(object s, DataGridViewCellEventArgs e) { if (e.ColumnIndex == 0 && e.RowIndex >= 0) Toggle(e.RowIndex); };
            _grid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e) { if (e.ColumnIndex > 0 && e.RowIndex >= 0) Toggle(e.RowIndex); };
            _grid.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Space && _grid.CurrentCell != null) { Toggle(_grid.CurrentCell.RowIndex); e.Handled = true; }
            };
            _grid.SelectionChanged += delegate { if (!_filling) ShowSide(); };

            _options.ItemHeight = Ui.S(26);
            _options.DrawItem += DrawOption;
            _options.SelectedIndexChanged += delegate { ShowRecord(); };
            _options.DoubleClick += delegate { UseSelected(); };
            _search.TextChanged += delegate { if (!_filling) FillOptions(); };
            _search.AccessibleName = "Search the second table";

            _gridFrame = Ui.Frame(_grid);
            _optionsFrame = Ui.Frame(_options);
            _side.Controls.AddRange(new Control[] { _sideTitle, _optionsFrame, _searchLabel, _search, _record, _use });
            _record.TextAlign = ContentAlignment.TopLeft;
            Controls.Add(_findings);
            Controls.AddRange(_tabs);
            Controls.AddRange(new Control[] { _gridFrame, _side, _all, _none, _remember, _forget });
        }

        private bool _filling;

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (_side == null || ClientSize.Width < Ui.S(600)) return;
            int w = ClientSize.Width, h = Ui.S(30), g = Ui.S(8);
            int fh = Math.Min(Ui.S(170), _findings.HeightFor(w));
            Ui.Place(_findings, 0, 0, w, fh);
            int side = Ui.S(300), gw = w - side - Ui.S(12), y = fh + Ui.S(10);
            int tw = (gw - 3 * Ui.S(6)) / 4;
            for (int i = 0; i < _tabs.Length; i++) Ui.Place(_tabs[i], i * (tw + Ui.S(6)), y, tw, Ui.S(32));
            int top = y + Ui.S(38), bottom = ClientSize.Height - h;
            Ui.Place(_gridFrame, 0, top, gw, bottom - top - g);
            Ui.Place(_side, gw + Ui.S(12), y, side, bottom - y - g);
            Ui.Place(_all, 0, bottom, Ui.S(130), h);
            Ui.Place(_none, Ui.S(138), bottom, Ui.S(140), h);
            Ui.Place(_remember, Ui.S(296), bottom, Ui.S(210), h);
            Ui.Place(_forget, w - Ui.S(170), bottom, Ui.S(170), h);

            int p = Ui.S(12), sw = side - 2 * p, sh = _side.ClientSize.Height;
            Ui.Place(_sideTitle, p, Ui.S(6), sw, Ui.S(26));
            Ui.Place(_searchLabel, p, Ui.S(32), sw, Ui.S(22));
            Ui.Place(_search, p, Ui.S(56), sw, Ui.S(26));
            int rec = Math.Max(Ui.S(90), sh * 2 / 5);
            Ui.Place(_optionsFrame, p, Ui.S(88), sw, sh - Ui.S(88) - rec - Ui.S(46));
            Ui.Place(_use, p, sh - rec - Ui.S(38), sw, Ui.S(30));
            Ui.Place(_record, p, sh - rec, sw, rec - Ui.S(8));

            int usable = gw - SystemInformation.VerticalScrollBarWidth - 4;
            int flex = usable - Ui.S(48) - Ui.S(58);
            _grid.Columns[0].Width = Ui.S(48);
            _grid.Columns[3].Width = Ui.S(58);
            _grid.Columns[1].Width = flex * 30 / 100;
            _grid.Columns[2].Width = flex * 32 / 100;
            _grid.Columns[4].Width = flex * 38 / 100;
        }

        public void Fill(Matcher matcher, MatchResult result, TableData right, List<Finding> findings, int saved)
        {
            _matcher = matcher; _result = result; _right = right;
            _forget.Visible = saved > 0;
            foreach (List<RowMatch> l in _lists) l.Clear();
            foreach (RowMatch m in result.Matches) _lists[Bucket(m)].Add(m);
            for (int i = 0; i < _lists.Length; i++)
            {
                int way = i == 1 ? 1 : -1;      // ما سيُدمج يبدأ بأضعفه، لأنه الأولى بالنظر
                _lists[i].Sort(delegate(RowMatch a, RowMatch b)
                {
                    int c = way * (a.Chosen == null ? 0 : a.Chosen.Score).CompareTo(b.Chosen == null ? 0 : b.Chosen.Score);
                    return c != 0 ? c : a.Left.Rows[0].CompareTo(b.Left.Rows[0]);
                });
            }
            int first = 0;
            while (first < _lists.Length - 1 && _lists[first].Count == 0) first++;
            _tab = first;
            Relabeled(findings);
        }

        /// <summary>يعيد رسم كل نص متغير باللغة الحالية، دون المساس بالقرارات.</summary>
        public void Relabeled(List<Finding> findings)
        {
            string[] heads = { Lang.T("قبول", "Accept"), Self ? Lang.T("القيمة", "Value") : Lang.T("الجدول الأول", "First table"), Self ? Lang.T("تشبه", "Similar to") : Lang.T("المطابقة من الجدول الثاني", "Match from second table"), Lang.T("الدرجة", "Score"), Lang.T("السبب", "Why") };
            _searchLabel.Text = Self ? Lang.T("ابحث في الجدول", "Search the table") : Lang.T("ابحث في الجدول الثاني", "Search the second table");
            for (int i = 0; i < heads.Length; i++) _grid.Columns[i].HeaderText = heads[i];
            _findings.Items = findings;
            ShowTab(_tab);
            PerformLayout();
        }

        private static int Bucket(RowMatch m)
        {
            switch (m.State)
            {
                case MatchState.Review: return 0;
                case MatchState.Confident: return 1;
                case MatchState.None: return 2;
                default: return 3;
            }
        }

        private void ShowTab(int t)
        {
            _tab = t;
            _view = _lists[t];
            _filling = true;
            _grid.RowCount = 0;
            _grid.RowCount = _view.Count;
            if (_view.Count > 0) _grid.CurrentCell = _grid[1, 0];
            _filling = false;
            UpdateTabs();
            ShowSide();
        }

        private void UpdateTabs()
        {
            for (int i = 0; i < _tabs.Length; i++)
            {
                _tabs[i].Text = TabNames[i] + " (" + Advisor.N(_lists[i].Count) + ")";
                bool on = i == _tab;
                _tabs[i].Font = on ? Ui.Bold : Ui.Body;
                _tabs[i].BackColor = on ? Ui.AccentSoft : Color.White;
                _tabs[i].FlatAppearance.BorderColor = on ? Ui.Accent : Ui.Line;
            }
            bool any = _view.Exists(delegate(RowMatch m) { return m.Chosen != null; });
            _all.Enabled = _none.Enabled = any;
        }

        private void CellValue(object sender, DataGridViewCellValueEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _view.Count) return;
            RowMatch m = _view[e.RowIndex];
            switch (e.ColumnIndex)
            {
                case 0: e.Value = m.Accepted; break;
                case 1: e.Value = m.Left.Display + (m.Left.Rows.Count > 1 ? "  \u00D7" + m.Left.Rows.Count : ""); break;
                case 2: e.Value = m.Chosen == null ? "—" : m.Chosen.Right.Display + (m.Chosen.Right.Rows.Count > 1 ? "  \u00D7" + m.Chosen.Right.Rows.Count : ""); break;
                case 3: e.Value = m.Chosen == null ? "" : Percent(m.Chosen.Score); break;
                case 4:
                    e.Value = _matcher.Explain(m);
                    break;
            }
        }

        private static string Percent(double s) { return ((int)Math.Round(s * 100)) + "%"; }

        private void CellColor(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.ColumnIndex != 3 || e.RowIndex < 0 || e.RowIndex >= _view.Count || _view[e.RowIndex].Chosen == null) return;
            e.CellStyle.ForeColor = e.CellStyle.SelectionForeColor = _view[e.RowIndex].Chosen.Score >= Matcher.ConfidentScore && !_view[e.RowIndex].Chosen.Conflict && !_view[e.RowIndex].Chosen.Mixed ? Ui.Accent : Ui.Warn;
        }

        private void Toggle(int row)
        {
            RowMatch m = _view[row];
            if (m.Chosen == null) { _search.Focus(); return; }
            m.Accepted = !m.Accepted;
            m.Decided = true;
            _touched.Add(m);
            _grid.InvalidateRow(row);
            Raise();
        }

        private void SetAll(bool on)
        {
            foreach (RowMatch m in _view)
                Decide(m, on);
            _grid.Invalidate();
            Raise();
        }

        private void Decide(RowMatch m, bool on)
        {
            if (m.Chosen == null) return;
            m.Decided = true;
            if (m.Accepted == on) return;
            m.Accepted = on;
            _touched.Add(m);
        }

        /// <summary>يقبل كل الاقتراحات التي بقيت بلا قرار، مهما كان التبويب المعروض.</summary>
        public void AcceptOpen()
        {
            foreach (RowMatch m in _result.Matches) if (m.IsOpen) Decide(m, true);
            _grid.Invalidate();
            Raise();
        }

        private void Raise() { if (Changed != null) Changed(this, EventArgs.Empty); }

        private RowMatch Current { get { return _grid.CurrentCell == null || _grid.CurrentCell.RowIndex >= _view.Count ? null : _view[_grid.CurrentCell.RowIndex]; } }

        // ---- اللوحة الجانبية ----

        private void ShowSide()
        {
            RowMatch m = Current;
            _filling = true;
            _search.Text = "";
            _filling = false;
            _sideTitle.Text = m == null ? Lang.T("البدائل", "Alternatives") : m.Left.Display;
            FillOptions();
        }

        private void FillOptions()
        {
            RowMatch m = Current;
            _options.BeginUpdate();
            _options.Items.Clear();
            if (m != null)
            {
                string q = Normalizer.Unify(_search.Text, true, false);
                if (q.Length == 0)
                {
                    foreach (Candidate c in m.Candidates) _options.Items.Add(c);
                    if (m.Chosen != null && !m.Candidates.Contains(m.Chosen)) _options.Items.Insert(0, m.Chosen);
                }
                else
                {
                    string[] words = q.Split(' ');
                    foreach (KeyGroup g in _result.RightGroups)
                    {
                        if (g == m.Left) continue;
                        string all = Normalizer.Unify(g.Display, true, false);
                        if (Array.TrueForAll(words, delegate(string w) { return all.Contains(w); })) _options.Items.Add(_matcher.CompareManually(m.Left, g));
                        if (_options.Items.Count >= 100) break;
                    }
                }
            }
            _options.EndUpdate();
            if (_options.Items.Count > 0) _options.SelectedIndex = Math.Max(0, m.Chosen == null ? 0 : _options.Items.IndexOf(m.Chosen));
            else ShowRecord();
        }

        private void DrawOption(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            Candidate c = (Candidate)_options.Items[e.Index];
            bool on = (e.State & DrawItemState.Selected) != 0;
            using (Brush b = new SolidBrush(on ? Ui.AccentSoft : Color.White)) e.Graphics.FillRectangle(b, e.Bounds);
            int pw = Ui.S(46);
            using (StringFormat f = Ui.Format(StringFormatFlags.NoWrap))
            using (Brush ink = new SolidBrush(Ui.Ink)) using (Brush muted = new SolidBrush(Ui.Muted))
            {
                f.LineAlignment = StringAlignment.Center; f.Trimming = StringTrimming.EllipsisCharacter;
                e.Graphics.DrawString(c.Right.Display, Ui.Body, ink, new RectangleF(e.Bounds.X + (Lang.Arabic ? pw : 4), e.Bounds.Y, e.Bounds.Width - pw - 4, e.Bounds.Height), f);
                f.Alignment = StringAlignment.Far;
                e.Graphics.DrawString(Percent(c.Score), Ui.Body, muted, new RectangleF(Lang.Arabic ? e.Bounds.X + 4 : e.Bounds.Right - pw - 4, e.Bounds.Y, pw, e.Bounds.Height), f);
            }
        }

        private void ShowRecord()
        {
            Candidate c = _options.SelectedItem as Candidate;
            RowMatch m = Current;
            _use.Enabled = c != null && m != null && !(m.Accepted && m.Chosen != null && m.Chosen.Right == c.Right);
            if (c == null) { _record.Text = m == null ? "" : _search.Text.Length > 0 ? Lang.T("لا نتائج لهذا البحث", "Nothing found") : Lang.T("لا توجد بدائل قريبة. ابحث بالاسم أعلاه.", "No close alternatives. Search by name above."); return; }
            StringBuilder sb = new StringBuilder();
            if (c.Right.Rows.Count > 1) sb.Append(Lang.T("مكرر في " + c.Right.Rows.Count + " صفوف. أولها:", "Repeated in " + c.Right.Rows.Count + " rows. The first:")).Append('\n');
            for (int i = 0; i < _right.ColumnCount && i < 12; i++)
            {
                string v = Normalizer.Clean(Normalizer.CellText(_right[c.Right.Rows[0], i]));
                if (v.Length > 0) sb.Append(_right.Headers[i]).Append(": ").Append(v).Append('\n');
            }
            _record.Text = sb.ToString().TrimEnd();
        }

        private void UseSelected()
        {
            Candidate c = _options.SelectedItem as Candidate;
            RowMatch m = Current;
            if (c == null || m == null) return;
            if (!m.Candidates.Contains(c)) { m.Candidates.Insert(0, c); m.Manual = true; }
            m.Chosen = c;
            m.Accepted = m.Decided = true;
            _touched.Add(m);
            _grid.InvalidateRow(_grid.CurrentCell.RowIndex);
            ShowSide();
            Raise();
        }

        // ---- القرارات ----

        private readonly HashSet<RowMatch> _touched = new HashSet<RowMatch>();

        /// <summary>يحفظ ما قرره المستخدم بنفسه فقط، لا ما قُبل تلقائيًا.</summary>
        public void SaveDecisions(DecisionStore store)
        {
            foreach (RowMatch m in _touched)
                if (!m.IsCertain) store.Set(m.Left.Memory, m.Accepted ? m.Chosen.Right.Memory : "");
        }

        public void Reset() { _touched.Clear(); }
    }
}
