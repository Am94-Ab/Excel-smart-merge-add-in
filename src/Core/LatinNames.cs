using System;
using System.Collections.Generic;
using System.Text;

namespace SmartMerge
{
    /// <summary>
    /// ينقل اسمًا عربيًا مكتوبًا بحروف إنجليزية إلى العربية الموحدة: "Mohammed Al-Jubouri" ← «محمد الجبوري».
    /// الأسماء المعروفة تأتي من القائمة. غيرها يُنقل تقريبًا ويُعلَّم بأنه تخمين.
    /// </summary>
    public static class LatinNames
    {
        // ما بعد «?» إملاء يحتمل أكثر من اسم عربي، فيُعامل كتخمين
        private const string List =
            "محمد muhammad mohammed mohamed;أحمد ahmad;محمود mahmoud;حامد hamid?;حميد hameed;حمد hamad;حماد hammad?;مصطفى mustafa;مرتضى murtada murtadha murtaza;علي ali;علاء alaa ala;" +
            "حسن hasan hassan;حسين hussein hussain husayn;حسان hassaan;محسن muhsin mohsen;حسنين hassanein hasanain;حسام husam hossam;حازم hazim hazem;حاتم hatim hatem;جاسم jasim jassem;قاسم qasim qassem kassem;" +
            "كاظم kadhim kazim kadhem kazem;كامل kamil kamel;كمال kamal;جمال jamal gamal;جميل jameel jamil;جليل jaleel jalil;خليل khalil khaleel;خالد khalid khaled;خلف khalaf;خلدون khaldoun khaldun;خضر khidr khidir;خضير khudair khudhair;" +
            "خميس khamis khamees;صالح salih saleh;صلاح salah;صباح sabah;صبحي subhi sobhi;صبري sabri;صابر sabir saber;صادق sadiq sadeq;صدام saddam;صفاء safaa safa;صهيب suhaib sohaib;سعد saad;سعيد saeed saeid said;سعود saud saoud;سعدون saadoun saadoon;" +
            "أسعد asaad asad?;مسعود masoud masood;سالم salem salim?;سليم saleem;سلمان salman;سليمان sulaiman suleiman sulayman;سلام salam;إسلام islam;مسلم muslim;سامي sami;سامر samir? samer;سمير sameer;سرمد sarmad;سنان sinan;سيف saif sayf;سهيل suhail sohail;" +
            "شاكر shakir shaker;شكر shukur;شهاب shihab shehab;شريف sharif sherif;طارق tariq tarek tareq;طالب talib taleb;طلال talal;طلعت talaat;طه taha;ظافر dhafer dhafir;طاهر tahir taher;عادل adil adel;عدنان adnan;عدي uday oday;" +
            "عماد imad emad;عمار ammar;عمر omar umar omer;عامر amer aamir aamer;عمران imran omran;عمرو amr;معمر muammar;عباس abbas;عبيد ubaid obaid;عبود abboud;عثمان othman uthman osman;عزيز aziz azeez;عزت izzat ezzat;عصام issam esam isam;عاصم asim assem;عقيل aqeel aqil;" +
            "عيسى issa isa eissa;موسى musa mousa moosa;غازي ghazi;غانم ghanim ghanem;غسان ghassan;غيث ghaith;فارس faris fares;فاروق farouq farooq faruk;فاضل fadhil fadil fadel;فضل fadhl fadl;فالح falih faleh;فلاح falah;فائز fayez faiz faez;فوزي fawzi;" +
            "فهد fahad fahd;فؤاد fouad fuad;فيصل faisal faysal;فراس firas feras;فرحان farhan;فريد fareed farid;قيس qais qays kais;قصي qusay qusai kusay;قحطان qahtan;كريم kareem karim;كرم karam;أكرم akram;كنعان kanaan;لؤي luay loay;ليث laith layth;" +
            "ماجد majid? majed;مجيد majeed;مازن mazin mazen;مالك malik malek;مثنى muthanna;مراد murad;مروان marwan;معاذ muath moaz muadh;معتز mutaz moataz;منذر munther mundhir;منصور mansour mansoor;ناصر nasir? nasser;نصير naseer;نصر nasr;منير muneer munir;" +
            "مهدي mahdi mehdi;مهند muhanad mohanad mohannad;مؤيد muayad moayad;مؤمن mumin momen;ميثم maitham maytham;نادر nadir nader;ناجي naji;ناظم nadhim nazim;نبيل nabil nabeel;نزار nizar;نعمان numan noman;نعيم naeem naim;نوري nouri nuri;نوفل nawfal nofal;" +
            "هادي hadi;هاشم hashim hashem;هشام hisham hesham;هاني hani;هيثم haitham haytham;وائل wael wail;وسام wisam wissam;وسيم waseem wasim;وليد waleed walid;ياسر yasir yasser;ياسين yaseen yasin yassin;يحيى yahya yehya;يوسف yousif yousef yusuf youssef;" +
            "يونس younis yunus younes;يعقوب yaqoub yaqub;إبراهيم ibrahim ebrahim;إسماعيل ismail ismael esmail;إسحاق ishaq;إدريس idris idrees;آدم adam;أيوب ayoub ayyub;أيمن ayman aymen;إيهاب ihab ehab;أنس anas;أنيس anees;أنور anwar;أوس aws;إياد iyad eyad ayad?;إياس iyas;" +
            "أيسر aysar;أثير atheer;أدهم adham;أركان arkan;أرشد arshad;أشرف ashraf;أمجد amjad;أمير ameer amir;أمين ameen amin;باسم basim bassem;بسام bassam;باقر baqir baqer;بدر badr bader;بشار bashar;بشير basheer bashir;بكر bakr baker;بلال bilal belal;بهاء bahaa baha;" +
            "تحسين tahseen tahsin;توفيق tawfiq tawfeeq;ثامر thamer thamir;جابر jabir jaber;جبار jabbar;جعفر jaafar jafar;جواد jawad;حيدر haider hayder haidar;حارث harith hareth;حذيفة hudhayfa huthaifa;حبيب habib habeeb;داود dawood dawoud daoud;دريد duraid;ذنون thanoon dhannoon;" +
            "رائد raed raid;رافد rafid;رافع rafi;رامي rami;راضي radhi radi;رضا ridha rida reza;رضوان ridhwan radwan;رعد raad;رمضان ramadan ramadhan;رياض riyadh riyad;زاهر zahir zaher;زهير zuhair zuhayr;زكريا zakaria zakariya;زكي zaki;زياد ziad ziyad;زيد zaid zayd;زيدان zaidan zidan;زين zain zein;" +
            "ضياء dhiaa diaa dhia;ضرغام dhurgham;فتحي fathi;لقمان luqman;نشوان nashwan;كرار karrar;أبو abu abo;بن bin ben ibn;نور noor nour nur;" +
            "فاطمة fatima fatimah fatema;زينب zainab zaynab zeinab;مريم maryam mariam;خديجة khadija khadeeja;عائشة aisha aysha;سارة sara sarah;هدى huda hoda;هند hind;هبة hiba heba;هالة hala;هناء hanaa;هاجر hajar hajer;هديل hadeel;حنان hanan;حنين haneen;حوراء hawraa hawra;" +
            "دعاء duaa doaa;دينا dina;دنيا dunya donia;رنا rana;رند rand;رغد raghad;رشا rasha;رقية ruqaya ruqayya;رؤى ruaa roaa;ريم reem rim;رنين raneen;زهراء zahraa zahra;زينة zeina zina;سجى saja;سحر sahar;سرى sura;سلمى salma;سلوى salwa;سهى suha soha;سهام siham seham;سناء sanaa;سعاد suad souad;" +
            "شهد shahad;شيماء shaimaa shaima shaymaa;شذى shatha shaza;شروق shurooq shorouq;ضحى duha dhuha;طيبة taiba tiba;عبير abeer;غادة ghada;غفران ghufran;فرح farah;كوثر kawthar;لمى luma;ليلى layla laila leila;لينا lina leena;لبنى lubna;مروة marwa;منى mona muna;منال manal;مها maha;ميس mays mais;ميسون maysoon;" +
            "نادية nadia nadiya;نبأ nabaa;نجلاء najlaa;ندى nada;نرجس narjis;نسرين nisreen nesreen;نهى nuha noha;نوال nawal;وفاء wafaa wafa;وسن wasan;وجدان wijdan;ولاء walaa;يسرى yusra;إسراء israa esraa;آلاء alaa?;أمل amal;أماني amani;انتصار intisar;إنعام inaam;آية aya ayah;آيات ayat;أسيل aseel;أسماء asmaa asma;" +
            "بان ban;بتول batool batoul;بشرى bushra;براء baraa;تبارك tabarak;تقى tuqa;جنان jinan;جميلة jamila;حياة hayat hayat;إيمان iman eman;إلهام ilham elham;خلود khulood;ياسمين yasmin yasmeen;سميرة samira;أميرة amira ameera;" +
            "جبوري jubouri jubori jabouri jobouri;عبيدي obaidi ubaidi obeidi;دليمي dulaimi dulaymi delaimi;شمري shammari shamari shimmari;طائي taie taee taii;حمداني hamdani;زبيدي zubaidi zubaydi;نعيمي nuaimi naimi nuaymi;حيالي hayali hiyali;سعدي saadi;ساعدي saedi saidi?;" +
            "خفاجي khafaji;ربيعي rubaie rubaiee rubaye;موسوي musawi mousawi moussawi;تميمي tamimi;راوي rawi;عاني ani;حديدي hadidi;جنابي janabi;عزاوي azzawi;سامرائي samarrai samaraie samarraie;تكريتي tikriti;بصري basri;بغدادي baghdadi;بياتي bayati;قيسي qaisi qaysi;" +
            "مالكي maliki;كعبي kaabi;هاشمي hashimi hashemi;حسني hasani;حسيني husseini hussaini;لامي lami;كرخي karkhi;أنصاري ansari;خزرجي khazraji;بدراني badrani;لهيبي luhaibi lahibi;سبعاوي sabawi sabaawi;أعرجي araji;موصلي mosuli mousili;محمدي muhammadi mohammadi;" +
            "رحمن rahman;رحيم raheem rahim;قادر qader qadir kader;رزاق razzaq razaq;ستار sattar;غفار ghaffar;غفور ghafour ghafoor;وهاب wahab wahhab;خالق khaliq khaleq;لطيف lateef latif;حليم haleem halim;واحد wahid;إله ilah elah;منعم munim moneim;هادي hadi;مجيد majeed;حكيم hakeem hakim;نبي nabi;سلطان sultan;عطية atiya;ملاح mallah;عمري omari";

        private struct Entry { public string Arabic; public bool Unsure; }

        private static readonly Dictionary<string, Entry> Exact = new Dictionary<string, Entry>(StringComparer.Ordinal);
        private static readonly Dictionary<string, Entry> Folded = Build();

        private static Dictionary<string, Entry> Build()
        {
            Dictionary<string, Entry> f = new Dictionary<string, Entry>(StringComparer.Ordinal);
            foreach (string item in List.Split(';'))
            {
                string[] p = item.Split(' ');
                string ar = Normalizer.Unify(p[0], true, false);
                for (int i = 1; i < p.Length; i++)
                {
                    bool unsure = p[i].EndsWith("?");
                    string s = p[i].TrimEnd('?');
                    Entry e = new Entry { Arabic = ar, Unsure = unsure };
                    if (!Exact.ContainsKey(s)) Exact.Add(s, e);
                    foreach (string k in Keys(s))
                    {
                        Entry old;
                        if (!f.TryGetValue(k, out old)) f.Add(k, e);
                        else if (old.Arabic != ar) f[k] = new Entry { Arabic = old.Arabic, Unsure = true };   // إملاء مشترك بين اسمين
                    }
                }
            }
            return f;
        }

        /// <summary>يطوي اختلافات الإملاء: Mohammed وMuhammad وMohamad تعطي المفتاح نفسه.</summary>
        private static string[] Keys(string s)
        {
            string a = Fold(s, 'a'), b = Fold(s, 'i');
            return a == b ? new string[] { a } : new string[] { a, b };
        }

        private static string Fold(string s, char e)
        {
            s = s.Replace("ee", "i").Replace("oo", "u").Replace("ou", "u").Replace("kh", "x").Replace("dh", "d").Replace("th", "t").Replace("ph", "f").Replace("q", "k").Replace("c", "k");
            StringBuilder sb = new StringBuilder(s.Length);
            foreach (char raw in s)
            {
                char c = raw == 'e' ? e : raw == 'o' ? 'u' : raw == 'y' ? 'i' : raw;
                if (sb.Length > 0 && sb[sb.Length - 1] == c) continue;
                sb.Append(c);
            }
            if (sb.Length > 3 && sb[sb.Length - 1] == 'h') sb.Length--;     // fatimah
            return sb.ToString();
        }

        public static bool IsLatin(string unified)
        {
            int latin = 0, arabic = 0;
            foreach (char c in unified) { if (c >= 'a' && c <= 'z') latin++; else if (c >= '\u0621' && c <= '\u064A') arabic++; }
            return latin > 0 && arabic == 0;
        }

        /// <summary>النص العربي المقابل. guessed = بعض الكلمات ليست في القائمة.</summary>
        public static string ToArabic(string unified, out bool guessed)
        {
            guessed = false;
            string[] w = Normalizer.Words(unified);
            List<string> o = new List<string>();
            string article = "";
            for (int i = 0; i < w.Length; i++)
            {
                string x = w[i];
                bool last = i == w.Length - 1;
                if (!last && (x == "al" || x == "el")) { article = "\u0627\u0644"; continue; }
                if (x == "abdul" || x == "abdel" || x == "abdal") { o.Add("\u0639\u0628\u062F"); if (!last) article = "\u0627\u0644"; continue; }
                if (x == "abd") { o.Add("\u0639\u0628\u062F"); continue; }
                if (x == "din" || x == "deen" || x == "eldin" || x == "aldin" || x == "uldeen" || x == "aldeen" || x == "eldeen" || x == "uddin") { o.Add("\u0627\u0644\u062F\u064A\u0646"); article = ""; continue; }
                if (x == "allah" || x == "ullah") { o.Add("\u0627\u0644\u0644\u0647"); article = ""; continue; }
                bool g;
                o.Add(Word(x, article, out g));
                guessed |= g;
                article = "";
            }
            return string.Join(" ", o.ToArray());
        }

        private static string Word(string x, string article, out bool guessed)
        {
            Entry e;
            if (Find(x, out e)) { guessed = e.Unsure; return article + e.Arabic; }
            if (x == "abdullah" || x == "abdallah" || x == "abdulla" || x == "abdalla") { guessed = false; return "\u0639\u0628\u062F \u0627\u0644\u0644\u0647"; }
            foreach (string p in new string[] { "abdul", "abdel", "abdal", "abdu", "abde", "abd" })
                if (x.Length > p.Length + 2 && x.StartsWith(p, StringComparison.Ordinal))
                    if (Find(x.Substring(p.Length), out e)) { guessed = e.Unsure; return "\u0639\u0628\u062F \u0627\u0644" + e.Arabic; }
            foreach (string p in new string[] { "uddin", "eddin", "eddine", "aldin", "eldin", "aldeen", "eldeen", "uldeen" })
                if (x.Length > p.Length + 2 && x.EndsWith(p, StringComparison.Ordinal))
                    if (Find(x.Substring(0, x.Length - p.Length), out e)) { guessed = e.Unsure; return e.Arabic + " \u0627\u0644\u062F\u064A\u0646"; }
            if (x.Length > 5 && (x.StartsWith("al", StringComparison.Ordinal) || x.StartsWith("el", StringComparison.Ordinal)) && Find(x.Substring(2), out e))
            {
                guessed = e.Unsure;
                return "\u0627\u0644" + e.Arabic;
            }
            guessed = true;
            return article + Letters(x);
        }

        private static bool Find(string x, out Entry e)
        {
            if (Exact.TryGetValue(x, out e)) return true;
            foreach (string k in Keys(x)) if (Folded.TryGetValue(k, out e)) return true;
            return false;
        }

        private static readonly string[] Map =
        {
            "sh", "ش", "kh", "خ", "gh", "غ", "th", "ث", "dh", "ذ", "ph", "ف", "ch", "ج", "aa", "ا", "ee", "ي", "oo", "و", "ou", "و",
            "b", "ب", "t", "ت", "j", "ج", "g", "ج", "h", "ه", "d", "د", "r", "ر", "z", "ز", "s", "س", "f", "ف", "v", "ف", "q", "ق", "k", "ك", "c", "ك", "x", "كس",
            "l", "ل", "m", "م", "n", "ن", "p", "ب", "w", "و", "u", "و", "o", "و", "y", "ي", "i", "ي"
        };

        private static string Letters(string x)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < x.Length;)
            {
                if (x[i] == 'a' || x[i] == 'e')
                {
                    bool twin = i + 1 < x.Length && x[i] == x[i + 1];
                    if (i == 0 || (twin && x[i] == 'a') || i == x.Length - 1) sb.Append('\u0627');
                    else if (twin) sb.Append('\u064A');
                    i += twin ? 2 : 1;
                    continue;
                }
                bool hit = false;
                for (int k = 0; k < Map.Length; k += 2)
                    if (string.CompareOrdinal(x, i, Map[k], 0, Map[k].Length) == 0)
                    {
                        if (sb.Length == 0 || sb[sb.Length - 1] != Map[k + 1][0]) sb.Append(Map[k + 1]);
                        i += Map[k].Length;
                        hit = true;
                        break;
                    }
                if (!hit) { if (char.IsDigit(x[i])) sb.Append(x[i]); i++; }
            }
            return sb.ToString();
        }
    }
}
