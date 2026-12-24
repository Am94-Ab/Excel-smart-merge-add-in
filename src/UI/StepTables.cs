using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace SmartMerge
{
    /// <summary>بطاقة اختيار جدول واحد مع معاينة.</summary>
    internal sealed class TableCard : Card
    {
        private readonly IWorkbookHost _host;
        private readonly Label _title, _hint, _info, _headerLabel;
        private readonly NumericUpDown _header;
        private readonly DataGridView _preview;
        private readonly Card _frame;
        private readonly Button _file, _pick, _paste;
        private bool _loading;

        public readonly ComboBox Sources = Ui.Combo();
        public TableData Data;
        public SourceInfo Source { get { return Sources.SelectedItem as SourceInfo; } }
        public event EventHandler Changed;
        public event EventHandler PickRequested;
        public event EventHandler PasteRequested;
        /// <summary>null يعني: افتح نافذة اختيار الملفات.</summary>
        public Action<TableCard, string[]> ImportRequested;

        public TableCard(IWorkbookHost host)
        {
            _host = host;
            _title = Ui.Text(Ui.Bold, Ui.Ink);
            _hint = Ui.Text(Ui.Body, Ui.Muted);
            _info = Ui.Text(Ui.Body, Ui.Muted);
            _headerLabel = Ui.Text("صف العناوين", "Header row", Ui.Body, Ui.Muted);
            _header = new NumericUpDown { Minimum = 1, Maximum = 50, Font = Ui.Body };
            _file = Ui.Btn("من ملف…", "From file\u2026", false, delegate { if (ImportRequested != null) ImportRequested(this, null); });
            _pick = Ui.Btn("من الورقة", "From sheet", false, delegate { if (PickRequested != null) PickRequested(this, EventArgs.Empty); });
            _paste = Ui.Btn("لصق", "Paste", false, delegate { if (PasteRequested != null) PasteRequested(this, EventArgs.Empty); });
            _preview = Ui.Grid();
            _preview.ReadOnly = true;
            _preview.TabStop = false;
            _frame = Ui.Frame(_preview);
            _preview.DefaultCellStyle.SelectionBackColor = Color.White;
            Controls.AddRange(new Control[] { _title, _hint, Sources, _file, _pick, _paste, _headerLabel, _header, _info, _frame });
            Sources.SelectedIndexChanged += delegate { if (!_loading) Reload(0); };
            _header.ValueChanged += delegate { if (!_loading) Reload((int)_header.Value); };
            AllowDrop = true;
            DragEnter += delegate(object s, DragEventArgs e) { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            DragDrop += delegate(object s, DragEventArgs e)
            {
                string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files != null && ImportRequested != null) BeginInvoke((Action)delegate { ImportRequested(this, files); });
            };
        }

        public void SetTitle(string ar, string en, string hintAr, string hintEn)
        {
            Ui.Bi(_title, ar, en); Ui.Bi(_hint, hintAr, hintEn);
            Sources.AccessibleName = en;
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (_frame == null || ClientSize.Width < Ui.S(260)) return;
            int p = Ui.S(14), w = ClientSize.Width - 2 * p, h = Ui.S(28);
            Ui.Place(_title, p, Ui.S(6), Ui.S(100), h);
            Ui.Place(_hint, p + Ui.S(104), Ui.S(6), w - Ui.S(104), h);
            Ui.Place(Sources, p, Ui.S(37), w, h);
            Ui.Place(_file, p, Ui.S(70), Ui.S(96), h);
            Ui.Place(_pick, p + Ui.S(102), Ui.S(70), Ui.S(96), h);
            Ui.Place(_paste, p + Ui.S(204), Ui.S(70), Ui.S(66), h);
            Ui.Place(_headerLabel, p + w - Ui.S(140), Ui.S(70), Ui.S(84), h);
            Ui.Place(_header, p + w - Ui.S(52), Ui.S(71), Ui.S(52), h);
            Ui.Place(_info, p, Ui.S(100), w, h);
            Ui.Place(_frame, p, Ui.S(130), w, Math.Max(10, ClientSize.Height - Ui.S(130) - p));
        }

        public void Fill(List<SourceInfo> items, int select)
        {
            _loading = true;
            Sources.Items.Clear();
            foreach (SourceInfo s in items) Sources.Items.Add(s);
            _loading = false;
            if (select >= 0 && select < items.Count) Sources.SelectedIndex = select;
            else ShowData();
        }

        public void Add(IEnumerable<SourceInfo> items) { foreach (SourceInfo s in items) if (!Sources.Items.Contains(s)) Sources.Items.Add(s); }

        public void Select(SourceInfo s, int headerRow)
        {
            if (!Sources.Items.Contains(s)) Sources.Items.Add(s);
            _loading = true;
            Sources.SelectedItem = s;
            _loading = false;
            Reload(headerRow);
        }

        private void Reload(int headerRow)
        {
            Data = null;
            SourceInfo s = Source;
            string error = null;
            if (s != null)
            {
                Cursor = Cursors.WaitCursor;
                try
                {
                    Data = _host.Load(s, ref headerRow);
                    _loading = true;
                    _header.Value = Math.Max(1, Math.Min(50, headerRow));
                }
                catch (Exception ex) { error = ex.Message; }
                finally { _loading = false; Cursor = Cursors.Default; }
            }
            ShowData();
            if (error != null) _info.Text = Lang.T("تعذرت القراءة: ", "Could not read it: ") + error;
            if (Changed != null) Changed(this, EventArgs.Empty);
        }

        public void Relabeled()
        {
            Sources.BeginUpdate();     // عناوين المصادر تتبع اللغة
            _loading = true;
            int at = Sources.SelectedIndex;
            object[] all = new object[Sources.Items.Count];
            Sources.Items.CopyTo(all, 0);
            Sources.Items.Clear();
            Sources.Items.AddRange(all);
            Sources.SelectedIndex = at;
            _loading = false;
            Sources.EndUpdate();
            ShowData();
        }

        private void ShowData()
        {
            _header.Visible = _headerLabel.Visible = Source != null && !Source.IsTable;
            _preview.Columns.Clear();
            if (Data == null)
            {
                _info.Text = Sources.Items.Count == 0 ? Lang.T("لا توجد جداول مفتوحة. استورد من ملف، أو اسحب الملف إلى هنا.", "No open tables. Import a file, or drop one here.")
                    : Lang.T("اختر جدولًا، أو اسحب ملفًا إلى هنا", "Choose a table, or drop a file here");
                return;
            }
            _info.Text = Lang.T(Advisor.N(Data.RowCount) + " صف، " + Data.ColumnCount + " عمود", Advisor.N(Data.RowCount) + " rows, " + Data.ColumnCount + " columns");
            int cols = Math.Min(Data.ColumnCount, 12);
            for (int c = 0; c < cols; c++)
            {
                DataGridViewTextBoxColumn col = new DataGridViewTextBoxColumn();
                col.HeaderText = Data.Headers[c];
                col.SortMode = DataGridViewColumnSortMode.NotSortable;
                col.AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;
                col.MinimumWidth = Ui.S(40);
                _preview.Columns.Add(col);
            }
            for (int r = 0; r < Math.Min(Data.RowCount, 8); r++)
            {
                object[] v = new object[cols];
                for (int c = 0; c < cols; c++) v[c] = Show(r, c);
                _preview.Rows.Add(v);
            }
        }

        private string Show(int r, int c)
        {
            object v = Data[r, c];
            if (Normalizer.IsError(v)) return Lang.T("#خطأ", "#error");
            string f = Data.Formats[c];
            if (v is double && f != null && f.IndexOf("yy", StringComparison.OrdinalIgnoreCase) >= 0 && (double)v > 0 && (double)v < 2958466)
                return DateTime.FromOADate((double)v).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            return Normalizer.CellText(v);
        }
    }

    /// <summary>المرحلة الأولى: الجداول وأعمدة المقارنة.</summary>
    internal sealed class StepTables : Panel
    {
        private const int MaxKeys = 5;
        private static readonly double[] Weights = { 1, 3, .5 };

        private sealed class KeyRow
        {
            public ComboBox Left = Ui.Combo(), Right = Ui.Combo(), Kind = Ui.Combo(), Weight = Ui.Combo();
            public Label Equal = Ui.Text("=", "=", Ui.Bold, Ui.Muted), Margin = Ui.Text("±", "±", Ui.Body, Ui.Muted);
            public NumericUpDown Tolerance = new NumericUpDown { Maximum = 1000000, DecimalPlaces = 0, Font = Ui.Body };
            public Button Remove;
            public Control[] All { get { return new Control[] { Left, Equal, Right, Kind, Weight, Margin, Tolerance, Remove }; } }
        }

        private readonly List<KeyRow> _rows = new List<KeyRow>();
        private readonly Button _modeMerge, _modeDedup;
        private readonly Card _keys = new Card();
        private readonly Label _keysTitle = Ui.Text("حقول المقارنة", "Match on", Ui.Bold, Ui.Ink);
        private readonly Label _keysHint = Ui.Text(Ui.Body, Ui.Muted);
        private readonly Button _addKey, _advanced, _dictionary;
        private readonly CheckBox _fuzzy = Ui.Check("طابق الكتابة المتقاربة أيضًا", "Also match similar spellings");
        private readonly ComboBox _strict = Ui.Combo();
        private readonly ComboBox _logic = Ui.Combo();      // كل الحقول معًا أو أي حقل
        private readonly MergeOptions _settings = new MergeOptions();
        private WordMap _words = WordMap.Load(WordMap.DefaultPath);
        private bool _busy;

        public readonly TableCard First, Second;
        public bool Dedup;
        public event EventHandler Changed;

        public StepTables(IWorkbookHost host)
        {
            First = new TableCard(host);
            Second = new TableCard(host);
            Second.SetTitle("الجدول الثاني", "Second table", "الذي تأخذ منه البيانات", "the one you take data from");
            First.TabIndex = 2; Second.TabIndex = 3; _keys.TabIndex = 4;
            _modeMerge = Ui.Btn("دمج جدولين", "Merge two tables", false, delegate { SetMode(false); });
            _modeDedup = Ui.Btn("كشف التكرار في جدول واحد", "Find duplicates in one table", false, delegate { SetMode(true); });
            _addKey = Ui.Btn("إضافة حقل", "Add field", false, delegate { AddRow(NextField()); LayoutAll(); Notify(); });
            _advanced = Ui.Btn("خيارات متقدمة…", "More options\u2026", false, delegate { Advanced(); });
            _dictionary = Ui.Btn("القاموس…", "Dictionary\u2026", false, delegate { Dictionary(); });
            Ui.Items(_strict, "متوازن (موصى به)", "Balanced (recommended)", "متشدد: اقتراحات أقل", "Strict: fewer suggestions", "متساهل: اقتراحات أكثر", "Loose: more suggestions", "مخصص", "Custom");
            Ui.Items(_logic, "كل الحقول معًا", "All fields together", "أي حقل يكفي", "Any one field is enough");
            _logic.SelectedIndex = 0;
            _logic.AccessibleName = "Field logic";
            _logic.SelectedIndexChanged += delegate { if (Ui.Relabeling) return; LayoutKeys(); Notify(); };
            _strict.SelectedIndex = 0;
            _strict.AccessibleName = "Strictness";
            _fuzzy.CheckedChanged += delegate { _strict.Enabled = _fuzzy.Checked; Notify(); };
            _strict.SelectedIndexChanged += delegate
            {
                if (Ui.Relabeling || _busy) return;
                double[] t = { Matcher.Balanced, Matcher.Strict, Matcher.Loose };
                if (_strict.SelectedIndex < 3) _settings.Threshold = t[_strict.SelectedIndex]; else Advanced();
                Notify();
            };
            _keys.Controls.AddRange(new Control[] { _keysTitle, _keysHint, _logic, _addKey, _fuzzy, _strict, _dictionary, _advanced });
            Controls.AddRange(new Control[] { _modeMerge, _modeDedup, First, Second, _keys });
            First.Changed += delegate { TablesChanged(); };
            Second.Changed += delegate { TablesChanged(); };
            ApplyMode();
        }

        // ---- الوضع: دمج أو كشف تكرار ----

        public void SetMode(bool dedup)
        {
            if (Dedup == dedup) return;
            Dedup = dedup;
            ApplyMode();
            TablesChanged();
        }

        private void ApplyMode()
        {
            if (Dedup) First.SetTitle("الجدول", "Table", "الذي تبحث فيه عن التكرار", "the one to check for duplicates");
            else First.SetTitle("الجدول الأول", "First table", "الذي تريد إكماله", "the one you want to complete");
            Second.Visible = !Dedup;
            foreach (Button b in new Button[] { _modeMerge, _modeDedup })
            {
                bool on = (b == _modeDedup) == Dedup;
                b.Font = on ? Ui.Bold : Ui.Body;
                b.BackColor = on ? Ui.AccentSoft : Color.White;
                b.FlatAppearance.BorderColor = on ? Ui.Accent : Ui.Line;
            }
            LayoutAll();
        }

        // ---- التخطيط ----

        protected override void OnLayout(LayoutEventArgs e) { base.OnLayout(e); LayoutAll(); }

        private void LayoutAll()
        {
            if (_advanced == null || First == null || ClientSize.Width < Ui.S(600)) return;
            int gap = Ui.S(12), top = Ui.S(44), keysH = Ui.S(86 + 34 * Math.Max(2, _rows.Count));
            int full = ClientSize.Width, w = Dedup ? full : (full - gap) / 2, h = ClientSize.Height - keysH - gap - top;
            Ui.Place(_modeMerge, 0, 0, Ui.S(170), Ui.S(34));
            Ui.Place(_modeDedup, Ui.S(176), 0, Ui.S(230), Ui.S(34));
            Ui.Place(First, 0, top, w, h);
            Ui.Place(Second, w + gap, top, full - w - gap, h);
            Ui.Place(_keys, 0, top + h + gap, full, keysH);
            LayoutKeys();
        }

        private void LayoutKeys()
        {
            int p = Ui.S(14), h = Ui.S(28), w = _keys.ClientSize.Width - 2 * p;
            Ui.Place(_keysTitle, p, Ui.S(8), Ui.S(110), h);
            bool many = _rows.Count > 1;
            Ui.Place(_logic, p + Ui.S(114), Ui.S(8), Ui.S(180), h);
            _logic.Visible = many;
            Ui.Place(_keysHint, p + Ui.S(many ? 306 : 114), Ui.S(8), w - Ui.S(many ? 430 : 238), h);
            Ui.Place(_addKey, p + w - Ui.S(110), Ui.S(8), Ui.S(110), h);
            int kind = Ui.S(126), weight = Ui.S(104), tol = Ui.S(70), pm = Ui.S(16), del = Ui.S(74), eq = Ui.S(20), g = Ui.S(6);
            int free = w - kind - weight - tol - pm - del - 5 * g;
            int col = Dedup ? free - g : (free - eq - 2 * g) / 2;
            for (int i = 0; i < _rows.Count; i++)
            {
                KeyRow r = _rows[i];
                bool margin = HasMargin(r);
                int y = Ui.S(42 + i * 34), x = p;
                Ui.Place(r.Left, x, y, col, h); x += col + g;
                r.Equal.Visible = r.Right.Visible = !Dedup;
                if (!Dedup)
                {
                    Ui.Place(r.Equal, x, y, eq, h); x += eq + g;
                    Ui.Place(r.Right, x, y, col, h); x += col + g;
                }
                Ui.Place(r.Kind, x, y, kind, h); x += kind + g;
                Ui.Place(r.Weight, x, y, weight, h); x += weight + g;
                Ui.Place(r.Margin, x, y, pm, h);
                Ui.Place(r.Tolerance, x + pm, y + 1, tol, h); x += pm + tol + g;
                Ui.Place(r.Remove, x, y - 1, del, h);
                r.Margin.Visible = r.Tolerance.Visible = margin;
                r.Remove.Visible = many;
                r.Weight.Visible = many;
                r.Weight.Enabled = _logic.SelectedIndex == 0;
            }
            int oy = _keys.ClientSize.Height - Ui.S(38);
            Ui.Place(_fuzzy, p, oy, Ui.S(220), h);
            Ui.Place(_strict, p + Ui.S(224), oy, Ui.S(190), h);
            Ui.Place(_dictionary, p + w - Ui.S(256), oy, Ui.S(120), h);
            Ui.Place(_advanced, p + w - Ui.S(130), oy, Ui.S(130), h);
        }

        private static bool HasMargin(KeyRow r) { return r.Kind.SelectedIndex == (int)KeyKind.Date || r.Kind.SelectedIndex == (int)KeyKind.Amount; }

        // ---- أعمدة المقارنة ----

        private TableData Other { get { return Dedup ? First.Data : Second.Data; } }

        private void TablesChanged()
        {
            if (_busy) return;
            while (_rows.Count > 0) RemoveRow(_rows[0]);
            if (First.Data != null && Other != null)
            {
                KeyPair k = Dedup ? Advisor.SuggestOne(First.Data) : Advisor.Suggest(First.Data, Second.Data);
                if (k == null) Ui.Bi(_keysHint, "لا يوجد عمودان متشابهان. اختر العمود المشترك.", "No similar columns found. Choose the shared column.");
                else if (Dedup) Ui.Bi(_keysHint, "العمود الذي يحدد التكرار. غيّره إن لزم.", "The column that identifies a duplicate. Change it if needed.");
                else Ui.Bi(_keysHint, "اقتُرح العمودان حسب تشابه القيم. غيّرهما إن لزم.", "Suggested from similar values. Change them if needed.");
                AddRow(k);
            }
            else if (Dedup) Ui.Bi(_keysHint, "اختر الجدول أولًا", "Choose the table first");
            else Ui.Bi(_keysHint, "اختر الجدولين أولًا", "Choose both tables first");
            LayoutAll();
            Notify();
        }

        /// <summary>«إضافة حقل» تقترح الزوج التالي في التشابه بدل صف فارغ.</summary>
        private KeyPair NextField()
        {
            if (Dedup || First.Data == null || Second.Data == null) return null;
            List<KeyPair> used = new List<KeyPair>();
            foreach (KeyRow r in _rows)
                if (r.Left.SelectedIndex >= 0 && r.Right.SelectedIndex >= 0) used.Add(new KeyPair(r.Left.SelectedIndex, r.Right.SelectedIndex, KeyKind.Text));
            return Advisor.Suggest(First.Data, Second.Data, used);
        }

        private void AddRow(KeyPair k)
        {
            if (First.Data == null || Other == null || _rows.Count >= MaxKeys) return;
            KeyRow r = new KeyRow();
            FillColumns(r.Left, First.Data);
            FillColumns(r.Right, Other);
            Ui.Items(r.Kind, "اسم شخص", "Person name", "نص عام", "General text", "رقم أو رمز", "Number or code", "هاتف", "Phone", "تاريخ", "Date", "مبلغ", "Amount");
            Ui.Items(r.Weight, "أهمية عادية", "Normal", "مهم جدًا", "Very important", "ثانوي", "Minor");
            r.Weight.SelectedIndex = 0;
            r.Left.AccessibleName = "First table column"; r.Right.AccessibleName = "Second table column"; r.Kind.AccessibleName = "Comparison type";
            r.Weight.AccessibleName = "Importance"; r.Tolerance.AccessibleName = "Tolerance";
            if (k != null)
            {
                r.Left.SelectedIndex = k.Left; r.Right.SelectedIndex = k.Right; r.Kind.SelectedIndex = (int)k.Kind;
                r.Weight.SelectedIndex = Math.Max(0, Array.IndexOf(Weights, k.Weight));
                r.Tolerance.Value = (decimal)Math.Min(1000000, k.Tolerance);
            }
            r.Equal.TextAlign = r.Margin.TextAlign = ContentAlignment.MiddleCenter;
            r.Remove = Ui.Btn("حذف", "Remove", false, delegate { RemoveRow(r); LayoutAll(); Notify(); });
            EventHandler columns = delegate
            {
                if (Ui.Relabeling || _busy) return;
                if (IsCombine(r.Left, First.Data)) { Combine(r.Left, First.Data); return; }
                if (!Dedup && IsCombine(r.Right, Other)) { Combine(r.Right, Other); return; }
                if (Dedup) r.Right.SelectedIndex = r.Left.SelectedIndex;
                if (r.Left.SelectedIndex >= 0 && r.Right.SelectedIndex >= 0)
                    r.Kind.SelectedIndex = (int)Advisor.GuessPair(First.Data, r.Left.SelectedIndex, Other, r.Right.SelectedIndex);
                Notify();
            };
            r.Left.SelectedIndexChanged += columns;
            r.Right.SelectedIndexChanged += columns;
            r.Kind.SelectedIndexChanged += delegate { if (Ui.Relabeling) return; LayoutKeys(); Notify(); };
            r.Weight.SelectedIndexChanged += delegate { Notify(); };
            r.Tolerance.ValueChanged += delegate { Notify(); };
            _rows.Add(r);
            _keys.Controls.AddRange(r.All);
        }

        // ---- الحقل المركب ----

        /// <summary>الأعمدة، ثم المركبة، ثم أمر «ضم أعمدة». ترتيبها يطابق أرقام الأعمدة في TableData.</summary>
        private static void FillColumns(ComboBox box, TableData t)
        {
            box.Items.Clear();
            for (int c = 0; c < t.ColumnCount + t.CombinedCount; c++) box.Items.Add(t.HeaderOf(c));
            if (t.ColumnCount > 1) box.Items.Add(Lang.T("ضم عدة أعمدة…", "Combine columns\u2026"));
        }

        private static bool IsCombine(ComboBox box, TableData t) { return box.SelectedIndex == t.ColumnCount + t.CombinedCount; }

        private void Combine(ComboBox box, TableData t)
        {
            int col = -1;
            using (ColumnsForm f = new ColumnsForm(t)) if (f.ShowDialog(FindForm()) == DialogResult.OK) col = t.Combine(f.Columns);
            RefillColumns();
            box.SelectedIndex = col;
        }

        /// <summary>يعيد ملء كل القوائم مع بقاء الاختيارات، بعد إضافة حقل مركب أو تبديل اللغة.</summary>
        public void RefillColumns()
        {
            _busy = true;
            foreach (KeyRow r in _rows)
            {
                int a = r.Left.SelectedIndex, b = r.Right.SelectedIndex;
                FillColumns(r.Left, First.Data); FillColumns(r.Right, Other);
                r.Left.SelectedIndex = a < r.Left.Items.Count - 1 || First.Data.ColumnCount == 1 ? a : -1;
                r.Right.SelectedIndex = b < r.Right.Items.Count - 1 || Other.ColumnCount == 1 ? b : -1;
            }
            _busy = false;
        }

        private void RemoveRow(KeyRow r)
        {
            _rows.Remove(r);
            foreach (Control c in r.All) { _keys.Controls.Remove(c); c.Dispose(); }
        }

        private void Notify()
        {
            if (Ui.Relabeling || _busy) return;
            _addKey.Enabled = _rows.Count > 0 && _rows.Count < MaxKeys;
            if (Changed != null) Changed(this, EventArgs.Empty);
        }

        // ---- الخيارات ----

        private void Advanced()
        {
            using (OptionsForm f = new OptionsForm(_settings)) if (f.ShowDialog(FindForm()) != DialogResult.OK) { ShowStrictness(); return; }
            ShowStrictness();
            Notify();
        }

        private void ShowStrictness()
        {
            _busy = true;
            double t = _settings.Threshold;
            _strict.SelectedIndex = t == Matcher.Balanced ? 0 : t == Matcher.Strict ? 1 : t == Matcher.Loose ? 2 : 3;
            _busy = false;
        }

        private void Dictionary()
        {
            using (WordsForm f = new WordsForm(_words))
            {
                if (f.ShowDialog(FindForm()) != DialogResult.OK) return;
                _words = f.Result;
            }
            try { _words.Save(WordMap.DefaultPath); }
            catch (System.IO.IOException ex) { Ui.Say(FindForm(), ex.Message, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            catch (UnauthorizedAccessException ex) { Ui.Say(FindForm(), ex.Message, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            Notify();
        }

        /// <summary>الخيارات الحالية، أو null إن كان الاختيار ناقصًا.</summary>
        public MergeOptions Options()
        {
            if (First.Data == null || Other == null || _rows.Count == 0) return null;
            MergeOptions o = new MergeOptions
            {
                AnyKey = _logic.SelectedIndex == 1 && _rows.Count > 1, Fuzzy = _fuzzy.Checked, UnifyArabic = _settings.UnifyArabic, CrossScript = _settings.CrossScript, AnyOrder = _settings.AnyOrder,
                Threshold = _settings.Threshold, AutoAccept = _settings.AutoAccept, MaxCandidates = _settings.MaxCandidates, Words = _words
            };
            foreach (KeyRow r in _rows)
            {
                if (r.Left.SelectedIndex < 0 || r.Right.SelectedIndex < 0 || r.Kind.SelectedIndex < 0) return null;
                o.Keys.Add(new KeyPair(r.Left.SelectedIndex, r.Right.SelectedIndex, (KeyKind)r.Kind.SelectedIndex)
                {
                    Weight = Weights[Math.Max(0, r.Weight.SelectedIndex)], Tolerance = HasMargin(r) ? (double)r.Tolerance.Value : 0
                });
            }
            return o;
        }

        /// <summary>يعيد إعدادات وصفة محفوظة. يعيد اسم أول عمود مفقود، أو null عند النجاح.</summary>
        public string Restore(Recipe x)
        {
            _settings.UnifyArabic = x.UnifyArabic; _settings.CrossScript = x.CrossScript; _settings.AnyOrder = x.AnyOrder;
            _settings.Threshold = x.Threshold; _settings.AutoAccept = x.AutoAccept; _settings.MaxCandidates = x.MaxCandidates;
            _busy = true;
            _fuzzy.Checked = x.Fuzzy;
            _logic.SelectedIndex = x.AnyKey ? 1 : 0;
            _busy = false;
            ShowStrictness();
            while (_rows.Count > 0) RemoveRow(_rows[0]);
            foreach (Recipe.Key k in x.Keys)
            {
                int l = Recipe.ColumnOf(First.Data, k.Left), r = Recipe.ColumnOf(Other, k.Right);
                if (l < 0 || r < 0) { TablesChanged(); return (l < 0 ? k.Left : k.Right).Replace(Recipe.Plus.ToString(), " + "); }
                AddRow(new KeyPair(l, r, k.Kind) { Weight = k.Weight, Tolerance = k.Tolerance });
            }
            Ui.Bi(_keysHint, "الإعدادات المحفوظة مع النتيجة", "Settings saved with the result");
            RefillColumns();
            LayoutAll();
            Notify();
            return null;
        }
    }
}
