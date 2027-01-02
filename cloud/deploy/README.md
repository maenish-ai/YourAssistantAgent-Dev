# تشغيل خادم Linux خاص

هذه ملفات تشغيل لمضيف قائم يملكه المستخدم. لا تنشئ موارد لدى مزوّد. تحقق مسبقاً من أن الحوسبة والتخزين الدائم وحركة البيانات ضمن حصتك المجانية. الخدمة تستأنف المهام المعتمدة المعلقة عند الإقلاع وقد ترسل الأوصاف المعتمدة للمزوّد.

على خادم مخصص مع systemd وPython 3.12 وCaddy 2.11 ونطاق مملوك يشير إليه، ضع نسخة نظيفة من المشروع في /opt/maenish يملكها مسؤول الجهاز دون ملفات شخصية أو قواعد بيانات. لا تستخدم مجلداً قابلاً للكتابة من مستخدم الخدمة. من جذر النسخة نفّذ

```bash
sudo python3.12 -m venv /opt/maenish/venv
sudo /opt/maenish/venv/bin/python -m pip install --only-binary=:all: -r cloud/requirements-calculator.txt
sudo systemd-analyze verify cloud/deploy/maenish.service
sudo install -m 644 cloud/deploy/maenish.service /etc/systemd/system/maenish.service
sudo systemctl daemon-reload
sudo systemctl enable --now maenish.service
sudo systemctl is-active maenish.service
```

هذا يكفي للقوائم والمشاريع المعزولة. للصور والفيديو والمحادثة المحلية اتبع دليل المستودع لتثبيت اعتماديات الصور وFFmpeg والخطوط وJava وNode والنماذج المطابقة للبصمات. ضع المسارات المطلقة فقط في /etc/maenish/models.env بالمتغيرات CONTENT_MODEL وSCENE_MODEL وLOCAL_GGUF حسب الحاجة. استخدم /opt للنماذج المقروءة وتجنب مجلد المنزل المحجوب عن الخدمة. أعد تشغيل الخدمة بعد التغيير.

استبدل التعبير `{$AGENT_DOMAIN}` في نسخة من Caddyfile باسم النطاق فقط، أو عرّف AGENT_DOMAIN في بيئة خدمة Caddy. ادمج الكتلة مع إعدادات البوابة الحالية وتحقق منها قبل إعادة التحميل. اسمح باتصالات الويب على 80 و443 فقط مع الحفاظ على وصول الإدارة الخاص. أبقِ 8787 محلياً. لا تفعّل سجلات نصوص الطلبات أو بيانات الاعتماد. يتولى Caddy إصدار شهادة HTTPS وتجديدها عند توفر النطاق والشروط.

يجب أن يعيد الفحص التالي 401 دون مفتاح بعد استبدال النطاق

```bash
curl -sS -o /dev/null -w '%{http_code}\n' https://agent.example.org/jobs/latest
```

ينشئ الخادم مفتاحاً خاصاً في /var/lib/maenish/owner.key. انقله محلياً بطريقة آمنة إلى حقلي المفتاح على الجهازين ولا تنشره. اختبر «حاسبة الخصم» ثم احفظ المشروع على الجهاز الآخر. أعد تشغيل الخدمة وتحقق من تطابق بصمة التنزيل. احتفظ بنسخة خاصة من مجلد الحالة كاملاً والخدمة متوقفة. عند إيقاف الخادم استخدم `sudo systemctl disable --now maenish.service` وأزل مساره من البوابة. لا تحذف مجلد الحالة.
