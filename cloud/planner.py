"""Local, deterministic proposals. No network access or tool execution."""
import re
import invoice
from calculator import VARIABLES
import posters
from ad_service import captions
from scene_check import TEMPLATES, IMAGE_PLANS

COMBINED = "[تصاميم وفيديو] "


def campaign_lines(visual, text):
    lines = captions(text)
    # Only reviewed public prompts may be sent. Preserve the topic check for named templates.
    allowed = {description for _, description in TEMPLATES.values()}
    if visual not in allowed or (lines[0] in TEMPLATES and TEMPLATES[lines[0]][1] != visual):
        raise ValueError("Unreviewed or conflicting campaign scene")
    return lines


CALCULATORS = {
    "الخصم": "حاسبة الخصم | السعر | نسبة الخصم | x*(1-y/100)",
    "مساحة المستطيل": "مساحة المستطيل | الطول | العرض | x*y",
    "محيط المستطيل": "محيط المستطيل | الطول | العرض | 2*(x+y)",
    "السعر مع الضريبة": "السعر مع الضريبة | السعر | نسبة الضريبة | x*(1+y/100)",
    "المتوسط": "متوسط عددين | العدد الأول | العدد الثاني | (x+y)/2",
}
PREFIX = re.compile(r"^(?:(?:بدي|أريد|اريد|ممكن|لو سمحت|أنشئ|انشئ|اعمل|إعمل|اعملي|اعمللي|صمم|صمّم|سوي|سويلي|سوّي|لي|مشروع|برنامج|تطبيق) +){0,8}")


OPERATIONS = {
    "زائد": "x+y", "ناقص": "x-y", "ضرب": "x*y", "في": "x*y",
    "تقسيم": "x/y", "مقسوم على": "x/y", "مقسومة على": "x/y",
}
SEPARATOR = re.compile(r" (تساوي|يساوي|من|=) ")
OPERATOR = re.compile(r" (" + "|".join(OPERATIONS) + r") ")


def custom_calculator(name):
    # Only emit a fixed expression. Never translate a free-form suffix into code.
    parts = SEPARATOR.split(name)
    if len(parts) != 3:
        return None
    title, _, formula = parts
    terms = OPERATOR.split(formula)
    fields = terms[::2]
    if not 2 <= len(fields) <= len(VARIABLES) or len(set(fields)) != len(fields):
        return None
    labels = ("حاسبة " + title, *fields)
    if any(not re.fullmatch(r"[ء-غف-ي ]{1,28}", label) for label in labels):
        return None
    reserved = {"ثم","بعد","قبل","و","أو","او","بالمئة","بالمائة","نسبة","ناقص","زائد","ضرب","تقسيم","مقسوم","مقسومة","في"}
    if any(set(label.split()) & reserved for label in fields):
        return None
    expression = VARIABLES[0] + "".join(OPERATIONS[op][1] + name
                                         for op, name in zip(terms[1::2], VARIABLES[1:]))
    return " | ".join((*labels, expression))


RESTAURANT = re.compile(
    r"(?P<kind>فيديو [إا]علاني|[إا]علان(?: فيديو)?)(?: عربي)?"
    r"(?: (?:مدته )?(?P<before>[0-9٠-٩]+) ثانية)?"
    r" (?:عن |لـ? ?)(?:ال)?مطعم(?:ي)?(?= |[|،,]|$)"
    r"(?: (?:مدته )?(?P<after>[0-9٠-٩]+) ثانية)?(?P<copy>.*)"
)


def restaurant_plan(match, details=None):
    durations = [v for v in (match["before"], match["after"]) if v]
    example = "مثال «فيديو إعلاني لمطعم | دار الياسمين | مشاوي على الفحم | احجز طاولتك»"
    if not durations and "فيديو" not in match["kind"]:
        return "clarify", "هل تريد فيديو ٣٠ ثانية أم ثلاث صور إعلانية؟ " + example
    if durations not in ([], ["30"], ["٣٠"]) or "ثانية" in match["copy"]:
        return "clarify", "مدة الفيديو المتاحة ٣٠ ثانية فقط. هل تناسبك؟ " + example
    text = match["copy"].strip()
    if text.startswith("|"):
        fields = [field.strip() for field in text[1:].split("|")]
    else:
        fields = re.split(r" *[،,] *", text.lstrip("،, "))
        labels = {"اسمه": 0, "اسم المطعم": 0, "العرض": 1, "الدعوة": 2}
        ordered = ["", "", ""]
        used = set()
        for index, field in enumerate(fields):
            label = re.match(r"^(اسمه|اسم المطعم|العرض|الدعوة)(?: *: *| +|$)", field)
            slot = labels[label[1]] if label else index
            if slot in used or slot >= len(ordered):
                return "clarify", "اكتب كل عبارة مرة واحدة. " + example
            used.add(slot)
            ordered[slot] = field[label.end():] if label else field
        fields = ordered
    if len(fields) > 3:
        return "clarify", "اكتب ثلاث عبارات فقط. " + example
    fields += [""] * (3-len(fields))
    missing = [q for q, value in zip(("ما اسم المطعم؟", "ما الطبق أو العرض؟", "كيف ندعو الزبون للحجز أو الطلب؟"), fields) if not value]
    if missing:
        if details is not None:
            details["restaurant_fields"] = fields
        return "clarify", " ".join(missing) + " " + example
    visual = TEMPLATES["مطعم"][1]
    try:
        lines = campaign_lines(visual, " | ".join(fields))
    except ValueError:
        return "clarify", "اكتب ثلاث عبارات عربية حتى ٢٤ حرفاً لكل منها. " + example
    return "campaign", visual + "\n" + " | ".join(lines)


def revise_project(spec, change):
    """Build a new proposal from a verified project, never edit the original ZIP."""
    bill = invoice.SPEC.fullmatch(spec)
    title, *fields, formula = [part.strip() for part in spec.split("|")]
    rename = re.fullmatch(r"(?:باسم|بإسم) (.+)", change)
    if rename:
        if bill:
            return invoice.propose("فواتير باسم "+rename[1])
        title = rename[1]
        if not re.fullmatch(r"[ء-غف-ي0-9 ]{1,28}", title) or title.startswith("حاسبة فواتير"):
            return "clarify", "اكتب اسماً عربياً حتى ٢٨ حرفاً."
    elif bill:
        return "clarify", "لتخصيص مشروع الفواتير اكتب «عدل مشروع 1 باسم دار الياسمين»."
    else:
        extra = re.fullmatch(r"(أضف نسبة|اضف نسبة|اطرح نسبة|أضف|اضف|اطرح) ([ء-غف-ي0-9 ]{1,28})", change)
        if not extra or len(fields)>=len(VARIABLES):
            return "clarify", "يمكن إضافة أو طرح حقل حتى ستة مدخلات. مثال «عدل مشروع 1 أضف الشحن»."
        operation, label = extra.groups()
        percent = operation.endswith("نسبة")
        if not label or label=="نسبة" or not re.search("[ء-غف-ي]", label):
            return "clarify", "ما اسم المدخل الجديد؟"
        name = ("نسبة " if percent else "") + label
        if name in fields or len(name)>28:
            return "clarify", "اختر اسماً مختلفاً حتى ٢٨ حرفاً."
        variable = VARIABLES[len(fields)]
        sign = "-" if operation.startswith("اطرح") else "+"
        formula = f"({formula})" + (f"*(1{sign}{variable}/100)" if percent else sign+variable)
        if len(formula)>96:
            return "clarify", "تجاوزت المعادلة الحد المدعوم."
        fields.append(name)
    return "calculator", " | ".join([title, *fields, formula])


def propose(text, *, details=None):
    if len(text)>400 or not text.isprintable():
        return None
    request = PREFIX.sub("", " ".join(text.split())).rstrip(".")
    restaurant = RESTAURANT.fullmatch(request)
    if restaurant:
        return restaurant_plan(restaurant, details)
    proposal = invoice.propose(request)
    if proposal:
        return proposal
    if request in ("حاسبة","صور","صورة","فيديو إعلاني","فيديو اعلاني"):
        return "clarify", "أضف موضوع الطلب، مثل حاسبة الخصم أو ثلاث صور عن البحر أو فيديو إعلاني لمقهى."
    match = re.fullmatch(r"حاسبة (.+)", request)
    if match:
        name = match[1]
        spec = CALCULATORS.get(name) or CALCULATORS.get("ال"+name) or custom_calculator(name)
        if spec:
            return "calculator", spec
        return "clarify", "ما اسم الحاسبة وكيف أحسب النتيجة؟ مثال «حاسبة الربح تساوي سعر البيع ناقص سعر الشراء». استخدم من مدخلين إلى ستة بأسماء مختلفة وعمليات من زائد وناقص وضرب وتقسيم."
    if re.match(r"^(?:صورة|صورتين|صورتان|(?:[0-9٠-٩]+|أربع|خمس|ست|سبع|ثمان|تسع|عشر) صور)(?: |$)", request) and not re.match(r"^[3٣] صور(?: |$)", request):
        return "clarify", "المتاح ثلاث صور معاً. إذا ناسبك العدد اكتب ثلاث صور عن البحر أو ثلاث صور إعلانية لمقهى | بن الصباح | قهوة طازجة | زرنا اليوم"
    combined = re.fullmatch(r"(?:(?:3|٣|ثلاث|ثلاثة) )?صور (?:إعلانية|اعلانية) و ?فيديو(?: (?:إعلاني|اعلاني))?(?: عربي)?(?: (?:30|٣٠) ثانية)? (?:عن |لـ? ?)(.+)", request)
    if combined:
        subject, _, text = combined[1].partition("|")
        try:
            visual = TEMPLATES[subject.strip()][1]
            lines = campaign_lines(visual, text)
        except (KeyError, ValueError):
            return "clarify", "اختر مشهد فيديو مدعوماً وثلاث عبارات. مثال صور إعلانية وفيديو لمقهى | بن الصباح | قهوة طازجة | زرنا اليوم"
        return "campaign", visual + "\n" + COMBINED + " | ".join(lines)
    poster = re.fullmatch(r"(?:(?:3|٣|ثلاث|ثلاثة) )?صور (?:إعلانية|اعلانية|إعلان|اعلان)(?: (?:عن |لـ? ?)?(.*))?",request)
    if poster:
        parts = [part.strip() for part in (poster[1] or "").split("|")]
        scene = TEMPLATES.get(parts[0]) or IMAGE_PLANS.get(parts[0])
        if not scene:
            return "clarify", "اختر موضوعاً مدعوماً ثم ثلاث عبارات عربية. مثال صور إعلانية لمقهى | بن الصباح | قهوة طازجة | زرنا اليوم"
        try:
            copy = " | ".join(captions("|".join(parts[1:])))
        except ValueError:
            return "clarify", "أضف اسم العلامة والوصف والدعوة مفصولة بعلامة | حتى 24 حرفاً عربياً لكل عبارة."
        return "images", scene[1] + posters.MARKER + copy
    match = re.fullmatch(r"(?:(?:3|٣|ثلاث|ثلاثة) )?صور (?:مختلفة )?(?:عن |لـ |ل )?(.+)",request)
    if match:
        if match[1] in (".",".."):
            return "clarify", "ما موضوع الصور؟"
        description = match[1]
        if "|" in description:
            return "clarify", "لإضافة نص محلي استخدم صور إعلانية لمقهى | بن الصباح | قهوة طازجة | زرنا اليوم"
        if description in IMAGE_PLANS:
            return "images", IMAGE_PLANS[description][1]
        return "images", description
    match = re.fullmatch(r"(?:فيديو (?:إعلاني|اعلاني)|إعلان فيديو|اعلان فيديو) (?:عربي )?(?:(?:مدته )?(?:30|٣٠) ثانية )?(?:عن |لـ? ?)(.+)",request)
    if match:
        subject, delimiter, custom = match[1].partition("|")
        subject = subject.strip()
        if not re.fullmatch(r"[ء-غف-ي ]{2,24}", subject) or "ثانية" in subject:
            return "clarify", "اكتب موضوعاً عربياً قصيراً، مثلاً اعملي فيديو إعلاني لمقهى على البحر. المدة المتاحة ٣٠ ثانية."
        if subject not in TEMPLATES:
            return "clarify", "أستطيع التحقق تلقائياً من مشاهد هذه الإعلانات فقط. اختر " + "، ".join(TEMPLATES) + " أو اختر صورك يدوياً من السجل."
        lines = subject+" | اكتشف التفاصيل | تواصل معنا اليوم"
        if delimiter:
            try:
                copy = custom if custom.count("|") == 2 else subject + "|" + custom
                lines = " | ".join(campaign_lines(TEMPLATES[subject][1], copy))
            except ValueError:
                return "clarify", "أضف عبارتين عربيتين تفصل بينهما | بطول 24 حرفاً لكل عبارة كحد أقصى."
        captions(lines)
        return "campaign", TEMPLATES[subject][1]+"\n"+lines
    return None
