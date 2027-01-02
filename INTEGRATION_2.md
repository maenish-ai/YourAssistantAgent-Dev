# خريطة دمج 2.0

مصدر المقارنة هو شجرة d6dbf38 داخل تاريخ مستودع التطوير. شملت فهرسة الأسماء 676 ملفاً منها 176 تحت src و58 تحت android و196 تحت tests. راجعت مكونات مختارة ولا يعني الجرد اختبار كل ملف. الأساس المحلي عند 8dd0f8c هو windows/Device.cs وcloud/app/src/device. بوابة الوظائف الإضافية هي windows/Assistant.cs وcloud/app/src/main ومحرك cloud. المسارات القديمة أدناه نسبية إلى src/yaa_lite أو android/app/src/main/java/ai/maenish/yourassistant.

| المجال | الأصل | قرار الدمج والتحقق |
|---|---|---|
| الحساب | agent/calculator.py وtests/test_local_calculator.py | نقل القواعد للغتين دون تضمين Python أو تنفيذ نصوص، واختبار العمليات المتسلسلة والنسب والرفض |
| تسليم الملفات | StagedDownload.java وApiClient.java | استعادة فحص القراءة المقيدة بعد الحفظ من Attachment.java في النسخة السحابية، ومقارنة الدفق بالبايتات المحلية. عدم استيراد رموز نقل قديمة |
| الذاكرة | agent/memory_consent.py وstorage/encrypted_sqlite.py وSecureStore.java | لا تفتح مخازن الجيل السابق تلقائياً. حافظ على notes.dat المحمي بحساب Windows وSharedPreferences في حزمة Android المحلية. استيراد نص صريح بمعاينة ونسخة احتياطية، دون استيراد بيانات اعتماد |
| الأجهزة | remote/desktop_intent.py وremote/window_control.py وRemoteScreenView.java | إعادة استخدام قائمة نوايا محدودة خلف واجهة اقتران اختيارية مرئية. لا تفعّل تحكماً عند بدء التطبيق، ولا تنقل أوامر أو جلسات دائمة من الأرشيف. اختبر الرفض والإيقاف على الجهازين |
| الاتصال | remote/relay_protocol.py وRelayTransport.java وPairingCaptureActivity.java | فصل النقل عن واجهة الأوامر. مراجعة توافق Pairing.java وowner_session.py قبل إعادة الاستخدام. مفاتيح الجلسة مؤقتة، لا تكفي معرفة عنوان الجهاز |
| المشاريع | factory/source_delivery.py وfactory/worker_output.py | راجع التراخيص والحدود. وسّع مشروع الفواتير المشترك تحت cloud/app/src/main/assets بمشروع متجر مستقل. حافظ على عزل Wasmtime ولا تنفذ كوداً خارجياً على الجهاز |
| البحث والأدوات | registry.py وsource_validation.py وsearxng_search.py | دمج الدليل المتحقق من provider_router.py والبحث الاختياري في Wiki.java. مصدر عام لا يساوي حصة مجانية مثبتة |
| الصوت والوسائط | PhoneDictation.java وvoice وimage_generation.py | ابدأ بصوت النظام المحلي. راجع LICENSE-NOTICE.md قبل تضمين أي نموذج. افصل القوالب عن التوليد الخارجي وميّز فشل الشبكة عن فشل حفظ الناتج |

## التعارضات والرجوع

حزمة Android القديمة ai.maenish.yourassistant تختلف عن ai.maenish.cloud وعن ai.maenish.device.preview. لا توسّع أذونات الحزمة المحلية أو تستبدل هويتها بصمت. توقيع المعاينة المؤقت لا يضمن الترقية، لذا اختبر النقل قبل أي إزالة واحتفظ بالنسخة الأصلية. لا تستبدل مجلد MaenishCloud بمجلد MaenishDevice ولا تدمج jobs.sqlite مع ملفات الملاحظات. تجربة دمج البيانات تتطلب نسخة اختبار، رفض الملف التالف والتراجع دون تغيير الأصل. لا تُضمّن Playwright أو pywinauto أو Sherpa أو خدمات الطرف الثالث في المسار الأساسي بلا قياس ذاكرة ومراجعة تراخيص. احتفظ بنسخة 4GB خفيفة. القبول يتطلب الأدلة المحددة في GOAL_2.md.
