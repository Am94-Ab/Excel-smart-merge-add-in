using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace SmartMerge
{
    /// <summary>
    /// يحفظ قرارات المراجعة محليًا على الجهاز. النطاق = عناوين أعمدة الربط،
    /// حتى لا ينتقل قرار من نوع بيانات إلى نوع آخر.
    /// </summary>
    public sealed class DecisionStore
    {
        private readonly string _path;
        private readonly string _scope;
        private readonly Dictionary<string, string> _all = new Dictionary<string, string>(StringComparer.Ordinal);

        public DecisionStore(string path, string scope)
        {
            _path = path;
            _scope = Escape(scope);
            try
            {
                if (File.Exists(path))
                    foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                    {
                        string[] p = line.Split('\t');
                        if (p.Length == 3) _all[p[0] + "\t" + p[1]] = p[2];
                    }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public static string DefaultPath
        {
            get { return Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SmartMerge"), "decisions.tsv"); }
        }

        public int CountInScope
        {
            get { int n = 0; foreach (string k in _all.Keys) if (k.StartsWith(_scope + "\t", StringComparison.Ordinal)) n++; return n; }
        }

        /// <summary>right فارغ يعني أن المستخدم رفض كل المرشحين.</summary>
        public bool TryGet(string left, out string right)
        {
            if (!_all.TryGetValue(_scope + "\t" + Escape(left), out right)) return false;
            right = Unescape(right);
            return true;
        }

        public void Set(string left, string right) { _all[_scope + "\t" + Escape(left)] = Escape(right ?? ""); }

        public void ClearScope()
        {
            List<string> gone = new List<string>();
            foreach (string k in _all.Keys) if (k.StartsWith(_scope + "\t", StringComparison.Ordinal)) gone.Add(k);
            foreach (string k in gone) _all.Remove(k);
        }

        public void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path));
            List<string> lines = new List<string>();
            foreach (KeyValuePair<string, string> kv in _all) lines.Add(kv.Key + "\t" + kv.Value);
            string temp = _path + ".tmp";
            File.WriteAllLines(temp, lines.ToArray(), new UTF8Encoding(false));
            if (File.Exists(_path)) File.Delete(_path);
            File.Move(temp, _path);
        }

        private static string Escape(string s)
        {
            return s.Replace("%", "%25").Replace("\t", "%09").Replace("\n", "%0A").Replace("\r", "%0D").Replace("\u0001", "%01");
        }

        private static string Unescape(string s)
        {
            return s.Replace("%01", "\u0001").Replace("%0D", "\r").Replace("%0A", "\n").Replace("%09", "\t").Replace("%25", "%");
        }
    }
}
