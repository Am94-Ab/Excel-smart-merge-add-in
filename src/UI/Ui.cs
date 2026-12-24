using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace SmartMerge
{
    /// <summary>ألوان وخطوط ومقاييس مشتركة. كل القياسات بوحدة 96dpi وتمر عبر S.</summary>
    internal static class Ui
    {
        public static readonly Color Accent = Color.FromArgb(11, 110, 79);
        public static readonly Color AccentSoft = Color.FromArgb(228, 242, 236);
        public static readonly Color Ink = Color.FromArgb(31, 41, 51);
        public static readonly Color Muted = Color.FromArgb(90, 102, 114);
        public static readonly Color Line = Color.FromArgb(213, 219, 225);
        public static readonly Color Back = Color.FromArgb(245, 247, 248);
        public static readonly Color Warn = Color.FromArgb(166, 77, 8);
        public static readonly Color WarnSoft = Color.FromArgb(254, 245, 231);

        public static readonly Font Body = new Font("Segoe UI", 9.75f);
        public static readonly Font Bold = new Font("Segoe UI", 9.75f, FontStyle.Bold);
        public static readonly Font Title = new Font("Segoe UI", 12.5f, FontStyle.Bold);

        private static readonly float Scale = ReadScale();

        private static float ReadScale()
        {
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return Math.Max(1f, g.DpiX / 96f);
        }

        public static int S(int px) { return (int)Math.Round(px * Scale); }

        /// <summary>يضع العنصر بحسب بعده عن حافة بداية القراءة: اليمنى في العربية واليسرى في الإنجليزية.</summary>
        public static void Place(Control c, int start, int top, int width, int height)
        {
            if (c.Parent == null) return;   // التخطيط قد يُستدعى أثناء إضافة العناصر
            width = Math.Max(0, width); height = Math.Max(0, height);
            c.SetBounds(Lang.Arabic ? c.Parent.ClientSize.Width - start - width : start, top, width, height);
        }

        // ---- نصوص بلغتين ----

        private static readonly ConditionalWeakTable<Control, string[]> Texts = new ConditionalWeakTable<Control, string[]>();
        private static readonly ConditionalWeakTable<ComboBox, string[]> Lists = new ConditionalWeakTable<ComboBox, string[]>();

        /// <summary>true أثناء تبديل اللغة، كي لا تُعد تحديثات القوائم تغييرًا من المستخدم.</summary>
        public static bool Relabeling;

        /// <summary>نص ثابت بلغتين، يتبدل تلقائيًا مع Relabel.</summary>
        public static T Bi<T>(T c, string ar, string en) where T : Control
        {
            Texts.Remove(c);
            Texts.Add(c, new string[] { ar, en });
            c.Text = Lang.T(ar, en);
            return c;
        }

        /// <summary>عناصر قائمة بلغتين: عربي، إنجليزي، عربي، إنجليزي…</summary>
        public static void Items(ComboBox c, params string[] pairs)
        {
            Lists.Add(c, pairs);
            for (int i = 0; i < pairs.Length; i += 2) c.Items.Add(Lang.T(pairs[i], pairs[i + 1]));
        }

        public static void Relabel(Control root)
        {
            Relabeling = true;
            try { RelabelTree(root); } finally { Relabeling = false; }
        }

        private static void RelabelTree(Control c)
        {
            string[] t;
            if (Texts.TryGetValue(c, out t)) c.Text = Lang.T(t[0], t[1]);
            ComboBox combo = c as ComboBox;
            if (combo != null && Lists.TryGetValue(combo, out t))
            {
                int selected = combo.SelectedIndex;
                combo.Items.Clear();
                for (int i = 0; i < t.Length; i += 2) combo.Items.Add(Lang.T(t[i], t[i + 1]));
                combo.SelectedIndex = selected;
            }
            foreach (Control child in c.Controls) RelabelTree(child);
        }

        public static StringFormat Format(StringFormatFlags flags)
        {
            return new StringFormat(Lang.Arabic ? flags | StringFormatFlags.DirectionRightToLeft : flags);
        }

        public static Label Text(string ar, string en, Font font, Color color) { return Bi(Text(font, color), ar, en); }

        public static Label Text(Font font, Color color)
        {
            Label l = new Txt();
            l.Font = font; l.ForeColor = color; l.AutoSize = false; l.UseMnemonic = false;
            l.TextAlign = ContentAlignment.MiddleLeft;
            l.BackColor = Color.Transparent;
            l.AutoEllipsis = true;
            return l;
        }

        public static CheckBox Check(string ar, string en)
        {
            CheckBox c = Bi(new CheckBox(), ar, en);
            c.Checked = true; c.Font = Body; c.UseMnemonic = false;
            return c;
        }

        public static Button Btn(string ar, string en, bool primary, EventHandler click)
        {
            Button b = Bi(new Button(), ar, en);
            b.Font = primary ? Bold : Body; b.UseMnemonic = false;
            b.FlatStyle = FlatStyle.Flat;
            b.BackColor = primary ? Accent : Color.White;
            b.ForeColor = primary ? Color.White : Ink;
            b.FlatAppearance.BorderColor = primary ? Accent : Line;
            b.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(9, 92, 66) : AccentSoft;
            b.EnabledChanged += delegate { b.BackColor = !primary ? Color.White : b.Enabled ? Accent : Color.FromArgb(160, 190, 178); };
            b.Click += click;
            return b;
        }

        public static ComboBox Combo()
        {
            ComboBox c = new ComboBox();
            c.DropDownStyle = ComboBoxStyle.DropDownList;
            c.Font = Body;
            c.MaxDropDownItems = 16;
            return c;
        }

        public static DataGridView Grid()
        {
            DataGridView g = new BufferedGrid();
            g.BackgroundColor = Color.White;
            g.BorderStyle = BorderStyle.None;
            g.GridColor = Color.FromArgb(232, 236, 240);
            g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersDefaultCellStyle.BackColor = Back;
            g.ColumnHeadersDefaultCellStyle.ForeColor = Muted;
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Back;
            g.ColumnHeadersDefaultCellStyle.SelectionForeColor = Muted;
            g.ColumnHeadersDefaultCellStyle.Font = Body;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            g.ColumnHeadersHeight = S(30);
            g.RowTemplate.Height = S(28);
            g.DefaultCellStyle.Font = Body;
            g.DefaultCellStyle.ForeColor = Ink;
            g.DefaultCellStyle.SelectionBackColor = AccentSoft;
            g.DefaultCellStyle.SelectionForeColor = Ink;
            g.RowHeadersVisible = false;
            g.AllowUserToAddRows = false;
            g.AllowUserToDeleteRows = false;
            g.AllowUserToResizeRows = false;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.MultiSelect = false;
            return g;
        }

        /// <summary>إطار رفيع بلون موحد بدل الإطار الأسود الافتراضي للقوائم والجداول.</summary>
        public static Card Frame(Control inner)
        {
            Card c = new Card();
            c.Padding = new Padding(1);
            inner.Dock = DockStyle.Fill;
            c.Controls.Add(inner);
            return c;
        }

        /// <summary>نص تتبع محاذاته لغة الواجهة، بالرسم نفسه على كل الأجهزة.</summary>
        private sealed class Txt : Label
        {
            public Txt() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); }
            protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
            protected override void OnPaint(PaintEventArgs e)
            {
                bool top = TextAlign == ContentAlignment.TopLeft, center = TextAlign == ContentAlignment.MiddleCenter;
                using (StringFormat f = Format(top ? 0 : StringFormatFlags.NoWrap)) using (Brush b = new SolidBrush(ForeColor))
                {
                    f.LineAlignment = top ? StringAlignment.Near : StringAlignment.Center;
                    if (center) f.Alignment = StringAlignment.Center;
                    f.Trimming = StringTrimming.EllipsisCharacter;
                    e.Graphics.DrawString(Text, Font, b, new RectangleF(0, 0, Width, Height), f);
                }
            }
        }

        private sealed class BufferedGrid : DataGridView { public BufferedGrid() { DoubleBuffered = true; } }

        public static DialogResult Say(IWin32Window owner, string text, MessageBoxButtons buttons, MessageBoxIcon icon)
        {
            return MessageBox.Show(owner, text, Lang.T("الدمج الذكي", "Smart Merge"), buttons, icon, MessageBoxDefaultButton.Button1,
                Lang.Arabic ? MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign : 0);
        }
    }

    /// <summary>لوحة بيضاء بإطار رفيع.</summary>
    internal class Card : Panel
    {
        public Card() { BackColor = Color.White; DoubleBuffered = true; ResizeRedraw = true; }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen p = new Pen(Ui.Line)) e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        }
    }

    /// <summary>قائمة التشخيص: كل ملاحظة بلون خطورتها، والارتفاع حسب المحتوى.</summary>
    internal sealed class FindingsView : Card
    {
        private const int MaxShown = 6;
        private List<Finding> _items = new List<Finding>();

        public List<Finding> Items
        {
            set
            {
                _items = new List<Finding>(value);
                if (_items.Count == 0) _items.Add(new Finding(false, Lang.T("لا توجد مشاكل في أعمدة الربط.", "No problems in the match columns.")));
                if (_items.Count > MaxShown)
                {
                    int more = _items.Count - MaxShown + 1;
                    _items.RemoveRange(MaxShown - 1, more);
                    _items.Add(new Finding(false, Lang.T("ملاحظات أخرى: ", "More notes: ") + more));
                }
                BackColor = _items.Exists(delegate(Finding f) { return f.Warning; }) ? Ui.WarnSoft : Ui.AccentSoft;
                Invalidate();
            }
        }

        private int Icon { get { return Ui.S(34); } }

        public int HeightFor(int width)
        {
            using (Graphics g = CreateGraphics())
            {
                float y = Ui.S(16);
                foreach (Finding f in _items) y += LineHeight(g, f, width);
                return (int)Math.Ceiling(y);
            }
        }

        private float LineHeight(Graphics g, Finding f, int width)
        {
            return g.MeasureString(f.Text, Ui.Body, Math.Max(50, width - Icon - Ui.S(12))).Height + Ui.S(3);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            float y = Ui.S(8);
            using (StringFormat s = Ui.Format(0)) using (Brush warn = new SolidBrush(Ui.Warn)) using (Brush good = new SolidBrush(Ui.Accent)) using (Brush ink = new SolidBrush(Ui.Ink))
                foreach (Finding f in _items)
                {
                    float h = LineHeight(e.Graphics, f, Width), w = Width - Icon - Ui.S(12);
                    float at = Lang.Arabic ? Width - Icon : Ui.S(10);
                    e.Graphics.DrawString(f.Warning ? "\u26A0" : "\u2713", Ui.Body, f.Warning ? warn : good, new RectangleF(at, y, Ui.S(24), h), s);
                    e.Graphics.DrawString(f.Text, Ui.Body, ink, new RectangleF(Lang.Arabic ? Ui.S(12) : Icon, y, w, h), s);
                    y += h;
                }
        }
    }

    /// <summary>شريط المراحل الثلاث أعلى النافذة، ومعه زر تبديل اللغة.</summary>
    internal sealed class StepBar : Control
    {
        private int _current;
        public int Current { set { _current = value; Invalidate(); } }
        public readonly Button Language;

        public StepBar(EventHandler switchLanguage)
        {
            DoubleBuffered = true; BackColor = Color.White; ResizeRedraw = true;
            Language = Ui.Btn("English", "العربية", false, switchLanguage);
            Controls.Add(Language);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (Language != null) Ui.Place(Language, Width - Ui.S(16) - Ui.S(84), (Height - Ui.S(30)) / 2, Ui.S(84), Ui.S(30));
        }

        private RectangleF Box(int start, int top, int width, int height)
        {
            return new RectangleF(Lang.Arabic ? Width - start - width : start, top, width, height);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            string[] names = { Lang.T("الجداول", "Tables"), Lang.T("المراجعة", "Review"), Lang.T("النتيجة", "Result") };
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen line = new Pen(Ui.Line)) g.DrawLine(line, 0, Height - 1, Width, Height - 1);
            using (StringFormat near = Ui.Format(StringFormatFlags.NoWrap))
            using (StringFormat mid = new StringFormat())
            {
                near.LineAlignment = mid.LineAlignment = StringAlignment.Center;
                mid.Alignment = StringAlignment.Center;
                using (Brush ink = new SolidBrush(Ui.Ink))
                    g.DrawString(Lang.T("الدمج الذكي", "Smart Merge"), Ui.Title, ink, Box(Ui.S(16), 0, Ui.S(240), Height), near);

                int d = Ui.S(24), cell = Ui.S(120), first = Width - Ui.S(120) - cell * names.Length;
                for (int i = 0; i < names.Length; i++)
                {
                    int start = first + i * cell;
                    bool done = i < _current, now = i == _current;
                    RectangleF c = Box(start, (Height - d) / 2, d, d);
                    using (Brush b = new SolidBrush(now || done ? Ui.Accent : Color.White)) g.FillEllipse(b, c);
                    using (Pen p = new Pen(now || done ? Ui.Accent : Ui.Line, 1.5f)) g.DrawEllipse(p, c);
                    using (Brush b = new SolidBrush(now || done ? Color.White : Ui.Muted))
                        g.DrawString((i + 1).ToString(), Ui.Bold, b, new RectangleF(c.X, c.Y + 1, c.Width, c.Height), mid);
                    using (Brush b = new SolidBrush(now ? Ui.Ink : Ui.Muted))
                        g.DrawString(names[i], now ? Ui.Bold : Ui.Body, b, Box(start + d + Ui.S(6), 0, cell - d - Ui.S(6), Height), near);
                }
            }
        }
    }

    /// <summary>بطاقة اختيار كبيرة: رسم صغير مع عنوان ووصف بلغة بسيطة.</summary>
    internal abstract class Tile : RadioButton
    {
        private readonly string _ar, _en;

        protected Tile(string titleAr, string titleEn, string ar, string en)
        {
            _ar = ar; _en = en;
            Ui.Bi(this, titleAr, titleEn);
            Appearance = Appearance.Button; FlatStyle = FlatStyle.Flat; UseMnemonic = false;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected const int IconWidth = 48;
        protected static readonly Color Fill = Color.FromArgb(120, 183, 157);
        protected int X(int start, int width) { return Lang.Arabic ? Width - start - width : start; }
        protected abstract void DrawIcon(Graphics g, int start);

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Checked ? Ui.AccentSoft : Color.White);
            using (Pen p = new Pen(Checked || Focused ? Ui.Accent : Ui.Line, Checked ? 2 : 1)) g.DrawRectangle(p, 1, 1, Width - 3, Height - 3);
            DrawIcon(g, Ui.S(14));
            int text = Ui.S(14 + IconWidth + 10), w = Width - text - Ui.S(8);
            using (StringFormat f = Ui.Format(0))
            using (Brush ink = new SolidBrush(Ui.Ink)) using (Brush muted = new SolidBrush(Ui.Muted))
            {
                f.Trimming = StringTrimming.EllipsisWord;
                g.DrawString(Text, Ui.Bold, ink, new RectangleF(X(text, w), Ui.S(9), w, Ui.S(24)), f);
                g.DrawString(Lang.T(_ar, _en), Ui.Body, muted, new RectangleF(X(text, w), Ui.S(32), w, Height - Ui.S(34)), f);
            }
        }
    }

    /// <summary>نوع ربط: دائرتان متقاطعتان، والجدول الأول عند بداية القراءة.</summary>
    internal sealed class JoinTile : Tile
    {
        public readonly JoinKind Kind;

        public JoinTile(JoinKind kind, string titleAr, string titleEn, string ar, string en) : base(titleAr, titleEn, ar, en) { Kind = kind; }

        /// <summary>نصف زاوية التقاطع بين دائرتين متساويتين، بالدرجات.</summary>
        private static float Half(Rectangle l, Rectangle r) { return (float)(Math.Acos((r.X - l.X) / (double)l.Width) * 180 / Math.PI); }

        internal static GraphicsPath Lens(Rectangle l, Rectangle r)
        {
            float t = Half(l, r);
            GraphicsPath p = new GraphicsPath();
            p.AddArc(l, -t, 2 * t);
            p.AddArc(r, 180 - t, 2 * t);
            p.CloseFigure();
            return p;
        }

        private static GraphicsPath Crescent(Rectangle l, Rectangle r, bool left)
        {
            float t = Half(l, r);
            GraphicsPath p = new GraphicsPath();
            if (left) { p.AddArc(l, t, 360 - 2 * t); p.AddArc(r, 180 + t, -2 * t); }
            else { p.AddArc(r, 180 + t, 360 - 2 * t); p.AddArc(l, t, -2 * t); }
            p.CloseFigure();
            return p;
        }

        protected override void DrawIcon(Graphics g, int start)
        {
            int d = Ui.S(30), over = Ui.S(12), top = (Height - d) / 2;
            Rectangle a = new Rectangle(X(start, d), top, d, d), b = new Rectangle(X(start + d - over, d), top, d, d);
            Rectangle l = a.X < b.X ? a : b, r = a.X < b.X ? b : a;               // الأيسر ثم الأيمن على الشاشة
            bool firstOnly = Kind == JoinKind.LeftOuter || Kind == JoinKind.FullOuter || Kind == JoinKind.LeftAnti;
            bool secondOnly = Kind == JoinKind.RightOuter || Kind == JoinKind.FullOuter || Kind == JoinKind.RightAnti;
            bool both = Kind != JoinKind.LeftAnti && Kind != JoinKind.RightAnti;
            using (Brush fill = new SolidBrush(Fill))
            {
                if (firstOnly) using (GraphicsPath p = Crescent(l, r, a == l)) g.FillPath(fill, p);
                if (secondOnly) using (GraphicsPath p = Crescent(l, r, b == l)) g.FillPath(fill, p);
                if (both) using (GraphicsPath p = Lens(l, r)) g.FillPath(fill, p);
            }
            using (Pen p = new Pen(Ui.Accent, 1.4f)) { g.DrawEllipse(p, a); g.DrawEllipse(p, b); }
        }
    }

    /// <summary>نتيجة كشف التكرار: صفوف مرسومة، والأخضر منها هو المكرر.</summary>
    internal sealed class DedupTile : Tile
    {
        public readonly DedupMode Mode;

        public DedupTile(DedupMode mode, string titleAr, string titleEn, string ar, string en) : base(titleAr, titleEn, ar, en) { Mode = mode; }

        protected override void DrawIcon(Graphics g, int start)
        {
            string bars = Mode == DedupMode.AllRows ? "-++-" : Mode == DedupMode.OnlyRepeated ? "++" : "-+-";
            int w = Ui.S(IconWidth - 6), h = Ui.S(7), gap = Ui.S(4), y = (Height - bars.Length * (h + gap) + gap) / 2;
            using (Brush on = new SolidBrush(Fill)) using (Pen p = new Pen(Ui.Accent, 1.2f))
                foreach (char c in bars)
                {
                    Rectangle r = new Rectangle(X(start, w), y, w, h);
                    if (c == '+') g.FillRectangle(on, r);
                    g.DrawRectangle(p, r);
                    y += h + gap;
                }
        }
    }
}
