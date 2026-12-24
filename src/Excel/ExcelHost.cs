using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;

namespace SmartMerge
{
    /// <summary>القراءة من Excel والكتابة إليه. تعمل على خيط الواجهة فقط.</summary>
    internal sealed class ExcelHost : IWorkbookHost
    {
        private const int SheetVisible = -1;
        private const int MacrosOff = 3;            // msoAutomationSecurityForceDisable
        private readonly object _app;
        private object _result;                     // ورقة النتيجة التي نحدّثها

        public ExcelHost(object app) { _app = app; }

        // ---- المصادر ----

        public List<SourceInfo> ListSources()
        {
            object books = Com.Get(_app, "Workbooks");
            int count = Com.Int(books, "Count");
            object activeBook = Com.Get(_app, "ActiveWorkbook"), activeSheet = Com.Get(_app, "ActiveSheet");
            string bookName = activeBook == null ? "" : Com.Str(activeBook, "Name");
            string sheetName = activeSheet == null ? "" : Com.Str(activeSheet, "Name");

            List<SourceInfo> here = new List<SourceInfo>(), book = new List<SourceInfo>(), others = new List<SourceInfo>();
            for (int b = 1; b <= count; b++)
            {
                object wb = Com.Get(books, "Item", b);
                string wbName = Com.Str(wb, "Name");
                if (!HasVisibleWindow(wb)) continue;
                object sheets = Com.Get(wb, "Worksheets");
                int n = Com.Int(sheets, "Count");
                for (int i = 1; i <= n; i++)
                {
                    object ws = Com.Get(sheets, "Item", i);
                    if (Com.Int(ws, "Visible") != SheetVisible) continue;
                    string name = Com.Str(ws, "Name");
                    bool active = wbName == bookName;
                    List<SourceInfo> target = active && name == sheetName ? here : active ? book : others;
                    AddSheet(target, ws, name, wbName, active ? "" : " \u2014 " + wbName);
                }
            }
            here.AddRange(book);
            here.AddRange(others);
            return here;
        }

        private static bool HasVisibleWindow(object wb)
        {
            object windows = Com.Get(wb, "Windows");
            int n = Com.Int(windows, "Count");
            for (int i = 1; i <= n; i++) if (Com.Bool(Com.Get(windows, "Item", i), "Visible")) return true;
            return false;
        }

        private static void AddSheet(List<SourceInfo> list, object ws, string name, string book, string suffix)
        {
            object tables = Com.Get(ws, "ListObjects");
            int n = Com.Int(tables, "Count");
            for (int i = 1; i <= n; i++)
            {
                object lo = Com.Get(tables, "Item", i);
                string t = Com.Str(lo, "Name");
                list.Add(new SourceInfo { KindAr = "جدول", KindEn = "Table", Title = t + " (" + name + ")" + suffix, TableName = n == 1 ? name : t, IsTable = true, Handle = lo,
                    Ref = new SourceRef { Workbook = book, Sheet = name, Table = t } });
            }
            if (n > 0) return;
            object used = Com.Get(ws, "UsedRange");
            if (Com.Int(Com.Get(used, "Rows"), "Count") < 2) return;   // صف واحد لا يصنع جدولًا
            list.Add(new SourceInfo { KindAr = "ورقة", KindEn = "Sheet", Title = name + suffix, TableName = name, Handle = used, Ref = new SourceRef { Workbook = book, Sheet = name } });
        }

        public SourceInfo PickRange(string prompt)
        {
            object m = Com.Missing;
            object r = Com.Get(_app, "InputBox", prompt, Lang.T("الدمج الذكي", "Smart Merge"), m, m, m, m, m, 8);
            return r == null || r is bool ? null : FromRange(r);
        }

        private static SourceInfo FromRange(object r)
        {
            object ws = Com.Get(r, "Worksheet");
            string name = Com.Str(ws, "Name"), address = Convert.ToString(Com.Get(r, "Address", false, false), CultureInfo.InvariantCulture);
            return new SourceInfo { KindAr = "نطاق", KindEn = "Range", Title = name + "!" + address, TableName = name, Handle = r,
                Ref = new SourceRef { Workbook = Com.Str(Com.Get(ws, "Parent"), "Name"), Sheet = name, Address = address } };
        }

        /// <summary>مصدر محفوظ في وصفة تحديث، أو null إن لم يعد موجودًا.</summary>
        public SourceInfo Find(SourceRef wanted)
        {
            List<SourceInfo> all = wanted.File.Length > 0 ? Import(wanted.File) : ListSources();
            foreach (bool anyBook in new bool[] { false, true })      // المصنف قد يُحفظ باسم جديد
                foreach (SourceInfo s in all)
                {
                    if (wanted.Address.Length == 0) { if (s.Ref.Same(wanted, anyBook)) return s; continue; }
                    if (!string.Equals(s.Ref.Sheet, wanted.Sheet, StringComparison.OrdinalIgnoreCase) || (!anyBook && !string.Equals(s.Ref.Workbook, wanted.Workbook, StringComparison.OrdinalIgnoreCase))) continue;
                    object ws = Com.Get(s.IsTable ? Com.Get(s.Handle, "Range") : s.Handle, "Worksheet");
                    return FromRange(Com.Get(ws, "Range", wanted.Address));
                }
            return null;
        }

        // ---- الاستيراد من ملف ----

        private static readonly string[] TextFiles = { ".csv", ".txt", ".tsv" };

        public List<SourceInfo> Import(string path)
        {
            if (!File.Exists(path)) throw new FileNotFoundException(Lang.T("الملف غير موجود: ", "File not found: ") + path);
            string file = Path.GetFileName(path);
            if (Array.IndexOf(TextFiles, Path.GetExtension(path).ToLowerInvariant()) >= 0)
            {
                object[,] v = Delimited.Parse(Delimited.Decode(ReadShared(path)));
                List<SourceInfo> one = new List<SourceInfo>();
                if (v != null && v.GetLength(0) > 1)
                    one.Add(new SourceInfo { KindAr = "ملف", KindEn = "File", Title = file, TableName = Path.GetFileNameWithoutExtension(path), Values = v, Formats = new string[v.GetLength(1)],
                        Ref = new SourceRef { File = path } });
                return one;
            }

            // نفتح نسخة مؤقتة: يعمل حتى لو كان الملف مفتوحًا عند غيرك أو كان مصنف بالاسم نفسه مفتوحًا
            string temp = Path.Combine(Path.GetTempPath(), "SmartMerge-" + Guid.NewGuid().ToString("N") + Path.GetExtension(path));
            File.WriteAllBytes(temp, ReadShared(path));
            object active = Com.Get(_app, "ActiveWorkbook"), wb = null;
            bool events = Com.Bool(_app, "EnableEvents"), alerts = Com.Bool(_app, "DisplayAlerts");
            int security = Com.Int(_app, "AutomationSecurity");
            Com.Set(_app, "ScreenUpdating", false);
            Com.Set(_app, "EnableEvents", false);
            Com.Set(_app, "DisplayAlerts", false);
            Com.Set(_app, "AutomationSecurity", MacrosOff);
            try
            {
                object m = Com.Missing;
                // كلمة مرور وهمية: يتجاهلها الملف العادي، والمحمي يعطي خطأً بدل نافذة تنتظر خلف الواجهة
                try { wb = Com.Get(Com.Get(_app, "Workbooks"), "Open", temp, 0, true, m, "-", "-", true, m, m, false, false, m, false); }
                catch (COMException ex)
                {
                    throw new InvalidOperationException(Lang.T("تعذر فتح «" + file + "». إن كان محميًا بكلمة مرور فافتحه في Excel أولًا ثم اختره من القائمة.\n",
                        "Could not open \u201C" + file + "\u201D. If it has a password, open it in Excel first, then choose it from the list.\n") + ex.Message);
                }
                List<SourceInfo> list = new List<SourceInfo>();
                object sheets = Com.Get(wb, "Worksheets");
                int n = Com.Int(sheets, "Count");
                for (int i = 1; i <= n; i++)
                {
                    object ws = Com.Get(sheets, "Item", i);
                    if (Com.Int(ws, "Visible") == SheetVisible) AddSheet(list, ws, Com.Str(ws, "Name"), "", " \u2014 " + file);
                }
                foreach (SourceInfo s in list) Freeze(s, path);
                return list;
            }
            finally
            {
                if (wb != null) Com.Get(wb, "Close", false);
                Com.Set(_app, "AutomationSecurity", security);
                Com.Set(_app, "EnableEvents", events);
                Com.Set(_app, "DisplayAlerts", alerts);
                if (active != null) Com.Get(active, "Activate");
                Com.Set(_app, "ScreenUpdating", true);
                try { File.Delete(temp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        private static byte[] ReadShared(string path)
        {
            using (FileStream f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                byte[] b = new byte[f.Length];
                int at = 0, n;
                while (at < b.Length && (n = f.Read(b, at, b.Length - at)) > 0) at += n;
                return b;
            }
        }

        /// <summary>ينقل البيانات إلى الذاكرة لأن الملف سيُغلق.</summary>
        private static void Freeze(SourceInfo s, string path)
        {
            object body = s.Handle;
            if (s.IsTable)
            {
                body = Com.Get(s.Handle, "DataBodyRange");
                s.Heads = Headers(s.Handle, body);
            }
            s.Values = body == null ? new object[0, s.Heads.Length] : Values(body);
            s.Formats = new string[s.Values.GetLength(1)];
            if (body != null)
            {
                object cells = Com.Get(body, "Cells");
                TableData t = new TableData("", s.Formats, s.Values, 0, s.Values.GetLength(0));
                for (int c = 0; c < s.Formats.Length; c++) s.Formats[c] = Format(t, c, cells, 0);
            }
            s.Handle = null;
            s.Ref.File = path;
            s.Ref.Workbook = "";
        }

        // ---- القراءة ----

        public TableData Load(SourceInfo s, ref int headerRow)
        {
            object body = null;
            object[,] values = s.Values;
            string[] heads = s.Heads;
            if (s.IsTable) headerRow = 1;
            if (s.IsLive)
            {
                if (s.IsTable)
                {
                    body = Com.Get(s.Handle, "DataBodyRange");          // دون صف المجموع
                    if (body != null) heads = Headers(s.Handle, body);
                }
                else
                {
                    body = Com.Get(Com.Get(s.Handle, "Areas"), "Item", 1);
                    body = Com.Get(_app, "Intersect", body, Com.Get(Com.Get(body, "Worksheet"), "UsedRange"));  // المستخدم قد يحدد أعمدة كاملة
                }
                if (body != null) values = Values(body);
            }
            if (values == null || values.GetLength(0) == 0) throw new InvalidOperationException(Lang.T("لا توجد بيانات هنا", "There is no data here"));

            TableData t = s.IsTable ? new TableData(s.TableName, heads, values, 0, values.GetLength(0)) : RangeReader.Parse(s.TableName, values, ref headerRow);
            if (t.RowCount == 0) throw new InvalidOperationException(Lang.T("لا توجد صفوف بيانات تحت العناوين", "There are no data rows under the headers"));
            object cells = body == null ? null : Com.Get(body, "Cells");
            int offset = s.IsTable ? 0 : headerRow;
            for (int c = 0; c < t.ColumnCount; c++) t.Formats[c] = body == null ? s.Formats[c] : Format(t, c, cells, offset);
            s.Body = body;
            s.Ref.HeaderRow = headerRow;
            return t;
        }

        private static string[] Headers(object table, object body)
        {
            object head = Com.Get(table, "HeaderRowRange");
            object[,] h = head == null ? null : Values(head);
            string[] names = new string[h != null ? h.GetLength(1) : body == null ? 0 : Values(body).GetLength(1)];
            for (int c = 0; c < names.Length; c++) names[c] = h == null ? Lang.T("عمود ", "Column ") + (c + 1) : Normalizer.CellText(h[1, c + 1]);
            return names;
        }

        /// <summary>تنسيق العمود من أول خلية رقمية فيه، كي تبقى التواريخ تواريخ في النتيجة.</summary>
        private static string Format(TableData t, int col, object cells, int offset)
        {
            int text = -1;
            for (int r = 0; r < t.RowCount; r++)
            {
                object v = t[r, col];
                if (v is double) return Com.Get(Com.Get(cells, "Item", offset + r + 1, col + 1), "NumberFormat") as string;
                if (text < 0 && v is string) text = r;
            }
            if (text < 0) return null;
            string f = Com.Get(Com.Get(cells, "Item", offset + text + 1, col + 1), "NumberFormat") as string;
            return f == "@" ? f : null;
        }

        /// <summary>Value2 يعيد قيمة مفردة إذا كان النطاق خلية واحدة.</summary>
        private static object[,] Values(object range)
        {
            object v = Com.Get(range, "Value2");
            object[,] a = v as object[,];
            if (a != null) return a;
            a = (object[,])Array.CreateInstance(typeof(object), new int[] { 1, 1 }, new int[] { 1, 1 });
            a[1, 1] = v;
            return a;
        }

        // ---- وصفة التحديث: خاصية مخفية في ورقة النتيجة ----

        private const string RecipeName = "SmartMerge";

        public string ReadRecipe()
        {
            _result = Com.Get(_app, "ActiveSheet");
            object p = _result == null ? null : RecipeProperty(_result);
            return p == null ? null : Com.Get(p, "Value") as string;
        }

        private static object RecipeProperty(object ws)
        {
            object all;
            try { all = Com.Get(ws, "CustomProperties"); }
            catch (Exception) { return null; }          // ورقة مخطط بياني
            int n = Com.Int(all, "Count");
            for (int i = 1; i <= n; i++) { object p = Com.Get(all, "Item", i); if (Com.Str(p, "Name") == RecipeName) return p; }
            return null;
        }

        private static void SaveRecipe(object ws, string recipe)
        {
            object p = RecipeProperty(ws);
            if (p != null) Com.Set(p, "Value", recipe);
            else Com.Get(Com.Get(ws, "CustomProperties"), "Add", RecipeName, recipe);
        }

        // ---- الكتابة ----

        public string Write(OutputTable t, OutputTable report, SourceInfo near, Destination where, string recipe)
        {
            Com.Set(_app, "ScreenUpdating", false);
            try
            {
                switch (where)
                {
                    case Destination.BesideFirst: return WriteBeside(t, near);
                    case Destination.SameSheet: return Rewrite(t, report, recipe);
                    default: return WriteSheet(t, report, near, where == Destination.NewWorkbook, recipe);
                }
            }
            finally { Com.Set(_app, "ScreenUpdating", true); }
        }

        private string WriteSheet(OutputTable t, OutputTable report, SourceInfo near, bool newBook, string recipe)
        {
            object source = !near.IsLive ? Com.Get(_app, "ActiveSheet") : near.IsTable ? Com.Get(near.Handle, "Parent") : Com.Get(near.Handle, "Worksheet");
            bool rtl = source == null ? Lang.Arabic : Com.Bool(source, "DisplayRightToLeft");
            object wb = newBook || source == null ? Com.Get(Com.Get(_app, "Workbooks"), "Add") : Com.Get(source, "Parent");
            CheckUnlocked(wb);

            object ws = null, second = null;
            try
            {
                bool first = newBook || source == null;
                ws = first ? Com.Get(Com.Get(wb, "Worksheets"), "Item", 1) : AddSheetAfterLast(wb);
                Com.Set(ws, "Name", UniqueName(Com.Get(wb, "Sheets"), Lang.T("دمج", "Merged")));
                Com.Set(ws, "DisplayRightToLeft", rtl);
                Fill(ws, t, 1, 1);
                second = AddReport(wb, report, rtl);
                if (recipe != null) SaveRecipe(ws, recipe);
                Com.Get(ws, "Activate");
                return Com.Str(ws, "Name");
            }
            catch
            {
                if (newBook) { Com.Get(wb, "Close", false); throw; }
                if (second != null) Discard(second);
                if (ws != null) Discard(ws);
                throw;
            }
        }

        private static object AddSheetAfterLast(object wb)
        {
            object sheets = Com.Get(wb, "Sheets");
            return Com.Get(Com.Get(wb, "Worksheets"), "Add", Com.Missing, Com.Get(sheets, "Item", Com.Int(sheets, "Count")));
        }

        private object AddReport(object wb, OutputTable report, bool rtl)
        {
            if (report == null || report.RowCount == 0) return null;
            object ws = AddSheetAfterLast(wb);
            try
            {
                Com.Set(ws, "Name", UniqueName(Com.Get(wb, "Sheets"), Lang.T("تقرير المطابقة", "Match report")));
                Com.Set(ws, "DisplayRightToLeft", rtl);
                Fill(ws, report, 1, 1);
                return ws;
            }
            catch { Discard(ws); throw; }
        }

        private static void CheckUnlocked(object wb)
        {
            if (Com.Bool(wb, "ProtectStructure"))
                throw new InvalidOperationException(Lang.T("المصنف محمي ولا يسمح بإضافة أوراق. ألغِ حماية المصنف ثم أعد المحاولة.", "The workbook is protected and cannot take new sheets. Unprotect it and try again."));
        }

        /// <summary>تحديث: يستبدل الجدول في ورقة النتيجة ولا يمس ما حوله. عند الفشل تعود القيم القديمة.</summary>
        private string Rewrite(OutputTable t, OutputTable report, string recipe)
        {
            object ws = _result, wb = Com.Get(ws, "Parent");
            if (report != null) CheckUnlocked(wb);
            object tables = Com.Get(ws, "ListObjects");
            object[,] old = null;
            int top = 1, left = 1;
            if (Com.Int(tables, "Count") > 0)
            {
                object lo = Com.Get(tables, "Item", 1), range = Com.Get(lo, "Range");
                old = Values(range);
                top = Com.Int(range, "Row"); left = Com.Int(range, "Column");
                Com.Get(lo, "Delete");
                Com.Get(range, "Clear");
            }
            try
            {
                if (Filled(Block(ws, top, left, top + t.RowCount, left + t.Headers.Length - 1)))
                    throw new InvalidOperationException(Lang.T("النتيجة الجديدة أكبر، وتوجد بيانات أخرى في مكانها على الورقة. اختر ورقة جديدة.", "The new result is larger and other data is in its way on this sheet. Choose a new sheet."));
                Fill(ws, t, top, left);
            }
            catch
            {
                if (old != null)
                {
                    object[,] safe = new object[old.GetLength(0), old.GetLength(1)];
                    for (int r = 0; r < safe.GetLength(0); r++)
                        for (int c = 0; c < safe.GetLength(1); c++) safe[r, c] = ForExcel(old[old.GetLowerBound(0) + r, old.GetLowerBound(1) + c]);
                    Com.Set(Block(ws, top, left, top + safe.GetLength(0) - 1, left + safe.GetLength(1) - 1), "Value2", safe);
                }
                throw;
            }
            AddReport(wb, report, Com.Bool(ws, "DisplayRightToLeft"));
            if (recipe != null) SaveRecipe(ws, recipe);
            Com.Get(ws, "Activate");
            return Com.Str(ws, "Name");
        }

        /// <summary>يضيف الأعمدة الجديدة فقط بجانب الجدول الأول مباشرة، بشرط أن يكون المكان فارغًا.</summary>
        private string WriteBeside(OutputTable t, SourceInfo s)
        {
            object ws = Com.Get(s.Body, "Worksheet");
            if (Com.Bool(ws, "FilterMode")) throw new InvalidOperationException(Lang.T("الجدول الأول مُصفّى. ألغِ التصفية ثم أعد المحاولة.", "The first table is filtered. Clear the filter and try again."));
            if (Com.Bool(ws, "ProtectContents")) throw new InvalidOperationException(Lang.T("الورقة محمية. ألغِ حمايتها أو اختر ورقة جديدة.", "The sheet is protected. Unprotect it or choose a new sheet."));

            int extra = t.Headers.Length - t.LeftColumns;
            int top = Com.Int(s.Body, "Row") + (s.IsTable ? -1 : s.Ref.HeaderRow - 1);
            int left = Com.Int(s.Body, "Column") + t.LeftColumns;
            object target = Block(ws, top, left, top + t.RowCount, left + extra - 1);
            if (Filled(target))
                throw new InvalidOperationException(Lang.T("الأعمدة المجاورة للجدول الأول ليست فارغة. أفرغها أو اختر ورقة جديدة.", "The columns next to the first table are not empty. Clear them or choose a new sheet."));

            OutputTable o = new OutputTable { RowCount = t.RowCount, Headers = new string[extra], Formats = new string[extra], Cells = new object[t.RowCount, extra], ScoreColumn = t.ScoreColumn < 0 ? -1 : t.ScoreColumn - t.LeftColumns };
            for (int c = 0; c < extra; c++)
            {
                o.Headers[c] = t.Headers[t.LeftColumns + c]; o.Formats[c] = t.Formats[t.LeftColumns + c];
                for (int r = 0; r < t.RowCount; r++) o.Cells[r, c] = t.Cells[r, t.LeftColumns + c];
            }
            try { WriteCells(ws, o, top, left); }
            catch { Com.Get(target, "Clear"); throw; }

            try
            {
                if (s.IsTable)      // نوسّع الجدول الرسمي ليشمل الأعمدة الجديدة
                {
                    bool totals = Com.Bool(s.Handle, "ShowTotals");
                    if (totals) Com.Set(s.Handle, "ShowTotals", false);
                    Com.Get(s.Handle, "Resize", Block(ws, top, Com.Int(s.Body, "Column"), top + t.RowCount, left + extra - 1));
                    if (totals) Com.Set(s.Handle, "ShowTotals", true);
                }
                Decorate(ws, o, top, left, false);
            }
            catch (COMException) { }        // البيانات كُتبت، والتنسيق تحسين فقط
            Com.Get(ws, "Activate");
            return Com.Str(ws, "Name");
        }

        private bool Filled(object range)
        {
            return Convert.ToDouble(Com.Get(Com.Get(_app, "WorksheetFunction"), "CountA", range), CultureInfo.InvariantCulture) > 0;
        }

        /// <summary>لا نترك ورقة ناقصة إذا فشلت الكتابة.</summary>
        private void Discard(object ws)
        {
            try
            {
                Com.Set(_app, "DisplayAlerts", false);
                Com.Get(ws, "Delete");
            }
            catch (COMException) { }
            finally { Com.Set(_app, "DisplayAlerts", true); }
        }

        private static void Fill(object ws, OutputTable t, int top, int left)
        {
            WriteCells(ws, t, top, left);
            try { Decorate(ws, t, top, left, true); }
            catch (COMException) { }        // البيانات كُتبت كاملة، ولا نضيّعها بسبب تنسيق
        }

        private static void WriteCells(object ws, OutputTable t, int top, int left)
        {
            int cols = t.Headers.Length, rows = t.RowCount;
            bool[] asText = new bool[cols];
            for (int c = 0; c < cols && rows > 0; c++)
            {
                string f = t.Formats[c];
                asText[c] = f == "@" && OnlyText(t, c);
                if (string.IsNullOrEmpty(f) || f == "General" || (f == "@" && !asText[c])) continue;
                Com.Set(Block(ws, top + 1, left + c, top + rows, left + c), "NumberFormat", f);
            }

            object[,] head = new object[1, cols];
            for (int c = 0; c < cols; c++) head[0, c] = SafeText(t.Headers[c]);
            Com.Set(Block(ws, top, left, top, left + cols - 1), "Value2", head);

            int step = Math.Max(1, 200000 / cols);
            for (int from = 0; from < rows; from += step)
            {
                int n = Math.Min(step, rows - from);
                object[,] part = new object[n, cols];
                for (int r = 0; r < n; r++)
                    for (int c = 0; c < cols; c++) part[r, c] = asText[c] ? t.Cells[from + r, c] : ForExcel(t.Cells[from + r, c]);
                Com.Set(Block(ws, top + 1 + from, left, top + from + n, left + cols - 1), "Value2", part);
            }
        }

        private static void Decorate(object ws, OutputTable t, int top, int left, bool makeTable)
        {
            int cols = t.Headers.Length, rows = t.RowCount;
            if (makeTable)
            {
                object lo = Com.Get(Com.Get(ws, "ListObjects"), "Add", 1, Block(ws, top, left, top + rows, left + cols - 1), Com.Missing, 1);
                Com.Set(lo, "TableStyle", "TableStyleLight9");
            }
            if (t.ScoreColumn >= 0 && rows > 0)
            {
                // الدرجة بين 1% و99.5%: مطابقة غير تامة، تُظلَّل كي تُراجع. الكسور تُكتب قسمةً لأن الفاصلة العشرية تختلف بين الأجهزة.
                object rules = Com.Get(Block(ws, top + 1, left + t.ScoreColumn, top + rows, left + t.ScoreColumn), "FormatConditions");
                object rule = Com.Get(rules, "Add", 1, 1, "=1/100", "=199/200");
                Com.Set(Com.Get(rule, "Interior"), "Color", 0x9CE6FF);
            }

            object sample = Com.Get(Block(ws, top, left, top + Math.Min(rows, 1000), left + cols - 1), "Columns");
            Com.Get(sample, "AutoFit");
            for (int c = 1; c <= cols; c++)
            {
                object column = Com.Get(sample, "Item", c);
                if (Convert.ToDouble(Com.Get(column, "ColumnWidth"), CultureInfo.InvariantCulture) > 60) Com.Set(column, "ColumnWidth", 60);
            }
        }

        private static object Block(object ws, int r1, int c1, int r2, int c2)
        {
            object cells = Com.Get(ws, "Cells");
            return Com.Get(ws, "Range", Com.Get(cells, "Item", r1, c1), Com.Get(cells, "Item", r2, c2));
        }

        private static string UniqueName(object sheets, string name)
        {
            HashSet<string> used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int n = Com.Int(sheets, "Count");
            for (int i = 1; i <= n; i++) used.Add(Com.Str(Com.Get(sheets, "Item", i), "Name"));
            string s = name;
            for (int i = 2; used.Contains(s); i++) s = name + " " + i;
            return s;
        }

        private static bool OnlyText(OutputTable t, int c)
        {
            for (int r = 0; r < t.RowCount; r++) if (t.Cells[r, c] != null && !(t.Cells[r, c] is string)) return false;
            return true;
        }

        private static object ForExcel(object v)
        {
            if (v is int) return new ErrorWrapper((int)v);      // ‎#N/A يبقى خطأً ولا يصبح رقمًا
            string s = v as string;
            return s == null ? v : SafeText(s);
        }

        /// <summary>
        /// Excel يحوّل النص عند كتابته: "00123" يصبح 123، و"1-2" تاريخًا، و"=x" معادلة.
        /// الفاصلة العليا تبقيه نصًا كما كان.
        /// </summary>
        internal static string SafeText(string s)
        {
            string t = s == null ? "" : s.Trim();
            if (t.Length == 0) return s;
            double number;
            DateTime date;
            bool plain = char.IsLetter(t[0])
                && !t.Equals("TRUE", StringComparison.OrdinalIgnoreCase) && !t.Equals("FALSE", StringComparison.OrdinalIgnoreCase)
                && !double.TryParse(t, NumberStyles.Any, CultureInfo.CurrentCulture, out number)
                && !DateTime.TryParse(t, CultureInfo.CurrentCulture, DateTimeStyles.None, out date)
                && !DateTime.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
            return plain ? s : "'" + s;
        }
    }
}
