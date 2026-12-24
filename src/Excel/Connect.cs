using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

[assembly: AssemblyTitle("SmartMerge")]
[assembly: AssemblyDescription("Smart Merge add-in for Excel")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("2.1.0.0")]
[assembly: ComVisible(false)]

namespace SmartMerge
{
    // تعريفا الواجهتين منسوخان من مكتبتي مايكروسوفت كي لا نحتاج إلى توزيعهما
    [ComImport, Guid("B65AD801-ABAF-11D0-BB8B-00A0C90F2744"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    public interface IDTExtensibility2
    {
        [DispId(1)]
        void OnConnection([In, MarshalAs(UnmanagedType.IDispatch)] object application, [In] int connectMode, [In, MarshalAs(UnmanagedType.IDispatch)] object addInInst,
            [In, MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_VARIANT)] ref Array custom);
        [DispId(2)]
        void OnDisconnection([In] int removeMode, [In, MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_VARIANT)] ref Array custom);
        [DispId(3)]
        void OnAddInsUpdate([In, MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_VARIANT)] ref Array custom);
        [DispId(4)]
        void OnStartupComplete([In, MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_VARIANT)] ref Array custom);
        [DispId(5)]
        void OnBeginShutdown([In, MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_VARIANT)] ref Array custom);
    }

    [ComImport, Guid("000C0396-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    public interface IRibbonExtensibility
    {
        [DispId(1)]
        [return: MarshalAs(UnmanagedType.BStr)]
        string GetCustomUI([In, MarshalAs(UnmanagedType.BStr)] string ribbonId);
    }

    /// <summary>نقطة دخول Excel. المعرّف وProgId مكرران في install.cmd ويجب أن يتطابقا.</summary>
    [ComVisible(true), Guid("7B1E3C52-5C0B-4D0E-9E57-2A6D1F0C8A41"), ProgId("SmartMerge.AddIn"), ClassInterface(ClassInterfaceType.AutoDispatch)]
    public sealed class Connect : IDTExtensibility2, IRibbonExtensibility
    {
        private object _app;
        private object _ribbon;

        public void OnConnection(object application, int connectMode, object addInInst, ref Array custom)
        {
            _app = application;
            Application.EnableVisualStyles();
            Lang.Load(ExcelIsArabic());
        }

        public void OnDisconnection(int removeMode, ref Array custom) { _app = null; _ribbon = null; GC.Collect(); GC.WaitForPendingFinalizers(); }
        public void OnAddInsUpdate(ref Array custom) { }
        public void OnStartupComplete(ref Array custom) { }
        public void OnBeginShutdown(ref Array custom) { }

        private bool ExcelIsArabic()
        {
            try { return (Convert.ToInt32(Com.Get(Com.Get(_app, "LanguageSettings"), "LanguageID", 2)) & 0x3FF) == 1; }
            catch (Exception) { return true; }
        }

        // ---- الشريط: مجموعة في نهاية تبويب «بيانات» ----

        public string GetCustomUI(string ribbonId)
        {
            return "<customUI xmlns=\"http://schemas.microsoft.com/office/2006/01/customui\" onLoad=\"OnRibbonLoad\"><ribbon><tabs><tab idMso=\"TabData\">" +
                "<group id=\"smGroup\" getLabel=\"GetLabel\"><button id=\"smMerge\" size=\"large\" getLabel=\"GetLabel\" getImage=\"GetImage\" " +
                "getScreentip=\"GetLabel\" getSupertip=\"GetTip\" onAction=\"OnMerge\"/>" +
                "<button id=\"smRefresh\" imageMso=\"Refresh\" getLabel=\"GetRefreshLabel\" getScreentip=\"GetRefreshLabel\" getSupertip=\"GetRefreshTip\" onAction=\"OnRefresh\"/></group></tab></tabs></ribbon></customUI>";
        }

        public void OnRibbonLoad(object ribbon) { _ribbon = ribbon; }
        public string GetLabel(object control) { return Lang.T("دمج ذكي", "Smart Merge"); }
        public string GetTip(object control)
        {
            return Lang.T("ادمج جدولين أو اكشف التكرار، حتى لو اختلفت كتابة الأسماء.", "Join two tables or find duplicates, even when names are written differently.");
        }

        public string GetRefreshLabel(object control) { return Lang.T("تحديث النتيجة", "Refresh result"); }
        public string GetRefreshTip(object control)
        {
            return Lang.T("أعد العملية نفسها على البيانات الحالية. افتح ورقة النتيجة أولًا.", "Run the same steps again on the current data. Open the result sheet first.");
        }

        public object GetImage(object control)
        {
            Bitmap b = new Bitmap(32, 32);
            using (Graphics g = Graphics.FromImage(b))
            using (Brush fill = new SolidBrush(Color.FromArgb(120, 183, 157))) using (Pen p = new Pen(Ui.Accent, 2f))
            using (GraphicsPath lens = JoinTile.Lens(new Rectangle(2, 7, 18, 18), new Rectangle(12, 7, 18, 18)))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.FillPath(fill, lens);
                g.DrawEllipse(p, 2, 7, 18, 18);
                g.DrawEllipse(p, 12, 7, 18, 18);
            }
            return Picture.From(b);
        }

        private sealed class Picture : AxHost
        {
            private Picture() : base("59EE46BA-677D-4d20-BF10-8D8067CB8B33") { }
            public static object From(Image i) { return GetIPictureDispFromPicture(i); }
        }

        private sealed class Owner : IWin32Window
        {
            private readonly IntPtr _handle;
            public Owner(int handle) { _handle = new IntPtr(handle); }
            public IntPtr Handle { get { return _handle; } }
        }

        public void OnMerge(object control) { Open(false); }
        public void OnRefresh(object control) { Open(true); }

        private void Open(bool refresh)
        {
            try
            {
                bool before = Lang.Arabic;
                Owner owner = new Owner(Com.Int(_app, "Hwnd"));
                ExcelHost host = new ExcelHost(_app);
                Recipe recipe = refresh ? Recipe.Load(host.ReadRecipe()) : null;
                if (refresh && recipe == null)
                {
                    Ui.Say(owner, Lang.T("هذه الورقة ليست نتيجة محفوظة. افتح ورقة أنشأها «دمج ذكي» ثم اضغط «تحديث النتيجة».",
                        "This sheet is not a saved result. Open a sheet created by Smart Merge, then press \u201CRefresh result\u201D."), MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                using (MainForm form = new MainForm(host, recipe))
                    while (form.ShowDialog(owner) == DialogResult.Retry) form.BetweenShows();
                if (before != Lang.Arabic && _ribbon != null) Com.Get(_ribbon, "Invalidate");
            }
            catch (Exception ex)   // أي استثناء يخرج من هنا يجعل Excel يعطّل الإضافة
            {
                Ui.Say(null, Lang.T("حدث خطأ غير متوقع:\n", "Unexpected error:\n") + ex.Message, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
