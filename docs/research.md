# البحث: مشاكل الأدوات الحالية واحتياجات المستخدمين

بحث أُجري في 2026-12-24. المصادر: توثيق مايكروسوفت، ومنتدى Fabric/Power Query، ومدونات تقنية.

## مشاكل «دمج» في Power Query
| المشكلة | الدليل | ما فعلته الإضافة |
|---|---|---|
| النافذة ترى الاستعلامات فقط، لا جداول الورقة | [يلزم استعلامان على الأقل](https://support.microsoft.com/en-au/excel/merge-queries-power-query) | اختيار مباشر لأي جدول أو ورقة أو نطاق أو ملف |
| القيمة نفسها لا تُطابَق | [VLOOKUP يجدها والدمج يعطي 0](https://community.fabric.microsoft.com/t5/Power-Query/Merge-tables-with-Power-Query-0-match-when-Vlookup-returns/td-p/3385624)، [حالة الأحرف](https://community.fabric.microsoft.com/t5/Power-Query/Power-Query-merge-Issues/m-p/3968978) | توحيد تلقائي، وعرض ما عولج |
| تكاثر الصفوف | [3757 صفًا أصبحت 73161](https://community.fabric.microsoft.com/t5/Power-Query/Power-Query-How-to-Merge-two-tables-without-adding-more-rows/td-p/1502694) | تحذير وعدد الصفوف قبل التنفيذ، وخيار «أول صف فقط» |
| درجات تشابه مضللة | [أسماء خاطئة سبقت الاسم الصحيح](https://community.fabric.microsoft.com/t5/Desktop/Fuzzy-Match-Score-Wrong/m-p/2499327) | مقارنة كلمة بكلمة مع سبب مكتوب |
| لا قبول ولا رفض للمطابقات | [الخيارات: عتبة وعدد ودرجة](https://learn.microsoft.com/en-us/power-query/merge-queries-fuzzy-match) | شاشة مراجعة ببدائل وبحث |
| المطابقة الغامضة للنص فقط | [موثّق](https://learn.microsoft.com/en-us/power-query/merge-queries-fuzzy-match) | تاريخ ومبلغ بهامش سماح، وهاتف |
| لا خيار لتوحيد الحروف العربية | غير مذكور في [خيارات الدالة](https://learn.microsoft.com/en-us/powerquery-m/table-fuzzynestedjoin) | توحيد مدمج، وفهم للأسماء المركبة، ومقابلة العربي بالإنجليزي |

## مشاكل Fuzzy Lookup
| المشكلة | الدليل | ما فعلته الإضافة |
|---|---|---|
| تقرأ الجداول الرسمية فقط، لا النطاقات العادية | [شرح WPS](https://www.wps.com/office-quick-solution/excel-data-problems/fix-missing-fuzzy-lookup-tables-in-microsoft-excel/) | أي جدول أو ورقة أو نطاق أو ملف |
| الإصدارات المذكورة تنتهي عند Excel 2016 | [صفحة التنزيل](https://www.microsoft.com/download/details.aspx?id=15011) | لا ترتبط بإصدار معين |
| شكوى من توقفها مع قوائم كبيرة | [منتدى MrExcel](https://www.mrexcel.com/board/threads/fuzzy-lookup-issues-mdoifications-or-alternatives.980631/) | عمل في الخلفية مع إلغاء |
| لا تحفظ الإعدادات | [مدونة منافس](https://flookup-website.web.app/blog/excel-fuzzy-lookup-alternative) (مصدر متحيز) | الإعدادات محفوظة في ورقة النتيجة، مع زر تحديث |

ميزتها التي أخذناها: [كشف التكرار داخل جدول واحد](https://www.microsoft.com/download/details.aspx?id=15011).

## حدود هذا البحث
- المقارنة مبنية على التوثيق وشكاوى المستخدمين. لم تُشغَّل الأداتان جنبًا إلى جنب مع الإضافة.
- أغلب شكاوى Power Query من مستخدمي Power BI، وهم يستخدمون المحرك نفسه.
- الحاجة إلى توحيد العربية مستنتجة، ولم أجد مصدرًا يقيسها في Excel.

## القياس
أسماء عراقية رباعية مولَّدة، بأخطاء معروفة الإجابة (`tests/Bench.cs`):

| | المدموج خطأً | الصحيح الذي وُجد |
|---|---|---|
| الإضافة 2.1 (3 تجارب × 3000 صف) | 0 إلى 1 | نحو 99% (مدموج أو مقترح أول) |
| تشابه Jaccard بعتبة 0.80 دون فهم للعربية | 12 إلى 24 | 87–89% |

- المقارنة مع تنفيذ مبسط لمقياس Jaccard، **وليس مع Power Query أو Fuzzy Lookup**.
- 20,000 × 20,000 صف: 38 دمجًا خاطئًا من 16,724. 50,000 × 50,000: 150 من 40,658.
- كلها تقريبًا اسم ثلاثي لشخص غير موجود في الجدول الثاني يشبه رباعيًا موجودًا. لتجنبها ارفع «تُقبل تلقائيًا من درجة» إلى 90 أو أضف حقلًا ثانيًا.
- الزمن على نواتين: 5 ثوانٍ لـ 20 ألفًا، ونحو 10 لـ 50 ألفًا.
- البيانات مولَّدة، والأسماء الحقيقية أصعب. راجع النتائج في أول استخدام.
