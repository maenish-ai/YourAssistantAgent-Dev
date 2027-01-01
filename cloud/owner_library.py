"""Owner-only shortcuts to verified deliveries. Never called by public search or models."""
import hashlib
import importlib.util
import math
import os
from pathlib import Path
import shutil
import time
import ad_service
import json
import re
import secrets

import content_filter
import image_service
import planner
import posters
from artifact_store import ArtifactStore

READY = """SELECT j.rowid,j.id,j.prompt,COALESCE(p.manifest,i.manifest),p.id IS NOT NULL
    FROM jobs j LEFT JOIN projects p ON p.id=j.id AND p.state='ready'
    LEFT JOIN images i ON i.id=j.id AND i.state='ready'
    WHERE j.parent IS NULL AND j.result IS NOT NULL AND COALESCE(p.manifest,i.manifest) IS NOT NULL"""
NAME = r"[ء-غف-يA-Za-z0-9٠-٩][ء-غف-يA-Za-z0-9٠-٩ ]{0,31}"
HELP = ("اكتب «ملفاتي» ثم «افتح ملف 3» أو «احفظ مهارة 3 باسم الغروب». "
        "لعرض المهارات اكتب «مهاراتي»، ثم «كرر مهارة الغروب» لمراجعة الخطة أو «احذف مهارة الغروب».")


def init(db):
    db.execute("""CREATE TABLE IF NOT EXISTS owner_skills(
        name TEXT PRIMARY KEY, job TEXT NOT NULL, proof TEXT NOT NULL,
        provider TEXT NOT NULL, checked TEXT DEFAULT CURRENT_TIMESTAMP, revision TEXT NOT NULL)""")


def checked_plan(database, row):
    _, key, spec, raw, project = row
    info = json.loads(raw)
    store = ArtifactStore(database+".files")
    if info["cost"] != 0 or info.get("recovery") or len(spec)>800:
        raise ValueError()
    if project:
        if info["provider"]!="Wasmtime" or info["tests"]!=4 or not spec.isprintable():
            raise ValueError()
        store.read(key,info["project_sha256"]+".zip")
        action = "calculator"
    else:
        if info["screened"]!=content_filter.POLICY:
            raise ValueError()
        visual, sep, lines = spec.partition("\n")
        if sep:
            planner.campaign_lines(visual,lines.removeprefix(planner.COMBINED))
            if info["provider"]!="FFmpeg" or not info.get("scene_subject"):
                raise ValueError()
            store.read(key,info["video_sha256"]+".mp4")
            action = "campaign"
        else:
            if info["provider"]!=image_service.CLASSIC.name or not spec.isprintable() or posters.MARKER in spec:
                raise ValueError()
            records = info["artifacts"]
            if len(records)!=3 or len({r["name"] for r in records})!=3:
                raise ValueError()
            if hashlib.sha256(image_service.bundle(store,key,records)).hexdigest()!=info["archive_sha256"]:
                raise ValueError()
            action = "images"
    proof = hashlib.sha256((spec+"\0"+raw).encode()).hexdigest()
    return action, spec, info["provider"], proof


def tool_status(db):
    """Describe prerequisites without spending a provider request or loading large models."""
    provider = image_service.CLASSIC
    allowed = provider in image_service.ProviderRouter(image_service.VERIFIED_PROVIDERS).candidates("image")
    delay = max(0, math.ceil(image_service.blocked_until(db)-time.time()))
    review = image_service._review
    if not allowed:
        state = "المزوّد معطّل."
    elif not review or review[0] <= time.monotonic():
        state = "يلزم فحص الشروط قبل التوليد."
    elif review[1]:
        state = image_service.failure_message(review[1])
    else:
        state = "طابقت الوثائق الفحص الأخير. نجاح التوليد غير مضمون."
    lines = [provider.name+" • "+state,
             (f"انتظر {delay} ثانية على الأقل حسب سجل المحرّك." if delay else
              "لا انتظار مسجلاً. لا يعلن المزوّد عدد الطلبات المتبقية."),
             "قد تكون الصور عامة. لا تُرسل أوصافاً خاصة."]
    required = {
        "قراءة الصور": bool(shutil.which("java") and importlib.util.find_spec("PIL")),
        "نموذج المحتوى": Path(os.getenv("CONTENT_MODEL","")).is_file(),
        "نموذج المشهد": Path(os.getenv("SCENE_MODEL","")).is_file(),
        "الفيديو العربي": bool(shutil.which("ffmpeg") and shutil.which("ffprobe") and ad_service.FONT.is_file()),
        "عزل الحاسبات": importlib.util.find_spec("wasmtime") is not None,
    }
    lines.append("فحص محلي أولي للملفات والأدوات")
    lines.extend(name+" • "+("موجود" if present else "غير مكتمل") for name,present in required.items())
    if delay or not allowed:
        lines.append("افتح «ملفاتي» لاسترجاع نتائج سابقة دون توليد جديد.")
    lines.append(provider.documentation_url)
    return "\n".join(lines)


def command(db, database, text):
    """Return a plan response without inserting a conversation turn or scheduling work."""
    def note(message):
        return dict(action="clarify",result=message,local_note=True)

    if text=="حالة الأدوات":
        return note(tool_status(db))
    if text=="مهاراتي":
        rows=db.execute("SELECT name,provider,checked FROM owner_skills ORDER BY name")
        return note("\n".join(f"{name} • {source} • {date} UTC" for name,source,date in rows) or HELP)
    listing=re.fullmatch(r"ملفاتي(?: ([0-9٠-٩]{1,6}))?",text)
    if listing:
        page=max(1,int(listing[1] or 1))
        rows=db.execute(READY+" ORDER BY j.rowid DESC LIMIT 11 OFFSET ?",((page-1)*10,)).fetchall()
        titles=[]
        for number,_,spec,raw,project in rows[:10]:
            kind="مشروع" if project else "فيديو" if "video_sha256" in raw else "صور"
            titles.append(f"{number} • {kind} • {spec.splitlines()[-1][:64]}")
        if len(rows)>10:
            titles.append(f"للمزيد اكتب «ملفاتي {page+1}»")
        return note("\n".join(titles+[HELP, "لتطوير نسخة جديدة اكتب «عدل مشروع 1 أضف الشحن»."]))
    edit=re.fullmatch(r"(?:عدّل|عدل|طور|طوّر) مشروع ([0-9٠-٩]{1,16}) (.+)",text)
    if edit:
        row=db.execute(READY+" AND j.rowid=?",(int(edit[1]),)).fetchone()
        if not row or not row[4]:
            return note("اختر رقم مشروع جاهز من «ملفاتي».")
        try:
            _,spec,_,_=checked_plan(database,row)
            action,result=planner.revise_project(spec,edit[2])
        except (ValueError,KeyError,TypeError,OSError):
            return note("تعذّر التحقق من ملف المشروع. بقي الأصل دون تغيير.")
        return dict(action=action,result=result)
    if text.startswith(("عدّل مشروع","عدل مشروع","طور مشروع","طوّر مشروع")):
        return note("اكتب مثلاً «عدل مشروع 1 أضف الشحن» أو «عدل مشروع 1 اطرح نسبة الخصم».")
    op=re.fullmatch(r"(افتح ملف|احفظ مهارة) ([0-9٠-٩]{1,16})(?: باسم ("+NAME+r"))?",text)
    if op:
        row=db.execute(READY+" AND j.rowid=?",(int(op[2]),)).fetchone()
        if not row:
            return note("لا يوجد ملف جاهز بهذا الرقم.")
        if op[1]=="افتح ملف" and not op[3]:
            return dict(action="open_file",result=row[1])
        if op[1]!="احفظ مهارة" or not op[3]:
            return note(HELP)
        try:
            _,_,source,proof=checked_plan(database,row)
        except (ValueError,KeyError,TypeError,OSError):
            return note("لا يمكن اعتماد هذه المهمة كمهارة قابلة للتكرار.")
        saved=db.execute("""INSERT OR IGNORE INTO owner_skills(name,job,proof,provider,revision)
            SELECT ?,?,?,?,? WHERE (SELECT COUNT(*) FROM owner_skills)<100""",
            (op[3],row[1],proof,source,secrets.token_hex(6)))
        return note("حُفظت المهارة. اكتب «مهاراتي» لعرضها." if saved.rowcount else "الاسم مستخدم أو الذاكرة ممتلئة.")
    skill=re.fullmatch(r"(كرر|احذف) مهارة ("+NAME+r")",text)
    if skill:
        saved=db.execute("SELECT job,proof,revision FROM owner_skills WHERE name=?",(skill[2],)).fetchone()
        if not saved:
            return note("المهارة غير موجودة.")
        if skill[1]=="احذف":
            return note(f"لحذف الاختصار فقط دون الملف اكتب «تأكيد الحذف {saved[2]}»")
        row=db.execute(READY+" AND j.id=?",(saved[0],)).fetchone()
        try:
            action,spec,_,proof=checked_plan(database,row)
            if proof!=saved[1]:
                raise ValueError()
        except (ValueError,KeyError,TypeError,OSError):
            return note("تعذّر التحقق من المصدر المحفوظ. لم تُنفّذ المهارة.")
        db.execute("UPDATE owner_skills SET checked=CURRENT_TIMESTAMP WHERE revision=?",(saved[2],))
        return dict(action=action,result=spec)
    confirm=re.fullmatch(r"تأكيد الحذف ([a-f0-9]{12})",text)
    if confirm:
        deleted=db.execute("DELETE FROM owner_skills WHERE revision=?",(confirm[1],))
        return note("حُذف الاختصار فقط." if deleted.rowcount else "رمز غير صالح.")
    if text.startswith(("ملفاتي","افتح ملف","احفظ مهارة","كرر مهارة","احذف مهارة","تأكيد الحذف")):
        return note(HELP)
