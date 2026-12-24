using System.Collections.Generic;

namespace SmartMerge
{
    /// <summary>مصدر بيانات يمكن اختياره: جدول أو ورقة أو نطاق في مصنف مفتوح، أو نسخة مقروءة من ملف.</summary>
    public sealed class SourceInfo
    {
        public string Title;
        public string KindAr, KindEn;   // «جدول» / "Table"
        public string TableName;        // يُستخدم لتمييز الأعمدة المتشابهة في النتيجة
        public bool IsTable;            // جدول رسمي: صف عناوينه معروف
        public SourceRef Ref = new SourceRef();

        public object Handle;           // مصدر حي: ListObject للجدول، وRange لغيره
        public object Body;             // النطاق المقروء فعلًا، ويُحدَّد عند القراءة

        public object[,] Values;        // مصدر من ملف: القيم مقروءة مسبقًا والملف مغلق
        public string[] Heads;
        public string[] Formats;

        public bool IsLive { get { return Handle != null; } }
        public override string ToString() { return Lang.T(KindAr, KindEn) + ": " + Title; }
    }

    public enum Destination { NewSheet, NewWorkbook, BesideFirst, SameSheet }

    /// <summary>ما تحتاجه الواجهة من Excel. فصلها هنا يسمح باختبار الواجهة دون Excel.</summary>
    public interface IWorkbookHost
    {
        /// <summary>المصادر المتاحة في المصنفات المفتوحة، والورقة النشطة أولًا.</summary>
        List<SourceInfo> ListSources();
        /// <summary>يقرأ كل جداول وأوراق ملف Excel أو CSV ثم يغلقه.</summary>
        List<SourceInfo> Import(string path);
        /// <summary>يطلب من المستخدم تحديد نطاق بالفأرة. يعيد null عند الإلغاء.</summary>
        SourceInfo PickRange(string prompt);
        /// <summary>يعيد إيجاد مصدر محفوظ في وصفة تحديث، أو null.</summary>
        SourceInfo Find(SourceRef wanted);
        /// <param name="headerRow">رقم صف العناوين داخل النطاق (من 1)، أو 0 للكشف التلقائي.</param>
        TableData Load(SourceInfo source, ref int headerRow);
        /// <summary>يكتب النتيجة ويعيد اسم الورقة. report قد يكون null.</summary>
        string Write(OutputTable table, OutputTable report, SourceInfo near, Destination where, string recipe);
    }
}
