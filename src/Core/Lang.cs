using System;
using System.IO;

namespace SmartMerge
{
    /// <summary>لغة الواجهة. كل نص ظاهر يُكتب باللغتين في مكانه: Lang.T("عربي", "English").</summary>
    public static class Lang
    {
        public static bool Arabic = true;

        public static string T(string ar, string en) { return Arabic ? ar : en; }

        private static string FilePath
        {
            get { return Path.Combine(Path.GetDirectoryName(DecisionStore.DefaultPath), "language.txt"); }
        }

        /// <summary>الاختيار المحفوظ، وإلا فلغة واجهة Excel.</summary>
        public static void Load(bool excelIsArabic)
        {
            Arabic = excelIsArabic;
            try { if (File.Exists(FilePath)) Arabic = File.ReadAllText(FilePath).Trim() != "en"; }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public static void Save()
        {
            try { Directory.CreateDirectory(Path.GetDirectoryName(FilePath)); File.WriteAllText(FilePath, Arabic ? "ar" : "en"); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
