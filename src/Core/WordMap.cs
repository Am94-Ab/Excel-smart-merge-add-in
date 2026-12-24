using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace SmartMerge
{
    /// <summary>
    /// قاموس المستخدم: «من» تُستبدل بـ«إلى» قبل المقارنة، و«إلى» الفارغة تعني تجاهل الكلمة
    /// (مثل: شركة، المحدودة). لا يغيّر البيانات نفسها.
    /// </summary>
    public sealed class WordMap
    {
        private struct Rule { public string[] From; public string[] To; }

        public readonly List<KeyValuePair<string, string>> Entries = new List<KeyValuePair<string, string>>();
        private List<Rule> _rules;

        public static string DefaultPath { get { return Path.Combine(Path.GetDirectoryName(DecisionStore.DefaultPath), "words.tsv"); } }

        public static WordMap Load(string path)
        {
            WordMap m = new WordMap();
            try
            {
                if (File.Exists(path))
                    foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                    {
                        string[] p = line.Split('\t');
                        if (p.Length == 2) m.Add(p[0], p[1]);
                    }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return m;
        }

        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            List<string> lines = new List<string>();
            foreach (KeyValuePair<string, string> e in Entries) lines.Add(e.Key + "\t" + e.Value);
            File.WriteAllLines(path, lines.ToArray(), new UTF8Encoding(false));
        }

        public void Add(string from, string to)
        {
            from = Normalizer.Clean(from); to = Normalizer.Clean(to);
            if (from.Length == 0) return;
            Entries.Add(new KeyValuePair<string, string>(from, to));
            _rules = null;
        }

        /// <summary>يجهّز القواعد. يُستدعى مرة قبل المطابقة لأن Apply يعمل على عدة خيوط.</summary>
        public void Prepare(bool unifyArabic)
        {
            List<Rule> rules = new List<Rule>();
            foreach (KeyValuePair<string, string> e in Entries)
            {
                Rule r = new Rule { From = Normalizer.Words(Normalizer.Unify(e.Key, unifyArabic, false)), To = Normalizer.Words(Normalizer.Unify(e.Value, unifyArabic, false)) };
                if (r.From.Length > 0) rules.Add(r);
            }
            rules.Sort(delegate(Rule a, Rule b) { return b.From.Length.CompareTo(a.From.Length); });   // العبارة الأطول أولًا
            _rules = rules;
        }

        public string Apply(string unified)
        {
            if (_rules == null || _rules.Count == 0 || unified.Length == 0) return unified;
            string[] w = Normalizer.Words(unified);
            List<string> o = new List<string>(w.Length);
            for (int i = 0; i < w.Length;)
            {
                bool hit = false;
                foreach (Rule r in _rules)
                {
                    if (i + r.From.Length > w.Length) continue;
                    int k = 0;
                    while (k < r.From.Length && w[i + k] == r.From[k]) k++;
                    if (k < r.From.Length) continue;
                    o.AddRange(r.To);
                    i += k;
                    hit = true;
                    break;
                }
                if (!hit) o.Add(w[i++]);
            }
            return o.Count == 0 ? unified : string.Join(" ", o.ToArray());   // لا نمحو القيمة كلها
        }
    }
}
