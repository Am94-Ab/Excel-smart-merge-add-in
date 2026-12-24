using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SmartMerge
{
    /// <summary>يطابق صفوف جدولين: مطابقة تامة بعد التوحيد، ثم غامضة لما تبقى فقط.</summary>
    public sealed class Matcher
    {
        public const double Strict = .85, Balanced = .72, Loose = .60;
        public const double ConfidentScore = .90;   // تُعرض خضراء
        /// <summary>
        /// تُدمج عندها فما فوق ما لم يوجد تعارض أو منافس. 0.80 يشمل الاسم الثلاثي مقابل الرباعي (0.88)،
        /// والثمن في القياس دمج خاطئ نادر في القوائم الكبيرة: 38 من 16724 عند 20 ألف صف (tests/Bench.cs).
        /// </summary>
        public const double DefaultAccept = .80;
        private const double Margin = .05;          // أقرب منافس يجب أن يبتعد هذا القدر
        private const double TranslatedScore = .95, GuessedScore = .85;
        private const int Shortlist = 80;           // كم مرشحًا نقارنه بدقة
        private const char Sep = '\u0001';

        private readonly TableData _left, _right;
        private readonly MergeOptions _opt;
        private readonly DecisionStore _memory;
        private readonly bool _self;                // الجدول يُقارن بنفسه لكشف التكرار
        private readonly bool[] _translateLeft, _translateRight;
        private FeatureIndex _index = new FeatureIndex();

        public Matcher(TableData left, TableData right, MergeOptions options, DecisionStore memory)
        {
            if (options.Keys.Count == 0) throw new ArgumentException("no keys");
            _left = left; _right = right; _opt = options; _memory = memory;
            _self = ReferenceEquals(left, right);
            _translateLeft = new bool[options.Keys.Count];
            _translateRight = new bool[options.Keys.Count];
            if (!options.CrossScript || !options.UnifyArabic) return;
            for (int i = 0; i < options.Keys.Count; i++)
            {
                KeyPair k = options.Keys[i];
                if (k.Kind != KeyKind.Name) continue;
                bool l = Advisor.MostlyArabic(left, k.Left), q = Advisor.MostlyArabic(right, k.Right);
                _translateLeft[i] = q || _self && l;     // العمود المختلط داخل جدول واحد يُنقل أيضًا
                _translateRight[i] = l || _self && q;
            }
        }

        /// <summary>عمود يجب أن تتساوى قيمته، فلا يدخل في المقارنة الغامضة.</summary>
        private bool Hard(KeyPair k)
        {
            switch (k.Kind)
            {
                case KeyKind.Name: case KeyKind.Text: return !_opt.Fuzzy;
                case KeyKind.Date: case KeyKind.Amount: return k.Tolerance <= 0;
                default: return true;
            }
        }

        public MatchResult Run(CancellationToken cancel, Action<int> progress)
        {
            MatchResult result = new MatchResult();
            result.LeftRows = _left.RowCount;
            result.RightRows = _right.RowCount;

            result.Self = _self;
            _opt.Words.Prepare(_opt.UnifyArabic);

            Dictionary<string, KeyGroup> right = Group(_right, false, result.BlankRight, cancel);
            if (_self) { FindRepeats(right, result, cancel, progress); return result; }
            Dictionary<string, KeyGroup> left = Group(_left, true, result.BlankLeft, cancel);
            result.RightGroups.AddRange(right.Values);
            if (progress != null) progress(10);

            HashSet<int> taken = new HashSet<int>();
            List<RowMatch> open = new List<RowMatch>();
            foreach (KeyValuePair<string, KeyGroup> kv in left)
            {
                RowMatch m = new RowMatch();
                m.Left = kv.Value;
                KeyGroup hit;
                if (right.TryGetValue(kv.Key, out hit))
                {
                    bool same = SameText(m.Left, hit);
                    m.State = same ? MatchState.Exact : MatchState.Unified;
                    m.Chosen = new Candidate { Right = hit, Score = 1 };
                    m.Candidates.Add(m.Chosen);
                    m.Accepted = true;
                    if (m.Left.Translated != hit.Translated)
                    {
                        bool guess = m.Left.Guessed || hit.Guessed;
                        m.Chosen.Score = guess ? GuessedScore : TranslatedScore;
                        m.State = guess ? MatchState.Review : MatchState.Confident;
                        m.Note = NoteKind.OtherScript;
                        m.Accepted = !guess;
                    }
                    taken.Add(hit.Id);
                }
                else { m.State = MatchState.None; open.Add(m); }
                result.Matches.Add(m);
            }

            if (open.Count > 0 && right.Count > 0 && HasSoftKey())
                RunFuzzy(open, result.RightGroups, taken, cancel, progress);

            if (_memory != null) foreach (RowMatch m in result.Matches) if (!m.IsCertain) Recall(m, right);
            if (progress != null) progress(100);
            return result;
        }

        private bool HasSoftKey()
        {
            if (_opt.AnyKey && _opt.Keys.Count > 1) return true;     // حتى الرموز تُبحث حقلًا حقلًا
            foreach (KeyPair k in _opt.Keys) if (!Hard(k)) return true;
            return false;
        }

        /// <summary>جدول واحد: كل قيمة تُقارن بما قبلها، فيظهر كل زوج متشابه مرة واحدة.</summary>
        private void FindRepeats(Dictionary<string, KeyGroup> groups, MatchResult result, CancellationToken cancel, Action<int> progress)
        {
            result.RightGroups.AddRange(groups.Values);
            List<RowMatch> all = new List<RowMatch>();
            foreach (KeyGroup g in result.RightGroups) { RowMatch m = new RowMatch(); m.Left = g; m.State = MatchState.None; all.Add(m); }
            result.Matches = all;
            if (progress != null) progress(10);
            if (all.Count > 1 && HasSoftKey()) RunFuzzy(all, result.RightGroups, new HashSet<int>(), cancel, progress);
            foreach (RowMatch m in all)
            {
                if (_memory != null) Recall(m, groups);
                if (m.State != MatchState.None || m.Left.Rows.Count < 2) continue;
                m.State = MatchState.Exact;             // مكرر تمامًا أو بعد التوحيد
                m.Chosen = new Candidate { Right = m.Left, Score = 1 };
                m.Accepted = !m.FromMemory || m.Accepted;
            }
            if (progress != null) progress(100);
        }

        // ---- التجميع حسب المفتاح الموحد ----

        private Dictionary<string, KeyGroup> Group(TableData t, bool isLeft, List<int> blanks, CancellationToken cancel)
        {
            int k = _opt.Keys.Count;
            Dictionary<string, KeyGroup> map = new Dictionary<string, KeyGroup>(StringComparer.Ordinal);
            StringBuilder sb = new StringBuilder();
            for (int r = 0; r < t.RowCount; r++)
            {
                if ((r & 1023) == 0) cancel.ThrowIfCancellationRequested();
                string[] unified = new string[k];
                string[][] tokens = new string[k][];
                StringBuilder block = new StringBuilder();
                bool blank = true, translated = false, guessed = false;
                double[] numbers = new double[k];
                sb.Length = 0;
                for (int i = 0; i < k; i++)
                {
                    KeyPair key = _opt.Keys[i];
                    object cell = t[r, isLeft ? key.Left : key.Right];
                    switch (key.Kind)
                    {
                        case KeyKind.Code: unified[i] = Normalizer.Code(Normalizer.CellText(cell), _opt.UnifyArabic); break;
                        case KeyKind.Phone: unified[i] = Values.Phone(cell); break;
                        case KeyKind.Date:
                        case KeyKind.Amount:
                            double? n = key.Kind == KeyKind.Date ? Values.Date(cell) : Values.Amount(cell);
                            numbers[i] = n ?? double.NaN;
                            unified[i] = n == null ? "" : n.Value.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
                            break;
                        default:
                            string u = _opt.Words.Apply(Normalizer.Unify(Normalizer.CellText(cell), _opt.UnifyArabic, false));
                            if ((isLeft ? _translateLeft : _translateRight)[i] && LatinNames.IsLatin(u))
                            {
                                bool g1;
                                u = LatinNames.ToArabic(u, out g1);
                                translated = true;
                                guessed |= g1;
                            }
                            tokens[i] = key.Kind == KeyKind.Name && _opt.UnifyArabic ? Normalizer.NameTokens(u) : Normalizer.Words(u);
                            unified[i] = string.Join(" ", tokens[i]);
                            break;
                    }
                    if (!_opt.AnyKey && Hard(key)) block.Append(unified[i]).Append(Sep);
                    if (unified[i].Length > 0) blank = false;
                    sb.Append(unified[i]).Append(Sep);
                }
                if (blank) { blanks.Add(r); continue; }

                string id = sb.ToString();
                KeyGroup g;
                if (!map.TryGetValue(id, out g))
                {
                    g = new KeyGroup();
                    g.Id = map.Count;
                    g.Unified = unified;
                    g.Tokens = tokens;
                    g.Numbers = numbers;
                    g.Translated = translated;
                    g.Guessed = guessed;
                    g.Block = block.ToString();
                    g.Memory = id;
                    g.Display = Show(t, r, isLeft);
                    map.Add(id, g);
                }
                g.Rows.Add(r);
            }
            return map;
        }

        private string Show(TableData t, int row, bool isLeft)
        {
            List<string> parts = new List<string>();
            foreach (KeyPair key in _opt.Keys)
            {
                string s = Normalizer.Clean(Normalizer.CellText(t[row, isLeft ? key.Left : key.Right]));
                parts.Add(s.Length == 0 ? "\u2014" : s);
            }
            return string.Join(" | ", parts.ToArray());
        }

        private bool SameText(KeyGroup l, KeyGroup r)
        {
            foreach (KeyPair key in _opt.Keys)
                if (!string.Equals(Normalizer.CellText(_left[l.Rows[0], key.Left]), Normalizer.CellText(_right[r.Rows[0], key.Right]), StringComparison.Ordinal))
                    return false;
            return true;
        }

        // ---- المطابقة الغامضة ----

        private void RunFuzzy(List<RowMatch> open, List<KeyGroup> rights, HashSet<int> taken, CancellationToken cancel, Action<int> progress)
        {
            FeatureIndex index = _index = new FeatureIndex(rights, _opt.Keys, Hard, _opt.AnyKey, cancel);
            if (progress != null) progress(25);

            int done = 0, shown = 25;
            ParallelOptions po = new ParallelOptions { CancellationToken = cancel, MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount) };
            Parallel.ForEach(open, po, m =>
            {
                Score(m, index, taken);
                int pct = 25 + (int)(70.0 * Interlocked.Increment(ref done) / open.Count);
                int old = shown;
                if (progress != null && pct > old && Interlocked.CompareExchange(ref shown, pct, old) == old) progress(pct);
            });

            if (_self) return;
            // صفان مختلفان لا يجوز أن يُقبلا تلقائيًا على السجل نفسه
            Dictionary<int, List<RowMatch>> claims = new Dictionary<int, List<RowMatch>>();
            foreach (RowMatch m in open)
            {
                if (m.State != MatchState.Confident || m.Chosen.Score >= 1) continue;     // رقم متطابق لعدة صفوف أمر طبيعي
                List<RowMatch> list;
                if (!claims.TryGetValue(m.Chosen.Right.Id, out list)) claims[m.Chosen.Right.Id] = list = new List<RowMatch>();
                list.Add(m);
            }
            foreach (List<RowMatch> list in claims.Values)
                if (list.Count > 1) foreach (RowMatch m in list) Demote(m, NoteKind.SharedRecord);
        }

        private static void Demote(RowMatch m, NoteKind note)
        {
            m.State = MatchState.Review;
            m.Accepted = false;
            m.Note = note;
        }

        private void Score(RowMatch m, FeatureIndex index, HashSet<int> taken)
        {
            List<Candidate> found = new List<Candidate>();
            foreach (KeyGroup g in index.Find(m.Left, Shortlist))
            {
                if (_self && g.Id >= m.Left.Id) continue;
                Candidate c = Compare(m.Left, g, index);
                if (c.Score >= _opt.Threshold) found.Add(c);
            }
            if (found.Count == 0) return;
            found.Sort(delegate(Candidate x, Candidate y)
            {
                int s = y.Score.CompareTo(x.Score);
                if (s != 0) return s;
                s = y.Overall.CompareTo(x.Overall);
                if (s != 0) return s;
                s = x.Conflict.CompareTo(y.Conflict);
                return s != 0 ? s : x.Right.Id.CompareTo(y.Right.Id);
            });
            if (found.Count > _opt.MaxCandidates) found.RemoveRange(_opt.MaxCandidates, found.Count - _opt.MaxCandidates);

            m.Candidates = found;
            Candidate best = found[0];
            m.Chosen = best;
            if (best.Mixed) Demote(m, NoteKind.MixedFields);
            // في كشف التكرار نبقى عند 0.90: اسم ثلاثي قد يربط شخصين مختلفين ببعضهما
            else if (best.Score < (_self ? Math.Max(_opt.AutoAccept, ConfidentScore) : _opt.AutoAccept)) m.State = MatchState.Review;
            else if (best.Conflict) Demote(m, NoteKind.DifferentName);
            else if (m.Left.Translated != best.Right.Translated && (m.Left.Guessed || best.Right.Guessed)) Demote(m, NoteKind.OtherScript);
            else if (taken.Contains(best.Right.Id)) Demote(m, NoteKind.AlreadyTaken);
            else if (!_self && found.Count > 1 && found[1].Score > best.Score - Margin) Demote(m, NoteKind.CloseRivals);
            else { m.State = MatchState.Confident; m.Accepted = true; }
        }

        private Candidate Compare(KeyGroup l, KeyGroup r, FeatureIndex index)
        {
            if (_opt.AnyKey) return CompareAny(l, r, index);
            double sum = 0, total = 0;
            Candidate c = new Candidate();
            c.Right = r;
            for (int i = 0; i < _opt.Keys.Count; i++)
            {
                KeyPair k = _opt.Keys[i];
                if (l.Unified[i].Length == 0 && r.Unified[i].Length == 0) continue;     // فراغ مقابل فراغ ليس دليلًا
                total += k.Weight;
                if (Hard(k) || l.Unified[i] == r.Unified[i]) { sum += k.Weight; continue; }
                Comparison x = Column(i, l, r, index, false);
                sum += k.Weight * x.Score;
                c.Conflict |= x.Conflict;
            }
            c.Score = total <= 0 ? 0 : Math.Min(.99, sum / total);
            if (l.Translated != r.Translated) c.Score = Math.Min(c.Score, l.Guessed || r.Guessed ? GuessedScore : .92);
            return c;
        }

        /// <summary>«أي حقل يكفي»: الدرجة لأفضل حقل، والحقول الفارغة لا تُحسب. حقل متفق مع آخر مختلف يُحال للمراجعة.</summary>
        private Candidate CompareAny(KeyGroup l, KeyGroup r, FeatureIndex index)
        {
            Candidate c = new Candidate();
            c.Right = r;
            double sum = 0;
            int used = 0;
            bool differs = false;
            for (int i = 0; i < _opt.Keys.Count; i++)
            {
                if (l.Unified[i].Length == 0 || r.Unified[i].Length == 0) continue;
                Comparison x = new Comparison();
                if (l.Unified[i] == r.Unified[i]) x.Score = 1;
                else if (!Hard(_opt.Keys[i])) x = Column(i, l, r, index, false);
                used++;
                sum += x.Score;
                if (x.Score < _opt.Threshold || x.Conflict) differs = true;
                if (x.Score > c.Score) { c.Score = x.Score; c.Conflict = x.Conflict; }
            }
            c.Overall = used == 0 ? 0 : sum / used;
            c.Mixed = differs && c.Score >= _opt.Threshold && !c.Conflict;
            if (c.Mixed) c.Score = Math.Max(_opt.Threshold, (c.Score + c.Overall) / 2);     // لا نعرض 100% وحقل آخر يعارض
            if (l.Translated != r.Translated && c.Score < 1) c.Score = Math.Min(c.Score, l.Guessed || r.Guessed ? GuessedScore : .92);
            return c;
        }

        private Comparison Column(int i, KeyGroup l, KeyGroup r, FeatureIndex index, bool explain)
        {
            KeyPair k = _opt.Keys[i];
            if (k.Kind == KeyKind.Name)
                return _opt.AnyOrder ? Similarity.NamesAnyOrder(l.Tokens[i], r.Tokens[i], explain) : Similarity.Names(l.Tokens[i], r.Tokens[i], explain);
            if (k.Kind == KeyKind.Text) return Similarity.Texts(l.Tokens[i], r.Tokens[i], index.Rarity, explain);

            Comparison x = new Comparison();
            double gap = Math.Abs(l.Numbers[i] - r.Numbers[i]);
            bool ok = gap <= k.Tolerance + 1e-9;        // قيمة ناقصة (NaN) ليست ضمن الهامش
            x.Score = ok ? 1 - .05 * (k.Tolerance > 0 ? gap / k.Tolerance : 0) : 0;
            x.Conflict = !ok;
            if (explain && !double.IsNaN(gap))
                x.Reason = (k.Kind == KeyKind.Date ? Lang.T("فرق الأيام: ", "Days apart: ") : Lang.T("فرق المبلغ: ", "Amount differs by: "))
                    + Math.Round(gap, 3).ToString("#,0.###", System.Globalization.CultureInfo.InvariantCulture);
            return x;
        }

        /// <summary>يقارن أي سجل يختاره المستخدم بنفسه، لعرض درجته.</summary>
        public Candidate CompareManually(KeyGroup l, KeyGroup r) { return Compare(l, r, _index); }

        /// <summary>سبب المطابقة بلغة الواجهة الحالية.</summary>
        public string Explain(RowMatch m)
        {
            if (m.State == MatchState.Exact) return _self ? Lang.T("مكرر داخل الجدول", "Repeated in the table") : Lang.T("تطابق تام", "Identical");
            if (m.State == MatchState.Unified) return Lang.T("القيمة نفسها بكتابة مختلفة", "Same value, written differently");
            List<string> why = new List<string>();
            string note = NoteText(m.Note);
            if (note != null) why.Add(note);
            if (m.Chosen == null) { if (note == null) why.Add(_self ? Lang.T("لا يوجد ما يشبهه", "Nothing similar") : Lang.T("لا يوجد اسم قريب", "No close match")); }
            else if (!m.Chosen.Remembered) { string w = Why(m.Left, m.Chosen); if (w.Length > 0) why.Add(w); }
            return string.Join(" | ", why.ToArray());
        }

        /// <summary>الفرق بين قيمتين عمودًا بعمود.</summary>
        public string Why(KeyGroup l, Candidate c)
        {
            List<string> why = new List<string>();
            if (_opt.AnyKey && _opt.Keys.Count > 1)
            {
                List<string> same = new List<string>(), other = new List<string>();
                for (int i = 0; i < _opt.Keys.Count; i++)
                {
                    if (l.Unified[i].Length == 0 || c.Right.Unified[i].Length == 0) continue;
                    if (l.Unified[i] == c.Right.Unified[i]) same.Add(_left.HeaderOf(_opt.Keys[i].Left));
                    else if (Hard(_opt.Keys[i])) other.Add(_left.HeaderOf(_opt.Keys[i].Left));
                }
                if (same.Count > 0) why.Add(Lang.T("متفق: ", "Same: ") + string.Join(Lang.T("، ", ", "), same.ToArray()));
                if (other.Count > 0) why.Add(Lang.T("مختلف: ", "Different: ") + string.Join(Lang.T("، ", ", "), other.ToArray()));
            }
            for (int i = 0; i < _opt.Keys.Count; i++)
            {
                if (Hard(_opt.Keys[i]) || l.Unified[i] == c.Right.Unified[i]) continue;
                if (_opt.AnyKey && (l.Unified[i].Length == 0 || c.Right.Unified[i].Length == 0)) continue;
                Comparison x = Column(i, l, c.Right, _index, true);
                if (!string.IsNullOrEmpty(x.Reason)) why.Add(x.Reason);
            }
            return string.Join(" | ", why.ToArray());
        }

        private static string NoteText(NoteKind n)
        {
            switch (n)
            {
                case NoteKind.AlreadyTaken: return Lang.T("السجل مطابق تمامًا لاسم آخر", "Record already matches another row exactly");
                case NoteKind.OtherScript: return Lang.T("الاسم نفسه بلغة أخرى", "Same name in the other script");
                case NoteKind.CloseRivals: return Lang.T("أكثر من مرشح متقارب", "Several close candidates");
                case NoteKind.SharedRecord: return Lang.T("أكثر من اسم يشير إلى السجل نفسه", "Several rows point to this record");
                case NoteKind.RejectedBefore: return Lang.T("رفضته سابقًا", "You rejected this before");
                case NoteKind.DecidedBefore: return Lang.T("قرار سابق", "Your earlier decision");
                default: return null;   // DifferentName وMixedFields يظهران في السبب نفسه
            }
        }

        // ---- القرارات المحفوظة ----

        private void Recall(RowMatch m, Dictionary<string, KeyGroup> right)
        {
            string target;
            if (!_memory.TryGet(m.Left.Memory, out target)) return;
            if (target.Length == 0)
            {
                m.Accepted = false;
                m.FromMemory = true;
                m.State = m.Chosen == null ? MatchState.None : MatchState.Review;
                m.Note = NoteKind.RejectedBefore;
                return;
            }
            KeyGroup g;
            if (!right.TryGetValue(target, out g)) return;
            Candidate c = m.Candidates.Find(delegate(Candidate x) { return x.Right == g; });
            if (c == null) { c = new Candidate { Right = g, Score = 1, Remembered = true }; m.Candidates.Insert(0, c); }
            m.Chosen = c;
            m.Accepted = true;
            m.FromMemory = true;
            m.State = MatchState.Confident;
            m.Note = NoteKind.DecidedBefore;
        }
    }

    /// <summary>
    /// فهرس عكسي يعيد أقرب المرشحين دون مقارنة كل صف بكل صف.
    /// السمات: كلمات صوتية نادرة، وأزواج كلمات مرتبة، وثلاثيات حروف للنصوص.
    /// </summary>
    internal sealed class FeatureIndex
    {
        private const int CommonLimit = 1500;   // سمة أشيع من هذا لا تميّز أحدًا
        private readonly Dictionary<string, List<int>> _posts = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _frequency = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly List<KeyGroup> _groups;
        private readonly List<KeyPair> _keys;
        private readonly Predicate<KeyPair> _hard;
        private readonly bool _any;

        public FeatureIndex() { _groups = new List<KeyGroup>(); }

        public FeatureIndex(List<KeyGroup> groups, List<KeyPair> keys, Predicate<KeyPair> hard, bool any, CancellationToken cancel)
        {
            _groups = groups;
            _keys = keys;
            _hard = hard;
            _any = any;
            for (int i = 0; i < groups.Count; i++)
            {
                if ((i & 255) == 0) cancel.ThrowIfCancellationRequested();
                foreach (string f in Features(groups[i], false))
                {
                    List<int> list;
                    if (!_posts.TryGetValue(f, out list)) _posts[f] = list = new List<int>(1);
                    list.Add(i);
                }
                foreach (string[] tokens in groups[i].Tokens)
                {
                    if (tokens == null) continue;
                    foreach (string t in tokens) { int n; _frequency.TryGetValue(t, out n); _frequency[t] = n + 1; }
                }
            }
        }

        /// <summary>وزن الكلمة: النادرة تميّز أكثر من الشائعة (شركة، المحدودة).</summary>
        public double Rarity(string token)
        {
            int n;
            _frequency.TryGetValue(token, out n);
            return _groups.Count == 0 ? 1 : .3 + Math.Log((_groups.Count + 1.0) / (n + .5)) / Math.Log(_groups.Count + 1.0);
        }

        /// <param name="query">قيمة نبحث عنها: للأرقام تُجرَّب الخانات المجاورة ضمن الهامش.</param>
        private HashSet<string> Features(KeyGroup g, bool query)
        {
            HashSet<string> set = new HashSet<string>(StringComparer.Ordinal);
            for (int k = 0; k < _keys.Count; k++)
            {
                string head = g.Block + "\u0002" + k;
                if (_any && g.Unified[k].Length > 0) set.Add(head + "=" + g.Unified[k]);
                if (_hard(_keys[k])) continue;
                if (g.Tokens[k] == null)
                {
                    if (double.IsNaN(g.Numbers[k])) continue;
                    long slot = (long)Math.Floor(g.Numbers[k] / _keys[k].Tolerance);
                    for (long d = query ? -1 : 0; d <= (query ? 1 : 0); d++) set.Add(head + "n" + (slot + d));
                    continue;
                }
                string[] t = g.Tokens[k];
                string[] p = new string[t.Length];
                for (int i = 0; i < t.Length; i++) { p[i] = Similarity.Phonetic(t[i]); set.Add(head + "w" + p[i]); }
                int lim = Math.Min(p.Length, 6);
                for (int i = 0; i < lim; i++)
                    for (int j = i + 1; j < lim; j++) set.Add(head + "p" + p[i] + "\u0003" + p[j]);

                string s = " " + string.Concat(t) + " ";
                for (int i = 0; i + 3 <= s.Length; i++) set.Add(head + "g" + s.Substring(i, 3));
            }
            return set;
        }

        private sealed class Scratch { public float[] Score; public List<int> Touched = new List<int>(); }

        [ThreadStatic] private static Scratch _scratch;   // يُعاد استخدامه بين الصفوف: لا تخصيص ذاكرة لكل صف

        public List<KeyGroup> Find(KeyGroup g, int take)
        {
            Scratch s = _scratch;
            if (s == null || s.Score.Length < _groups.Count) _scratch = s = new Scratch { Score = new float[_groups.Count] };
            foreach (string f in Features(g, true))
            {
                List<int> list;
                if (!_posts.TryGetValue(f, out list) || list.Count > CommonLimit) continue;
                float w = (float)Math.Log(1 + _groups.Count / (double)list.Count);
                foreach (int i in list)
                {
                    if (s.Score[i] == 0) s.Touched.Add(i);
                    s.Score[i] += w;
                }
            }
            // أعلى «take» مرشحًا بإدراج مرتب، دون فرز القائمة كلها
            int[] top = new int[take];
            int n = 0;
            foreach (int i in s.Touched)
            {
                float v = s.Score[i];
                if (n == take && !Better(s.Score, i, v, top[n - 1])) continue;
                int at = n < take ? n++ : n - 1;
                while (at > 0 && Better(s.Score, i, v, top[at - 1])) { top[at] = top[at - 1]; at--; }
                top[at] = i;
            }
            List<KeyGroup> found = new List<KeyGroup>(n);
            for (int i = 0; i < n; i++) found.Add(_groups[top[i]]);
            foreach (int i in s.Touched) s.Score[i] = 0;
            s.Touched.Clear();
            return found;
        }

        private static bool Better(float[] score, int i, float v, int other)
        {
            return v > score[other] || (v == score[other] && i < other);
        }
    }
}
