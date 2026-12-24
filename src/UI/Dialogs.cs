using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace SmartMerge
{
    /// <summary>نافذة صغيرة بزري موافق وإلغاء، تتبع اتجاه اللغة الحالية.</summary>
    internal abstract class SmallForm : Form
    {
        private readonly Button _ok, _cancel;

        protected SmallForm(string ar, string en, int width, int height)
        {
            Ui.Bi(this, ar, en);
            Font = Ui.Body; BackColor = Ui.Back;
            RightToLeft = Lang.Arabic ? RightToLeft.Yes : RightToLeft.No;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = MinimizeBox = ShowIcon = ShowInTaskbar = false;
            ClientSize = new Size(Ui.S(width), Ui.S(height));
            _ok = Ui.Btn("موافق", "OK", true, delegate { if (Accept()) DialogResult = DialogResult.OK; });
            _cancel = Ui.Btn("إلغاء", "Cancel", false, delegate { DialogResult = DialogResult.Cancel; });
            Controls.Add(_ok); Controls.Add(_cancel);
            CancelButton = _cancel;
        }

        protected abstract bool Accept();

        protected void PlaceButtons()
        {
            int y = ClientSize.Height - Ui.S(46), w = ClientSize.Width;
            Ui.Place(_ok, w - Ui.S(16) - Ui.S(110), y, Ui.S(110), Ui.S(32));
            Ui.Place(_cancel, w - Ui.S(16) - Ui.S(212), y, Ui.S(92), Ui.S(32));
        }
    }

    /// <summary>الخيارات المتقدمة للمطابقة.</summary>
    internal sealed class OptionsForm : SmallForm
    {
        private readonly MergeOptions _o;
        private readonly CheckBox _unify = Ui.Check("وحّد الحروف العربية (أ/ا، ة/ه، ى/ي)", "Treat Arabic letter variants as equal (أ/ا، ة/ه، ى/ي)");
        private readonly CheckBox _cross = Ui.Check("طابق الاسم العربي بالإنجليزي (محمد = Mohammed)", "Match Arabic names with English ones (محمد = Mohammed)");
        private readonly CheckBox _order = Ui.Check("اقبل اللقب في أول الاسم أو آخره", "Accept the family name first or last");
        private readonly NumericUpDown _low, _auto, _max;
        private readonly Label[] _labels =
        {
            Ui.Text("أقل درجة تظهر في المراجعة %", "Lowest score shown for review %", Ui.Body, Ui.Ink),
            Ui.Text("تُقبل تلقائيًا من درجة %", "Accept automatically from score %", Ui.Body, Ui.Ink),
            Ui.Text("عدد البدائل لكل قيمة", "Alternatives per value", Ui.Body, Ui.Ink)
        };
        private readonly Label _hint = Ui.Text("خفض درجة القبول التلقائي يزيد الأخطاء التي لن تراها.", "Lowering automatic acceptance adds mistakes you will not see.", Ui.Body, Ui.Muted);
        private readonly Button _reset;

        public OptionsForm(MergeOptions o) : base("خيارات المطابقة", "Matching options", 470, 340)
        {
            _o = o;
            _low = Number(40, 99); _auto = Number(75, 100); _max = Number(1, 20);
            _reset = Ui.Btn("استعادة الافتراضي", "Restore defaults", false, delegate { Show(new MergeOptions()); });
            Show(o);
            Controls.AddRange(new Control[] { _unify, _cross, _order, _low, _auto, _max, _hint, _reset });
            Controls.AddRange(_labels);
            int w = ClientSize.Width - Ui.S(32), x = Ui.S(16), h = Ui.S(28);
            Ui.Place(_unify, x, Ui.S(14), w, h);
            Ui.Place(_cross, x, Ui.S(46), w, h);
            Ui.Place(_order, x, Ui.S(78), w, h);
            NumericUpDown[] n = { _low, _auto, _max };
            for (int i = 0; i < 3; i++)
            {
                Ui.Place(_labels[i], x, Ui.S(122 + i * 36), w - Ui.S(90), h);
                Ui.Place(n[i], x + w - Ui.S(72), Ui.S(123 + i * 36), Ui.S(72), h);
            }
            Ui.Place(_hint, x, Ui.S(236), w, h);
            Ui.Place(_reset, x, ClientSize.Height - Ui.S(46), Ui.S(140), Ui.S(32));
            PlaceButtons();
        }

        private static NumericUpDown Number(int min, int max) { return new NumericUpDown { Minimum = min, Maximum = max, Font = Ui.Body, Value = min }; }

        private void Show(MergeOptions o)
        {
            _unify.Checked = o.UnifyArabic; _cross.Checked = o.CrossScript; _order.Checked = o.AnyOrder;
            _low.Value = Clamp(_low, o.Threshold * 100); _auto.Value = Clamp(_auto, o.AutoAccept * 100); _max.Value = Clamp(_max, o.MaxCandidates);
        }

        private static decimal Clamp(NumericUpDown n, double v) { return Math.Max(n.Minimum, Math.Min(n.Maximum, (decimal)Math.Round(v))); }

        protected override bool Accept()
        {
            _o.UnifyArabic = _unify.Checked; _o.CrossScript = _cross.Checked; _o.AnyOrder = _order.Checked;
            _o.Threshold = (double)_low.Value / 100; _o.AutoAccept = (double)_auto.Value / 100; _o.MaxCandidates = (int)_max.Value;
            return true;
        }
    }

    /// <summary>قاموس المرادفات والكلمات المهملة.</summary>
    internal sealed class WordsForm : SmallForm
    {
        private readonly DataGridView _grid = Ui.Grid();
        private readonly Label _hint = Ui.Text("تُستبدل كلمة «من» بكلمة «إلى» أثناء المقارنة فقط. اترك «إلى» فارغة لتجاهل الكلمة، مثل: شركة.",
            "\u201CFrom\u201D is read as \u201CTo\u201D during matching only. Leave \u201CTo\u201D empty to ignore a word, such as Ltd.", Ui.Body, Ui.Muted);
        private readonly Button _paste, _clear;

        public WordMap Result;

        public WordsForm(WordMap words) : base("القاموس", "Dictionary", 520, 440)
        {
            _hint.TextAlign = ContentAlignment.TopLeft;
            _grid.AllowUserToAddRows = _grid.AllowUserToDeleteRows = true;
            _grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
            _grid.MultiSelect = true;
            _grid.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = Lang.T("من", "From"), SortMode = DataGridViewColumnSortMode.NotSortable });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = Lang.T("إلى", "To"), SortMode = DataGridViewColumnSortMode.NotSortable });
            foreach (KeyValuePair<string, string> e in words.Entries) _grid.Rows.Add(e.Key, e.Value);
            _paste = Ui.Btn("لصق عمودين", "Paste two columns", false, delegate { Paste(); });
            _clear = Ui.Btn("مسح الكل", "Clear all", false, delegate { _grid.Rows.Clear(); });
            Card frame = Ui.Frame(_grid);
            Controls.AddRange(new Control[] { _hint, frame, _paste, _clear });
            int x = Ui.S(16), w = ClientSize.Width - 2 * x;
            Ui.Place(_hint, x, Ui.S(12), w, Ui.S(44));
            Ui.Place(frame, x, Ui.S(60), w, ClientSize.Height - Ui.S(122));
            Ui.Place(_paste, x, ClientSize.Height - Ui.S(46), Ui.S(130), Ui.S(32));
            Ui.Place(_clear, x + Ui.S(138), ClientSize.Height - Ui.S(46), Ui.S(92), Ui.S(32));
            foreach (DataGridViewColumn c in _grid.Columns) c.Width = (w - Ui.S(24)) / 2;
            PlaceButtons();
        }

        private void Paste()
        {
            object[,] v = Clipboard.ContainsText() ? Delimited.Parse(Clipboard.GetText()) : null;
            if (v == null) { Ui.Say(this, Lang.T("انسخ عمودين من Excel أولًا (من، إلى).", "Copy two columns from Excel first (From, To)."), MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            for (int r = 1; r <= v.GetLength(0); r++) _grid.Rows.Add(Normalizer.CellText(v[r, 1]), v.GetLength(1) > 1 ? Normalizer.CellText(v[r, 2]) : "");
        }

        protected override bool Accept()
        {
            _grid.EndEdit();
            Result = new WordMap();
            foreach (DataGridViewRow r in _grid.Rows)
                if (!r.IsNewRow) Result.Add(Convert.ToString(r.Cells[0].Value), Convert.ToString(r.Cells[1].Value));
            return true;
        }
    }

    /// <summary>ضم عدة أعمدة في حقل واحد: الاسم + الأب + اللقب.</summary>
    internal sealed class ColumnsForm : SmallForm
    {
        private readonly CheckedListBox _list = new CheckedListBox { Font = Ui.Body, CheckOnClick = true, IntegralHeight = false, BorderStyle = BorderStyle.None, BackColor = Color.White };
        private readonly Label _hint = Ui.Text("اختر الأعمدة بالترتيب الذي تُقرأ به: الاسم، ثم الأب، ثم اللقب.", "Tick the columns in reading order: first name, father, family name.", Ui.Body, Ui.Muted);
        private readonly Label _shown = Ui.Text(Ui.Bold, Ui.Accent);
        private readonly List<int> _order = new List<int>();
        private readonly TableData _table;

        public int[] Columns { get { return _order.ToArray(); } }

        public ColumnsForm(TableData t) : base("ضم أعمدة", "Combine columns", 420, 420)
        {
            _table = t;
            foreach (string h in t.Headers) _list.Items.Add(h);
            _list.ItemCheck += delegate(object s, ItemCheckEventArgs e)
            {
                _order.Remove(e.Index);
                if (e.NewValue == CheckState.Checked) _order.Add(e.Index);
                Sample();
            };
            Card frame = Ui.Frame(_list);
            Controls.AddRange(new Control[] { _hint, frame, _shown });
            int x = Ui.S(16), w = ClientSize.Width - 2 * x;
            Ui.Place(_hint, x, Ui.S(10), w, Ui.S(28));
            Ui.Place(frame, x, Ui.S(44), w, ClientSize.Height - Ui.S(136));
            Ui.Place(_shown, x, ClientSize.Height - Ui.S(84), w, Ui.S(28));
            PlaceButtons();
            Sample();
        }

        /// <summary>يعرض أول صف بعد الضم كي يتأكد المستخدم من الترتيب.</summary>
        private void Sample()
        {
            List<string> v = new List<string>();
            foreach (int c in _order) v.Add(Normalizer.Clean(Normalizer.CellText(_table[0, c])));
            _shown.Text = v.Count == 0 ? "" : Lang.T("مثال: ", "Example: ") + string.Join(" ", v.ToArray());
        }

        protected override bool Accept()
        {
            if (_order.Count >= 2) return true;
            Ui.Say(this, Lang.T("اختر عمودين على الأقل.", "Tick at least two columns."), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }
    }

    /// <summary>يسأل عن الاقتراحات التي لم تُقبل ولم تُرفض، بدل إهمالها بصمت.</summary>
    internal sealed class OpenItemsForm : Form
    {
        private const int MaxLines = 6;

        /// <summary>Yes: اقبلها كلها. No: اتركها. Cancel: العودة إلى المراجعة.</summary>
        public OpenItemsForm(List<RowMatch> open, bool dedup)
        {
            Ui.Bi(this, "اقتراحات لم تُحسم", "Undecided suggestions");
            Font = Ui.Body; BackColor = Color.White;
            RightToLeft = Lang.Arabic ? RightToLeft.Yes : RightToLeft.No;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = MinimizeBox = ShowIcon = ShowInTaskbar = false;
            int lines = Math.Min(open.Count, MaxLines) + (open.Count > MaxLines ? 1 : 0);
            ClientSize = new Size(Ui.S(600), Ui.S(150 + lines * 24));

            string n = Advisor.N(open.Count);
            Label title = Ui.Text("بقيت اقتراحات دون قرار: " + n, "Suggestions still undecided: " + n, Ui.Title, Ui.Ink);
            Label hint = dedup ? Ui.Text("هل تعدّها مكررة؟", "Treat them as duplicates?", Ui.Body, Ui.Muted) : Ui.Text("إن تركتها فستظهر في النتيجة «بلا مطابقة».", "If you leave them, they appear in the result as \u201CNo match\u201D.", Ui.Body, Ui.Muted);
            Controls.Add(title); Controls.Add(hint);
            int x = Ui.S(16), w = ClientSize.Width - 2 * x;
            Ui.Place(title, x, Ui.S(12), w, Ui.S(32));
            Ui.Place(hint, x, Ui.S(44), w, Ui.S(26));
            for (int i = 0; i < lines; i++)
            {
                bool more = i == MaxLines;
                Label name = Ui.Text(Ui.Body, Ui.Ink), score = Ui.Text(Ui.Body, Ui.Warn);
                name.Text = more ? Lang.T("وغيرها: ", "And others: ") + Advisor.N(open.Count - MaxLines) : open[i].Left.Display + (Lang.Arabic ? "  \u2190  " : "  \u2192  ") + open[i].Chosen.Right.Display;
                score.Text = more ? "" : (int)Math.Round(open[i].Chosen.Score * 100) + "%";
                Controls.Add(name); Controls.Add(score);
                Ui.Place(name, x, Ui.S(78 + i * 24), w - Ui.S(60), Ui.S(24));
                Ui.Place(score, x + w - Ui.S(56), Ui.S(78 + i * 24), Ui.S(56), Ui.S(24));
            }
            Button all = Ui.Btn(dedup ? "عدّها مكررة" : "ادمجها كلها", dedup ? "Treat as duplicates" : "Merge them all", true, delegate { DialogResult = DialogResult.Yes; });
            Button none = Ui.Btn("اتركها", "Leave them", false, delegate { DialogResult = DialogResult.No; });
            Button back = Ui.Btn("العودة إلى المراجعة", "Back to review", false, delegate { DialogResult = DialogResult.Cancel; });
            Controls.Add(all); Controls.Add(none); Controls.Add(back);
            CancelButton = back;
            int y = ClientSize.Height - Ui.S(46), h = Ui.S(32);
            Ui.Place(all, x + w - Ui.S(170), y, Ui.S(170), h);
            Ui.Place(none, x + w - Ui.S(280), y, Ui.S(102), h);
            Ui.Place(back, x, y, Ui.S(170), h);
        }
    }
}
