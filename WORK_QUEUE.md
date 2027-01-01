# متابعة التطوير بين الجلسات

حالة التنسيق: enabled

عند «رزيووم جول» اقرأ آخر develop ووثائق الهدف والتسليم وافحص الفروع والطلبات ونتائج البناء قبل اختيار أول مهمة مستقلة جاهزة. احترم أمر الإيقاف قبل أي كتابة. لتعليق العمل المشترك غيّر حالة التنسيق إلى paused. عند اكتمال القبول سجّل complete. الجدولة خارج Git ومفعّلة في حساب المنسق فقط، فلا تكررها عند نقل الجلسة.

| ID | الحالة | صاحب الحجز | النطاق ودليل الإغلاق |
|---|---|---|---|
| IMG2 | done | Codex | اكتمل تقييم Puter بالرفض. راجع سجل 2027-01-01. |
| RECOVERY | done | Codex | 30c86c3 نجح بناء الجهازين والتنظيف. |
| IMGALT | done | Codex | استبعاد Ideogram وReplicate وفق أدلة IMGALT في سجل التسليم. |
| ROUTER | done | Codex | d0e519f نجح البناء والتنظيف على النظامين. |
| IMAGEFAIL | done | Codex | effdd24 نجح اختبار حفظ اللقطات والتغليف بلا مزوّد. |
| RESUMEPART | done | Codex | ec75a29 استئناف عبر المحرّك بموافقة المالك. |
| RESUMEUI | done | Codex | preview.13 عند 5c64eb8 نجح البناء والتنظيف. |
| RESUMEFLOW | done | Codex | b47e91d تحقق مسار الأزرار وانقطاع الرد في النظامين. |
| IMAGEACCEPT | done | Codex | a18a73a تحقق الربط بين الطلب والأجزاء دون توليد حي جديد. |
| DEVPROBE | done | Codex | 839b332 مسار يدوي اختياري فقط. |
| PLANAD | done | Codex | 4e09e92 خطة مطعم وفصل النص التجاري مع اختبار محاكى. |
| ADDETAILS | done | Codex | 81e1614 نموذج استكمال مسودة المطعم على التطبيقين. |
| ADRENDER | active | Codex-1d6662328b194af9a5df6518ca25c532 | اختبر إخراج إعلان مطعم عربي من المسودة المكتملة إلى MP4 بمدة ٣٠ ثانية مع صور اختبار محلية وتصميم فعلي عبر FFmpeg وفحص العرض العربي والتنزيل المحمي. |
| HOST | blocked | - | يلزم إثبات تشغيل مجاني مستمر عبر HTTPS بعد إغلاق الكمبيوتر. |
| DEVICES | blocked | - | يلزم إثبات تبادل الطلب والملفات بين جهازَي Windows وAndroid فعليين. |
| POLL | done | Antigravity | #4 و#5 و#6 مدمجة عند 6d5ebad. بناء Windows 53128202872 وAndroid 53128202870. |

## حجز المنسق

في نسخة عمل مستقلة نظيفة للمستودع المحدد، اختر المعرّف بعد فحص النطاق. شغّل المقطع في Bash مع TASK مضبوط على المعرّف. احتفظ برمز الحجز الناتج. النجاح يتطلب قبول الدفع. لا تعِد تأسيس حجز مرفوض ولا تدفع بالقوة. أعد القراءة من نسخة حديثة عند التعارض. لا تسحب تغييرات محلية لغيرك.

```bash
(
set -eu
: "${TASK:?حدد معرّف المهمة}"
[[ "$TASK" =~ ^[A-Z0-9]+$ ]]
[[ "$(git remote get-url origin)" =~ ^(https://github.com/|git@github.com:)maenish-ai/YourAssistantAgent-Dev(\.git)?$ ]]
test -z "$(git status --porcelain --untracked-files=no)"
git fetch origin refs/heads/develop
test "$(git rev-parse HEAD)" = "$(git rev-parse FETCH_HEAD)"
grep -Fxq 'حالة التنسيق: enabled' WORK_QUEUE.md
test "$(grep -Fc "| $TASK | ready | - |" WORK_QUEUE.md)" = 1
token=$(python3 -c 'import uuid; print(uuid.uuid4().hex)')
sed -i "s/^| $TASK | ready | - |/| $TASK | active | Codex-$token |/" WORK_QUEUE.md
git commit -m "Reserve $TASK for $token" -- WORK_QUEUE.md
git push origin HEAD:refs/heads/develop
echo "$TASK $token"
)
```

قبل نشر النتائج تحقق مجدداً من الحالة والرمز على البعيد. لا تغيّر حجز غيرك. المنسق وحده يكتب الجدول. عند إسناد مهمة معتمدة لوكيل خارجي احجزها باسمه أولاً وسجّل الفرع. يعمل الوكيل في فرع منفصل ويرفع طلباً إلى develop فقط. سجّل review ورقم الطلب وSHA، وراجع النطاق والاختبارات على نفس SHA قبل الدمج. حدّث SESSION_HANDOFF.md بالأدلة وحوّل المهمة إلى done بعد التحقق أو blocked مع السبب. أضف الخطوة التالية من الهدف عند نفاد الجاهز.

عند توقف مؤكد سجّل handoff وآخر تعديل محفوظ والعمل المتبقي ثم راجع الفرع وأعد المهمة إلى ready قبل حجزها مجدداً. غياب النشاط لا يثبت نفاد الحصة. يمكن فحص agy usage --json فقط في بيئة مخوّلة فيها [أداة Antigravity](https://antigravity.google/docs/cli/reference/). لا تنشر بيانات الحساب. عند غياب الأداة تابع عبر GitHub وخذ عملاً مستقلاً. لا تتجاوز حدود الخدمة ولا تستخدم رصيداً مدفوعاً.

## مهمة مقترحة لـ Antigravity قبل الحجز

ANDROIDREC — بعد حجز المنسق للمهمة باسم الوكيل، أنشئ فرع android-recovery-integrity من develop. راجع اختبارات RecoveryTest وأضف تغطية للحالة الناقصة عند تلف تنزيل أحد ملفي الحملة. تحقق من عدم عرض الملف التالف كجاهز ومن استعادة السليم بعد إعادة فتح التطبيق. اقتصر على اختبارات Android داخل cloud/app/src/androidTest، واستخدم بيانات محلية بلا مزوّد حي. إن كانت التغطية مكتملة فأعد أسماء الاختبارات ودليلها دون تعديل. افتح طلب سحب إلى develop فقط عند وجود فرق مفيد، وسجل الاختبارات وحدودها. لا دمج ولا تعديل لسير العمل أو وصول للإنتاج أو استخدام مدفوع.
