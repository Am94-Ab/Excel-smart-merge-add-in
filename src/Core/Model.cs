using System;
using System.Collections.Generic;
using System.Text;

namespace SmartMerge
{
    /// <summary>كيف تُقارن قيم عمود الربط.</summary>
    public enum KeyKind { Name, Text, Code, Phone, Date, Amount }

    public enum JoinKind { LeftOuter, Inner, FullOuter, RightOuter, LeftAnti, RightAnti }

    /// <summary>ماذا نفعل إذا تكرر المفتاح نفسه في الجدول الثاني.</summary>
    public enum DuplicatePolicy { AllRows, FirstRow }

    public enum MatchState
    {
        Exact,      // متطابق حرفيًا
        Unified,    // متطابق بعد توحيد الكتابة
        Confident,  // متقارب بثقة عالية ولا منافس له
        Review,     // يحتاج قرار المستخدم
        None,       // بلا مرشح
        Blank       // مفتاح فارغ: لا يُطابق أبدًا
    }

    /// <summary>جدول مقروء من Excel. المصفوفة كما يعيدها Value2 (قد تبدأ من 1).</summary>
    public sealed class TableData
    {
        private readonly object[,] _cells;
        private readonly int _r0, _c0;

        public string Name;
        public string[] Headers;
        public string[] Formats;
        public int RowCount;
        public int ColumnCount { get { return Headers.Length; } }

        /// <param name="firstDataRow">فهرس أول صف بيانات داخل المصفوفة، نسبة إلى بدايتها.</param>
        public TableData(string name, string[] headers, object[,] cells, int firstDataRow, int rowCount)
        {
            Name = name;
            Headers = headers;
            Formats = new string[headers.Length];
            _cells = cells;
            _r0 = (cells == null ? 0 : cells.GetLowerBound(0)) + firstDataRow;
            _c0 = cells == null ? 0 : cells.GetLowerBound(1);
            RowCount = rowCount;
        }

        public object this[int row, int col]
        {
            get
            {
                if (col < Headers.Length) return _cells[_r0 + row, _c0 + col];
                StringBuilder sb = new StringBuilder();
                foreach (int c in _combined[col - Headers.Length])
                {
                    string s = Normalizer.Clean(Normalizer.CellText(_cells[_r0 + row, _c0 + c]));
                    if (s.Length > 0) sb.Append(sb.Length > 0 ? " " : "").Append(s);
                }
                return sb.Length == 0 ? null : sb.ToString();
            }
        }

        // ---- حقول مركبة: عدة أعمدة تُقرأ كعمود واحد (الاسم + الأب + اللقب) ----

        private readonly List<int[]> _combined = new List<int[]>();
        public int CombinedCount { get { return _combined.Count; } }

        /// <summary>يعيد رقم العمود المركب. أرقامه تلي الأعمدة الحقيقية ولا يظهر في النتيجة.</summary>
        public int Combine(int[] cols)
        {
            if (cols.Length == 1) return cols[0];
            for (int i = 0; i < _combined.Count; i++)
                if (string.Join(",", Array.ConvertAll(_combined[i], Convert.ToString)) == string.Join(",", Array.ConvertAll(cols, Convert.ToString))) return Headers.Length + i;
            _combined.Add(cols);
            return Headers.Length + _combined.Count - 1;
        }

        /// <summary>الأعمدة الحقيقية وراء عمود، مركبًا كان أو عاديًا.</summary>
        public int[] Parts(int col) { return col < Headers.Length ? new int[] { col } : _combined[col - Headers.Length]; }

        public string HeaderOf(int col)
        {
            string[] names = Array.ConvertAll(Parts(col), delegate(int c) { return Headers[c]; });
            return string.Join(" + ", names);
        }
    }

    public sealed class KeyPair
    {
        public int Left;
        public int Right;
        public KeyKind Kind;
        public double Weight = 1;       // أهمية العمود في الدرجة النهائية
        public double Tolerance;        // هامش السماح: أيام للتاريخ، وقيمة للمبلغ

        public KeyPair() { }
        public KeyPair(int left, int right, KeyKind kind) { Left = left; Right = right; Kind = kind; }
    }

    public sealed class MergeOptions
    {
        public List<KeyPair> Keys = new List<KeyPair>();
        public bool AnyKey;                             // يكفي اتفاق حقل واحد، بدل كل الحقول معًا
        public bool Fuzzy = true;
        public bool UnifyArabic = true;
        public bool AnyOrder;                           // «الجبوري محمد» = «محمد الجبوري»
        public bool CrossScript = true;                 // محمد = Mohammed
        public double Threshold = Matcher.Balanced;     // أقل درجة تُعرض للمراجعة
        public double AutoAccept = Matcher.DefaultAccept;
        public int MaxCandidates = 6;
        public WordMap Words = new WordMap();
    }

    /// <summary>كل صفوف الجدول التي تحمل المفتاح نفسه بعد التوحيد.</summary>
    public sealed class KeyGroup
    {
        public int Id;
        public List<int> Rows = new List<int>();
        public string Display;          // القيمة كما كتبها المستخدم
        public string[] Unified;        // لكل عمود ربط
        public string[][] Tokens;       // لكل عمود ربط (الأسماء والنصوص)
        public double[] Numbers;        // لأعمدة التاريخ والمبلغ
        public string Block;            // الأعمدة التي يجب أن تتساوى تمامًا
        public bool Translated;         // كُتب الاسم بحروف إنجليزية ونُقل إلى العربية
        public bool Guessed;            // بعض كلماته نُقلت تقريبًا، فالقرار للمستخدم
        public string Memory;           // مفتاح حفظ القرارات
    }

    public sealed class Candidate
    {
        public KeyGroup Right;
        public double Score;
        public bool Conflict;
        public double Overall;      // متوسط كل الحقول، لترتيب المتساوين
        public bool Mixed;          // حقل متفق وآخر مختلف
        public bool Remembered;     // جاء من قرار محفوظ لا من المقارنة
        public override string ToString() { return Right.Display; }
    }

    /// <summary>لماذا أُحيل الصف إلى المراجعة رغم ارتفاع درجته.</summary>
    public enum NoteKind { Nothing, DifferentName, AlreadyTaken, CloseRivals, SharedRecord, OtherScript, MixedFields, RejectedBefore, DecidedBefore }

    /// <summary>قرار واحد لكل قيمة فريدة في الجدول الأول.</summary>
    public sealed class RowMatch
    {
        public KeyGroup Left;
        public MatchState State;
        public List<Candidate> Candidates = new List<Candidate>();
        public Candidate Chosen;        // المرشح المعروض
        public bool Accepted;
        public bool Manual;             // اختاره المستخدم بنفسه
        public bool Decided;            // قبله أو رفضه المستخدم، فلا نسأله عنه ثانية
        public bool FromMemory;         // قرار محفوظ من مرة سابقة
        public NoteKind Note;

        /// <summary>اقتراح لم يُقبل ولم يُرفض بعد.</summary>
        public bool IsOpen { get { return State == MatchState.Review && Chosen != null && !Accepted && !Decided && !FromMemory; } }

        public bool IsCertain { get { return State == MatchState.Exact || State == MatchState.Unified; } }
    }

    public sealed class MatchResult
    {
        public List<RowMatch> Matches = new List<RowMatch>();
        public List<KeyGroup> RightGroups = new List<KeyGroup>();
        public List<int> BlankLeft = new List<int>();
        public List<int> BlankRight = new List<int>();
        public int LeftRows, RightRows;
        public bool Self;               // بحث عن التكرار داخل جدول واحد

        public int CountRows(MatchState s)
        {
            int n = 0;
            foreach (RowMatch m in Matches) if (m.State == s) n += m.Left.Rows.Count;
            return n;
        }
    }
}
