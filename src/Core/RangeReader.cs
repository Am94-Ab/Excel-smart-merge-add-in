using System;
using System.Collections.Generic;

namespace SmartMerge
{
    /// <summary>يفهم نطاقًا عاديًا (ليس جدولًا رسميًا): أين العناوين، وأين تنتهي البيانات.</summary>
    public static class RangeReader
    {
        /// <param name="headerRow">من 1. القيمة 0 تعني الكشف التلقائي (كشوف كثيرة تبدأ بأسطر ترويسة).</param>
        public static TableData Parse(string name, object[,] v, ref int headerRow)
        {
            int r0 = v.GetLowerBound(0), c0 = v.GetLowerBound(1), rows = v.GetLength(0), cols = v.GetLength(1);
            while (rows > 1 && RowCount(v, r0 + rows - 1, c0, cols) == 0) rows--;
            while (cols > 1 && ColumnEmpty(v, r0, rows, c0 + cols - 1)) cols--;
            if (headerRow <= 0) headerRow = FindHeader(v, r0, rows, c0, cols);
            headerRow = Math.Min(headerRow, rows);

            string[] heads = new string[cols];
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int c = 0; c < cols; c++)
            {
                string h = Normalizer.Clean(Normalizer.CellText(v[r0 + headerRow - 1, c0 + c]));
                if (h.Length == 0) h = Lang.T("عمود ", "Column ") + (c + 1);
                string unique = h;
                for (int i = 2; !seen.Add(unique); i++) unique = h + " " + i;
                heads[c] = unique;
            }
            return new TableData(name, heads, v, headerRow, rows - headerRow);
        }

        private static int FindHeader(object[,] v, int r0, int rows, int c0, int cols)
        {
            int look = Math.Min(rows, 15), max = 0;
            for (int r = 0; r < look; r++) max = Math.Max(max, RowCount(v, r0 + r, c0, cols));
            for (int r = 0; r < look; r++) if (RowCount(v, r0 + r, c0, cols) * 10 >= max * 6 && max > 0) return r + 1;
            return 1;
        }

        private static int RowCount(object[,] v, int r, int c0, int cols)
        {
            int n = 0;
            for (int c = 0; c < cols; c++) if (Filled(v[r, c0 + c])) n++;
            return n;
        }

        private static bool ColumnEmpty(object[,] v, int r0, int rows, int c)
        {
            for (int r = 0; r < rows; r++) if (Filled(v[r0 + r, c])) return false;
            return true;
        }

        private static bool Filled(object o)
        {
            string s = o as string;
            return s != null ? s.Trim().Length > 0 : o != null;
        }
    }
}
