using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SmartMerge
{
    /// <summary>
    /// نافذة الدمج. تُغلق مؤقتًا بنتيجة Retry لتحديد نطاق من الورقة أو لتبديل اللغة،
    /// ثم يعيد المستدعي فتحها (راجع Connect.OnMerge).
    /// </summary>
    public sealed class MainForm : Form
    {
        private readonly IWorkbookHost _host;
        private readonly StepBar _bar;
        private readonly Panel _body = new Panel();
        private readonly Panel _foot = new Panel();
        private readonly StepTables _tables;
        private readonly StepReview _review = new StepReview();
        private readonly StepOutput _output;
        private readonly Recipe _recipe;      // غير فارغة عند تحديث نتيجة سابقة
        private readonly Button _next, _back, _cancel;
        private readonly ProgressBar _progress = new ProgressBar();
        private readonly Label _status = Ui.Text(Ui.Body, Ui.Muted);

        private int _step;
        private MergeOptions _options;
        private Matcher _matcher;
        private MatchResult _result;          // null = تغيّرت الخيارات ويلزم إعادة المطابقة
        private DecisionStore _store;
        private CancellationTokenSource _work;
        private TableCard _picking;
        private bool _switching;

        public MainForm(IWorkbookHost host) : this(host, null) { }

        public MainForm(IWorkbookHost host, Recipe recipe)
        {
            _host = host;
            _recipe = recipe;
            _output = new StepOutput(recipe != null);
            _bar = new StepBar(delegate { SwitchLanguage(); });
            Ui.Bi(this, "الدمج الذكي", "Smart Merge");
            Font = Ui.Body;
            BackColor = Ui.Back;
            RightToLeft = Lang.Arabic ? RightToLeft.Yes : RightToLeft.No;
            AutoScaleMode = AutoScaleMode.None;     // المقاييس كلها عبر Ui.S
            StartPosition = FormStartPosition.CenterScreen;
            ShowIcon = false; ShowInTaskbar = false; MinimizeBox = false;
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min(Ui.S(1040), area.Width - Ui.S(40)), Math.Min(Ui.S(730), area.Height - Ui.S(60)));
            MinimumSize = new Size(Math.Min(Ui.S(920), area.Width), Math.Min(Ui.S(660), area.Height));

            _tables = new StepTables(host);
            _next = Ui.Btn("", "", true, delegate { Next(); });
            _back = Ui.Btn("السابق", "Back", false, delegate { Go(_step - 1); });
            _cancel = Ui.Btn("إلغاء", "Cancel", false, delegate { if (_work != null) _work.Cancel(); else Close(); });
            _foot.BackColor = Color.White;
            _foot.Controls.AddRange(new Control[] { _next, _back, _status, _progress, _cancel });
            _body.Controls.AddRange(new Control[] { _tables, _review, _output });
            Controls.AddRange(new Control[] { _body, _foot, _bar });

            _tables.Changed += delegate { _result = null; UpdateButtons(); };
            foreach (TableCard c in new TableCard[] { _tables.First, _tables.Second })
            {
                c.PickRequested += Pick;
                c.PasteRequested += Paste;
                c.ImportRequested = Import;
            }
            _review.ForgetRequested += delegate { Forget(); };
            _output.Changed += delegate { UpdateButtons(); };
            _review.Changed += delegate { UpdateButtons(); };
            LoadSources();
            Go(0);
            if (recipe != null) Shown += StartRefresh;
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (_cancel == null || ClientSize.Width < 100) return;
            int w = ClientSize.Width, top = Ui.S(56), foot = Ui.S(56), m = Ui.S(16);
            _bar.SetBounds(0, 0, w, top);
            _foot.SetBounds(0, ClientSize.Height - foot, w, foot);
            _body.SetBounds(m, top + Ui.S(14), w - 2 * m, ClientSize.Height - top - foot - Ui.S(28));
            foreach (Control c in _body.Controls) c.SetBounds(0, 0, _body.ClientSize.Width, _body.ClientSize.Height);
            int y = Ui.S(12), h = Ui.S(32);
            Ui.Place(_next, w - m - Ui.S(170), y, Ui.S(170), h);
            Ui.Place(_back, w - m - Ui.S(270), y, Ui.S(92), h);
            Ui.Place(_cancel, m, y, Ui.S(92), h);
            Ui.Place(_status, m + Ui.S(104), y, w - 2 * m - Ui.S(390), h);
            Ui.Place(_progress, m + Ui.S(204), y + Ui.S(8), w - 2 * m - Ui.S(500), Ui.S(16));
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_work != null) { _work.Cancel(); e.Cancel = true; }
            base.OnFormClosing(e);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys key)
        {
            if (key == Keys.Escape) { _cancel.PerformClick(); return true; }
            return base.ProcessCmdKey(ref msg, key);
        }

        private void LoadSources()
        {
            List<SourceInfo> list = _host.ListSources();
            _tables.First.Fill(list, list.Count > 0 ? 0 : -1);
            _tables.Second.Fill(list, list.Count > 1 ? 1 : -1);
        }

        // ---- تحديد نطاق من الورقة ----

        private void Pick(object sender, EventArgs e)
        {
            _picking = (TableCard)sender;
            DialogResult = DialogResult.Retry;
        }

        /// <summary>يُستدعى بعد إغلاق النافذة مؤقتًا، وقبل إعادة فتحها.</summary>
        public void BetweenShows()
        {
            StartPosition = FormStartPosition.Manual;      // تعود النافذة إلى مكانها لا إلى وسط الشاشة
            if (_switching) { _switching = false; ApplyLanguage(); }
            if (_picking == null) return;
            SourceInfo s = _host.PickRange(Lang.T("حدد الجدول مع صف العناوين، ثم اضغط موافق", "Select the table including its header row, then press OK"));
            if (s != null) _picking.Select(s, 0);
            _picking = null;
        }

        // ---- الاستيراد ----

        private void Import(TableCard card, string[] files)
        {
            if (files == null)
            {
                using (OpenFileDialog d = new OpenFileDialog())
                {
                    d.Title = Lang.T("اختر ملفًا أو أكثر", "Choose one or more files");
                    d.Filter = Lang.T("جداول", "Tables") + " (Excel, CSV)|*.xlsx;*.xlsm;*.xlsb;*.xls;*.csv;*.txt;*.tsv|" + Lang.T("كل الملفات", "All files") + "|*.*";
                    d.Multiselect = true;
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    files = d.FileNames;
                }
            }
            List<SourceInfo> found = new List<SourceInfo>();
            List<string> problems = new List<string>();
            UseWaitCursor = true;
            Refresh();
            foreach (string f in files)
            {
                try
                {
                    List<SourceInfo> list = _host.Import(f);
                    if (list.Count == 0) problems.Add(Lang.T("لا توجد جداول في: ", "No tables in: ") + System.IO.Path.GetFileName(f));
                    found.AddRange(list);
                }
                catch (Exception ex) { problems.Add(System.IO.Path.GetFileName(f) + ": " + ex.Message); }
            }
            UseWaitCursor = false;
            Activate();
            AddImported(card, found);
            if (problems.Count > 0) Ui.Say(this, string.Join("\n\n", problems.ToArray()), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        /// <summary>يضيف المصادر إلى القائمتين، ويختار أكبرها في البطاقة التي طلبت الاستيراد.</summary>
        private void AddImported(TableCard card, List<SourceInfo> found)
        {
            if (found.Count == 0) return;
            _tables.First.Add(found);
            _tables.Second.Add(found);
            SourceInfo biggest = found[0];
            foreach (SourceInfo s in found) if (s.Values.GetLength(0) > biggest.Values.GetLength(0)) biggest = s;
            card.Select(biggest, 0);
        }

        private int _pasted;

        private void Paste(object sender, EventArgs e)
        {
            object[,] v = null;
            try { if (Clipboard.ContainsText()) v = Delimited.Parse(Clipboard.GetText()); }
            catch (System.Runtime.InteropServices.ExternalException) { }     // الحافظة مشغولة ببرنامج آخر
            if (v == null || v.GetLength(0) < 2)
            {
                Ui.Say(this, Lang.T("انسخ جدولًا مع عناوينه أولًا، من Excel أو Word أو صفحة ويب.", "Copy a table with its headers first, from Excel, Word or a web page."), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string name = Lang.T("الحافظة ", "Clipboard ") + ++_pasted;
            SourceInfo s = new SourceInfo { KindAr = "ملصق", KindEn = "Pasted", Title = name, TableName = name, Values = v, Formats = new string[v.GetLength(1)], Ref = new SourceRef { Sheet = name } };
            AddImported((TableCard)sender, new List<SourceInfo> { s });
        }

        // ---- تحديث نتيجة سابقة ----

        private void StartRefresh(object sender, EventArgs e)
        {
            Shown -= StartRefresh;
            Refresh();
            try
            {
                _tables.SetMode(_recipe.Dedup);
                Locate(_tables.First, _recipe.First);
                if (!_recipe.Dedup) Locate(_tables.Second, _recipe.Second);
                string missing = _tables.Restore(_recipe);
                if (missing != null) throw new InvalidOperationException(Lang.T("لم أجد العمود «" + missing + "». اختر أعمدة المقارنة من جديد.", "Column \u201C" + missing + "\u201D was not found. Choose the match columns again."));
                _output.Restore(_recipe);
            }
            catch (Exception ex)
            {
                Ui.Say(this, ex.Message, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            StartMatching();
        }

        private void Locate(TableCard card, SourceRef r)
        {
            SourceInfo s = _host.Find(r);
            if (s == null) throw new InvalidOperationException(Lang.T("لم أجد المصدر: " + r + "\nافتح مصنفه أو اختره من جديد.", "Source not found: " + r + "\nOpen its workbook or choose it again."));
            card.Select(s, r.HeaderRow);
            if (card.Data == null) throw new InvalidOperationException(Lang.T("تعذرت قراءة: ", "Could not read: ") + r);
        }

        private Recipe MakeRecipe()
        {
            // ما لُصق من الحافظة لا يمكن إيجاده لاحقًا
            SourceInfo a = _tables.First.Source, b = _tables.Dedup ? a : _tables.Second.Source;
            if ((!a.IsLive && a.Ref.File.Length == 0) || (!b.IsLive && b.Ref.File.Length == 0)) return null;
            Recipe r = new Recipe
            {
                Dedup = _tables.Dedup, First = a.Ref, Second = b.Ref, Fuzzy = _options.Fuzzy, UnifyArabic = _options.UnifyArabic, AnyOrder = _options.AnyOrder,
                CrossScript = _options.CrossScript, AnyKey = _options.AnyKey, Threshold = _options.Threshold, AutoAccept = _options.AutoAccept, MaxCandidates = _options.MaxCandidates
            };
            foreach (KeyPair k in _options.Keys) r.Keys.Add(new Recipe.Key { Left = Recipe.NameOf(_tables.First.Data, k.Left), Right = Recipe.NameOf(SecondData, k.Right), Kind = k.Kind, Weight = k.Weight, Tolerance = k.Tolerance });
            _output.Save(r);
            return r;
        }

        private TableData SecondData { get { return _tables.Dedup ? _tables.First.Data : _tables.Second.Data; } }

        // ---- التنقل ----

        private void Go(int step)
        {
            _step = step;
            _bar.Current = step;
            _tables.Visible = step == 0;
            _review.Visible = step == 1;
            _output.Visible = step == 2;
            if (step == 2) FillOutput();
            if (step == 0) Ui.Bi(_next, "التالي: المطابقة", "Next: match");
            else if (step == 1) Ui.Bi(_next, "التالي: النتيجة", "Next: result");
            else if (_tables.Dedup) Ui.Bi(_next, "إنشاء النتيجة", "Create result");
            else Ui.Bi(_next, "تنفيذ الدمج", "Merge");
            _back.Visible = step > 0;
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            if (_next == null) return;
            bool busy = _work != null;
            string note = "";
            bool ok = !busy;
            if (_step == 0 && _tables.Options() == null) { ok = false; note = _tables.Dedup ? Lang.T("اختر الجدول وعمود المقارنة للمتابعة", "Choose the table and the match column to continue") : Lang.T("اختر الجدولين وعمود المقارنة للمتابعة", "Choose both tables and the match column to continue"); }
            if (_step == 1 && _result != null)
            {
                int open = 0;
                foreach (RowMatch m in _result.Matches) if (m.IsOpen) open++;
                if (open > 0) note = Lang.T("اقتراحات تنتظر قرارك: ", "Suggestions waiting for your decision: ") + Advisor.N(open);
            }
            if (_step == 2 && _output.Problem != null) ok = false;       // السبب معروض في الملخص
            _next.Enabled = ok;
            _back.Enabled = !busy;
            _body.Enabled = _bar.Language.Enabled = !busy;
            _progress.Visible = busy;
            _status.Text = busy ? Lang.T("جارٍ المطابقة…", "Matching\u2026") : note;
        }

        private void Next()
        {
            if (_step == 0) { if (_result != null) Go(1); else StartMatching(); }
            else if (_step == 1) { if (SettleOpen()) Go(2); }
            else Finish();
        }

        /// <summary>false إذا اختار المستخدم العودة إلى المراجعة.</summary>
        private bool SettleOpen()
        {
            List<RowMatch> open = _result.Matches.FindAll(delegate(RowMatch m) { return m.IsOpen; });
            if (open.Count == 0) return true;
            open.Sort(delegate(RowMatch a, RowMatch b) { return b.Chosen.Score.CompareTo(a.Chosen.Score); });
            DialogResult answer;
            using (OpenItemsForm f = new OpenItemsForm(open, _tables.Dedup)) answer = f.ShowDialog(this);
            if (answer == DialogResult.Yes) _review.AcceptOpen();
            else if (answer == DialogResult.No) foreach (RowMatch m in open) m.Decided = true;
            return answer != DialogResult.Cancel;
        }

        private void FillOutput()
        {
            _output.Fill(_tables.First.Data, SecondData, _options, _result, _tables.First.Source.IsLive);
        }

        private void StartMatching()
        {
            _options = _tables.Options();
            if (_options == null) return;
            TableData l = _tables.First.Data, r = SecondData;
            List<string> scope = new List<string>();
            foreach (KeyPair k in _options.Keys) scope.Add(l.HeaderOf(k.Left) + "=" + r.HeaderOf(k.Right) + ":" + k.Kind);
            _store = new DecisionStore(DecisionStore.DefaultPath, (_tables.Dedup ? "=" : "") + string.Join("&", scope.ToArray()));
            Matcher matcher = new Matcher(l, r, _options, _store);

            _work = new CancellationTokenSource();
            CancellationToken token = _work.Token;
            _progress.Value = 0;
            UpdateButtons();
            Action<int> report = delegate(int pct)
            {
                try { BeginInvoke((Action)delegate { if (_work != null) _progress.Value = Math.Max(_progress.Value, Math.Min(100, pct)); }); }
                catch (InvalidOperationException) { }
            };
            Task.Factory.StartNew(delegate
            {
                MatchResult result = null;
                Exception error = null;
                try { result = matcher.Run(token, report); }
                catch (OperationCanceledException) { }
                catch (AggregateException ex) { if (!token.IsCancellationRequested) error = ex.InnerException ?? ex; }
                catch (Exception ex) { error = ex; }
                BeginInvoke((Action)delegate { Matched(matcher, result, error); });
            }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }

        private void Matched(Matcher matcher, MatchResult result, Exception error)
        {
            _work = null;
            _result = result;
            _matcher = matcher;
            if (result == null)
            {
                UpdateButtons();
                if (error != null) Ui.Say(this, Lang.T("تعذرت المطابقة:\n", "Matching failed:\n") + error.Message, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            _review.Reset();
            _review.Fill(matcher, result, SecondData, Findings(), _store.CountInScope);
            bool undecided = result.Matches.Exists(delegate(RowMatch m) { return m.IsOpen; });
            Go(_recipe != null && !undecided ? 2 : 1);      // عند التحديث نتخطى المراجعة إن لم يبق ما يُراجع
        }

        private List<Finding> Findings()
        {
            return Advisor.Diagnose(_tables.First.Data, SecondData, _options, _result, _output.Kind, _output.Duplicates);
        }

        /// <summary>يبدل اللغة والاتجاه فورًا، مع بقاء الاختيارات والقرارات كما هي.</summary>
        private void SwitchLanguage()
        {
            // تغيير اتجاه نافذة مفتوحة يعيد إنشاءها من الداخل، لذلك نغلقها لحظة ونعيد فتحها
            _switching = true;
            DialogResult = DialogResult.Retry;
        }

        private void ApplyLanguage()
        {
            Lang.Arabic = !Lang.Arabic;
            Lang.Save();
            SuspendLayout();
            RightToLeft = Lang.Arabic ? RightToLeft.Yes : RightToLeft.No;
            Ui.Relabel(this);
            _tables.First.Relabeled();
            _tables.Second.Relabeled();
            _tables.RefillColumns();
            if (_result != null) _review.Relabeled(Findings());
            _output.Recount();
            ResumeLayout();
            Relayout(this);
            UpdateButtons();
            Invalidate(true);
        }

        private static void Relayout(Control c)
        {
            c.PerformLayout();
            foreach (Control child in c.Controls) Relayout(child);
        }

        private void Forget()
        {
            if (Ui.Say(this, Lang.T("هل تريد مسح القرارات المحفوظة لأعمدة الربط هذه؟ سيُعاد حساب المطابقة.", "Clear the saved decisions for these match columns? Matching will run again."), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            _store.ClearScope();
            _store.Save();
            StartMatching();
        }

        private void Finish()
        {
            Destination where = _output.Where;
            if (where == Destination.SameSheet && Ui.Say(this, Lang.T("سيُستبدل جدول النتيجة في هذه الورقة، وأي تعديل يدوي داخله سيُفقد. هل تتابع؟",
                "The result table on this sheet will be replaced, and any manual change inside it will be lost. Continue?"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            UseWaitCursor = true;
            try
            {
                Recipe recipe = where == Destination.BesideFirst ? null : MakeRecipe();
                OutputTable report = _output.BuildReport(_tables.First.Data, SecondData, _options, _matcher);
                string sheet = _host.Write(_output.Build(), report, _tables.First.Source, where, recipe == null ? null : recipe.Save());
                if (_review.Remember)
                {
                    _review.SaveDecisions(_store);
                    try { _store.Save(); } catch (System.IO.IOException) { } catch (UnauthorizedAccessException) { }
                }
                UseWaitCursor = false;
                Ui.Say(this, Lang.T("اكتملت العملية.\nالنتيجة: " + Advisor.N(_output.RowsInResult) + " صف في الورقة «" + sheet + "».", "Done.\nResult: " + Advisor.N(_output.RowsInResult) + " rows in sheet \u201C" + sheet + "\u201D.")
                    + (recipe == null ? "" : Lang.T("\nإذا تغيّرت البيانات لاحقًا فافتح هذه الورقة واضغط «تحديث النتيجة».", "\nIf the data changes later, open this sheet and press \u201CRefresh result\u201D.")), MessageBoxButtons.OK, MessageBoxIcon.Information);
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex)
            {
                UseWaitCursor = false;
                Ui.Say(this, Lang.T("تعذرت كتابة النتيجة:\n", "Could not write the result:\n") + ex.Message, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
