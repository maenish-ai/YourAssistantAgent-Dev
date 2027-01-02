package ai.maenish.device;

import ai.maenish.cloud.Attachment;
import android.app.*;
import android.os.Bundle;
import android.content.*;
import android.graphics.*;
import android.view.*;
import android.widget.*;
import java.io.*;
import java.math.*;
import java.util.regex.*;
import java.util.zip.*;
import static java.nio.charset.StandardCharsets.UTF_8;

public final class DeviceActivity extends Activity {
    LinearLayout panel;
    EditText input;
    TextView output;
    SharedPreferences memory;
    private android.speech.tts.TextToSpeech reader;
    private int speechSession;

    private void stopReading() {
        speechSession++;
        if(reader!=null) {
            try{reader.stop();}catch(RuntimeException ignored){}
            try{reader.shutdown();}catch(RuntimeException ignored){}
            reader=null;
        }
    }

    private void readSelection() {
        String text=output.getText().toString();
        int a=output.getSelectionStart(), b=output.getSelectionEnd();
        if(a>=0 && b>=0 && a!=b) text=text.substring(Math.min(a,b),Math.max(a,b));
        if(text.trim().isEmpty()) { notifySave("لا يوجد نص للقراءة"); return; }
        stopReading();
        final String message=text.substring(0,Math.min(text.length(),3500));
        int session=speechSession;
        try{reader=new android.speech.tts.TextToSpeech(this,code->output.post(()->{
            if(session!=speechSession || reader==null) return;
            try{
                java.util.Set<android.speech.tts.Voice> voices=code==android.speech.tts.TextToSpeech.SUCCESS ? reader.getVoices() : null;
                if(voices!=null) for(android.speech.tts.Voice voice:voices) {
                    if(!"ar".equals(voice.getLocale().getLanguage()) || voice.isNetworkConnectionRequired()
                        || voice.getFeatures().contains(android.speech.tts.TextToSpeech.Engine.KEY_FEATURE_NOT_INSTALLED)) continue;
                    if(reader.setVoice(voice)==android.speech.tts.TextToSpeech.SUCCESS &&
                        reader.speak(message,android.speech.tts.TextToSpeech.QUEUE_FLUSH,null,"reply")==android.speech.tts.TextToSpeech.SUCCESS) return;
                }
            }catch(RuntimeException unavailable){}
            stopReading();
            notifySave("ثبّت صوتاً عربياً على الجهاز للقراءة دون إنترنت");
        }));}catch(RuntimeException unavailable){stopReading();notifySave("تعذرت قراءة النص");}
    }

    private final BluetoothTransfer transfer=new BluetoothTransfer(this);
    @Override protected void onStart(){super.onStart();transfer.started();}
    @Override public void onRequestPermissionsResult(int code,String[] names,int[] results){
        super.onRequestPermissionsResult(code,names,results);transfer.permission(code,results);
    }
    @Override protected void onStop() {
        transfer.stopped();
        stopReading();
        super.onStop();
    }
    byte[] pending;
    String pendingRecipe;
    static final java.util.concurrent.atomic.AtomicLong generation=new java.util.concurrent.atomic.AtomicLong();
    private final java.util.concurrent.ExecutorService saves=java.util.concurrent.Executors.newSingleThreadExecutor();
    @Override protected void onDestroy(){
        saves.shutdown();
        super.onDestroy();
    }
    private void notifySave(String message){
        runOnUiThread(()->{
            if(!isFinishing() && !isDestroyed())Toast.makeText(this,message,Toast.LENGTH_LONG).show();
        });
    }
    int dp(int n){return Math.round(n*getResources().getDisplayMetrics().density);}
    <T extends TextView> T add(T v,String label,int size,int bg){
        v.setText(label); v.setTextSize(size);
        v.setTextColor(v instanceof Button?Color.WHITE:0xff153c42);
        v.setBackgroundColor(bg); v.setPadding(dp(14),dp(11),dp(14),dp(11));
        LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(-1,-2);
        p.bottomMargin=dp(9); panel.addView(v,p); return v;
    }
    void button(String name,Runnable run){
        add(new Button(this),name,16,0xff14695f).setOnClickListener(v->run.run());
    }
    String text(){return input.getText().toString().trim();}
    @Override public void onCreate(Bundle saved){
        super.onCreate(saved);
        memory=getSharedPreferences("notes",MODE_PRIVATE);
        ScrollView scroll=new ScrollView(this);
        panel=new LinearLayout(this);panel.setOrientation(LinearLayout.VERTICAL);
        panel.setLayoutDirection(View.LAYOUT_DIRECTION_RTL);
        panel.setPadding(dp(18),dp(42),dp(18),dp(46));
        panel.setBackgroundColor(0xffedf5f3);scroll.addView(panel);setContentView(scroll);
        add(new TextView(this),"مساعدي المحلي",26,0);
        add(new TextView(this),"الاتصال اختياري   •   2.0.0-preview.2",14,0);
        input=add(new EditText(this),"",18,Color.WHITE);
        input.setHint("مثلاً احسب ١٢ × ٥ أو تذكر موعد الطبيب");
        input.setMinLines(2); input.setId(101);
        input.setFilters(new android.text.InputFilter[]{new android.text.InputFilter.LengthFilter(4000)});
        button("نفّذ على الجهاز",this::execute);
        output=add(new TextView(this),help,17,Color.WHITE);
        output.setTextIsSelectable(true);output.setId(102);output.setFreezesText(true);
        button("قراءة النتيجة أو التحديد",this::readSelection);
        button("إيقاف الصوت",this::stopReading);
        button("بلوتوث • ملفات وطلبات",transfer::choose);
        button("تعديل الملاحظات",this::editNotes);
        button("ملاحظاتي",()->output.setText(memory.getString("list","لا توجد ملاحظات")));
        button("حفظ النتيجة TXT",()->save("assistant.txt","text/plain",output.getText().toString().getBytes(UTF_8)));
        button("تصميم إعلان PNG من النص",()->poster(text()));
        button("مشروع فواتير ZIP باسم المتجر",()->invoice(text()));
        button("فتح ملف TXT",()->{
            try{startActivityForResult(new Intent(Intent.ACTION_OPEN_DOCUMENT).setType("text/plain")
                .addCategory(Intent.CATEGORY_OPENABLE).putExtra(Intent.EXTRA_LOCAL_ONLY,true),2);}
            catch(ActivityNotFoundException e){notifySave("تعذّر فتح منتقي الملفات");}
        });
        button("مسح الملاحظات",()->new AlertDialog.Builder(this).setMessage("حذف الملاحظات المحفوظة على الجهاز؟")
            .setNegativeButton("إلغاء",null).setPositiveButton("حذف",(d,i)->{
                memory.edit().remove("undoImport").remove("list").apply();output.setText("تم المسح");input.setText("");
            }).show());
    }
    static final String help="جرّب «ثلاث صور عن البحر» أو «فيديو متجر النور | خصم اليوم | اتصل الآن». اكتب «أدوات الصور» للمقارنة أو «مهاراتي» لتخطيط خطوات متتابعة. جرّب «قائمة خبز، تفاح» أو «احسب 120 - 35» أو «تذكر شراء القهوة». لإنشاء إعلان اكتب العنوان | العرض | الدعوة. جرّب «برنامج محل هواتف باسم النور» ثم «أضف أقساط لآخر مشروع» أو «كرر آخر مشروع» أو «انس آخر مشروع».";
    // Local grammar based on d6dbf38, agent/calculator.py. Never evaluate input as code.
    static int sceneIndex(String request){
        String q=fold(request);
        if(!Pattern.compile("^(ثلاث|ثلاثة|٣|3) صور( |$)").matcher(q).find())return -1;
        String[] terms={"قارب|شراع","منار","جبال|جبل|ثلج","غاب|اشجار","حديق|زهور|ورد","صحراء|كثبان"};
        for(int i=0;i<terms.length;i++)if(Pattern.compile(terms[i]).matcher(q).find())return i+1;
        return 0;
    }
    void images(int scene){
        new AlertDialog.Builder(this).setTitle("ثلاث صور")
            .setMessage("حفظ صفحة محلية لاختيار مشهد عام من سبعة مشاهد؟ لن يُنسخ نص الطلب. التوليد الخارجي يتطلب موافقة إضافية في المتصفح.")
            .setNegativeButton("إلغاء",null).setPositiveButton("حفظ",(dialog,i)->{
                try(InputStream stream=getAssets().open("images.html")){
                    String page=decodeNotes(stream).replace("SCENE_INDEX",Integer.toString(scene));
                    output.setText("افتح الصفحة واختر المشهد الأقرب لطلبك ثم راجع الوصف قبل الإرسال.");
                    save("images.html","text/html",page.getBytes(UTF_8));
                }catch(IOException e){output.setText("تعذّر تجهيز صفحة الصور");}
            }).show();
    }
    static String toolTopic(String request){
        String q=fold(request);
        if(q.startsWith("افتح ادوات "))q=q.substring(5);
        if(!(q.equals("ادوات")||q.startsWith("ادوات ")||q.startsWith("ابحث عن ادوات ")||q.startsWith("قارن ادوات ")))return "";
        if(q.contains("فيديو")||q.contains("مونتاج"))return "video-editing";
        if(q.contains("صور")||q.contains("رسم"))return "text-to-image";
        if(q.contains("برمج")||q.contains("برامج")||q.contains("كود"))return "code-generation";
        return "help";
    }
    static String topicUrl(String topic){
        return topic.equals("video-editing")||topic.equals("code-generation")||topic.equals("text-to-image")?
            "https://github.com/topics/"+topic:"";
    }
    void offerTopic(String topic){
        String url=topicUrl(topic);
        if(url.isEmpty())return;
        new AlertDialog.Builder(this).setTitle("بحث خارجي اختياري")
            .setMessage("فتح صفحة عامة في المتصفح؟ سيرى GitHub الفئة وعنوان الاتصال دون نص طلبك.\n"+url)
            .setNegativeButton("إلغاء",null).setPositiveButton("فتح",(d,i)->{
                try{startActivity(new Intent(Intent.ACTION_VIEW,android.net.Uri.parse(url)).addCategory(Intent.CATEGORY_BROWSABLE));}
                catch(ActivityNotFoundException|SecurityException unavailable){notifySave("تعذر فتح المتصفح");}
            }).show();
    }
    static String toolReport(String topic,String table){
        String local;
        if(topic.equals("text-to-image"))local="قالب إعلان PNG. جرّب «إعلان متجر النور | خصم اليوم | اتصل الآن». توليد مشهد جديد غير متاح محلياً.";
        else if(topic.equals("video-editing"))local="قالب محلي من ثلاث صور. اكتب «فيديو متجر النور | خصم اليوم | اتصل الآن» ثم افتح ملف HTML في متصفح حديث لإنشاء MP4.";
        else if(topic.equals("code-generation"))local="جرّب «برنامج محل هواتف باسم النور» لإنشاء قالب ZIP محلي دون إرسال بيانات.";
        else return "جرّب «أدوات الصور» أو «أدوات الفيديو» أو «أدوات البرمجة».";
        String report="على الجهاز\n"+local;
        String date="",matches="";
        for(String row:table.split("\\r?\\n")){
            String[] fields=row.split("\\t",-1);
            if(fields.length!=4||!fields[0].equals(topic)||!row.matches("[a-z-]+\\t[0-9]{4}-[0-9]{2}-[0-9]{2}\\t[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+\\t[A-Za-z0-9.+-]+"))continue;
            date=fields[1];
            matches+="\n\nhttps://github.com/"+fields[2]+"\nرخصة الكود حسب GitHub  "+
                (fields[3].equals("NOASSERTION")?"غير معروفة":fields[3])+"  •  "+date;
        }
        if(matches.length()==0)return report+"\nتعذّر قراءة دليل البدائل. لم يُرسل شيء.";
        if(topic.equals("text-to-image"))report+="\n\nPollinations Classic • تطابقت وثائق الحصة في "+date+
            "\nطلب صورة عام واحد كل ٤٥ ثانية على الأقل دون حساب ضمن الحصة. قد يُنشر الوصف والصورة. الحصة المتبقية ورخصة المخرجات غير معروفتين. لا إرسال تلقائياً."+
            "\nhttps://github.com/pollinations/pollinations/blob/master/APIDOCS.md\nhttps://pollinations.ai/terms\nhttps://pollinations.ai/privacy";
        return report+"\n\nمشاريع مرشحة للمراجعة فقط\nتكلفة الخدمة والحصة وشروط الأتمتة والخصوصية والتوافق مع ٤ جيجابايت غير مؤكدة لكل مشروع."+matches+
            "\n\nالجهاز المقترن غير متاح. لم يُثبّت أي برنامج. للبحث الخارجي اكتب «افتح أدوات» ثم الفئة وراجع الرابط قبل الموافقة.";
    }
    static String skillStep(String step,String previous){
        if(step.startsWith("احسب ")){
            String expression=step.substring(5).trim().replace("الناتج",previous);
            String value=calc(expression);
            return value.matches("-?[0-9]+([.][0-9]+)?")?value:"";
        }
        if(step.startsWith("قائمة ")){
            String items=step.substring(6).trim().replace("الناتج",previous);
            String result="";
            for(String item:items.split("[،,]",-1)){
                if(item.trim().length()==0)return "";
                result+=(result.length()==0?"":"\n")+"☐ "+item.trim();
            }
            return result;
        }
        return "";
    }
    // Only replay pure local operations. Saved text is never dispatched to the general command handler.
    static String skillResult(String plan,int count){
        if(plan.length()>1200||Pattern.compile("[\\p{Cc}\\p{Cf}|]").matcher(plan).find())return "";
        String[] steps=plan.split("؛",-1);
        if(steps.length>8||count<1||count>steps.length)return "";
        String previous="",report="";
        for(int i=0;i<count;i++){
            String step=steps[i].trim();
            if(step.length()>160||(i==0&&step.contains("الناتج")))return "";
            if(step.contains("الناتج")&&!previous.matches("-?[0-9]+([.][0-9]+)?"))return "";
            previous=skillStep(step,previous);
            if(previous.length()==0||previous.length()>1000)return "";
            report+=(i==0?"":"\n\n")+(i+1)+". "+step+"\n"+previous;
        }
        return report;
    }
    static final String tips="اكتب «احفظ مهارة ميزانية: احسب ٣٠٠ - ٥٠؛ احسب الناتج × ٢؛ قائمة توفير الناتج، مراجعة» ثم «شغل مهارة ميزانية» و«تابع مهارة ميزانية». اكتب «مهاراتي» للعرض أو «احذف مهارة ميزانية» للحذف.";
    boolean handleSkill(String command){
        boolean list=command.equals("مهاراتي");
        boolean save=command.startsWith("احفظ مهارة ");
        boolean remove=command.startsWith("احذف مهارة ");
        boolean resume=command.startsWith("تابع مهارة ");
        if(!list&&!save&&!remove&&!resume&&!command.startsWith("شغل مهارة "))return false;
        String old=memory.getString("skills","");
        if(list){output.setText(old.length()==0?tips:old+"\n\n"+tips);return true;}
        String body=command.substring(command.indexOf("مهارة ")+"مهارة ".length()).trim();
        int colon=body.indexOf(":");
        String name=(save&&colon>=0?body.substring(0,colon):body).trim();
        if(name.isEmpty()||!name.matches("[ء-غف-ي٠-٩0-9 ]{1,30}")){output.setText(tips);return true;}
        String others="",found="";
        for(String row:old.split("\n")){
            if(row.startsWith(name+" | "))found=row.substring(name.length()+3);
            else if(row.length()>0)others+=row+"\n";
        }
        if(!save&&found.length()==0){output.setText("هذه المهارة غير محفوظة");return true;}
        if(!save&&(found.length()<3||found.charAt(1)!=' ')){output.setText("أعد حفظ المهارة");return true;}
        String plan=save?(colon<0?"":body.substring(colon+1).trim()):found.substring(2);
        String[] steps=plan.split("؛",-1);
        int done=resume?found.charAt(0)-'0':0;
        if(!remove&&skillResult(plan,steps.length).length()==0){
            output.setText("راجع الخطوات. المسموح حتى ٨ عمليات حساب وقوائم محلية مفصولة بعلامة ؛\n"+tips);return true;
        }
        if(resume&&done==steps.length){output.setText("اكتملت المهارة\n"+skillResult(plan,done));return true;}
        if(done<0||done>steps.length){output.setText("أعد حفظ المهارة");return true;}
        int next=save||remove?0:done+1;
        String updated=(remove?"":name+" | "+next+" "+plan+"\n")+others;
        if(updated.length()>16000){output.setText("مساحة المهارات ممتلئة");return true;}
        String question=remove?"حذف المهارة وتقدمها؟":save?(found.length()>0?"استبدال المهارة وتصفير تقدمها؟":"حفظ الخطة على الجهاز؟"):
            "تنفيذ الخطوة "+next+" من "+steps.length+"؟"+(!resume&&found.charAt(0)!='0'?" سيبدأ التنفيذ من جديد.":"");
        String message=remove?"تم حذف المهارة":save?"حُفظت المهارة. اكتب شغل مهارة "+name:
            skillResult(plan,next)+(next==steps.length?"\nاكتملت المهارة":"\nتابع مهارة "+name);
        new AlertDialog.Builder(this).setTitle(name).setMessage(question+"\n"+plan.replace("؛","\n"))
            .setNegativeButton("إلغاء",null).setPositiveButton("تأكيد",(d,i)->{
                if(!old.equals(memory.getString("skills",""))){output.setText("تغيّرت المهارات، أعد الطلب");return;}
                memory.edit().putString("skills",updated).apply();
                output.setText(message);
            }).show();
        return true;
    }
    static final class Arithmetic {
        final String source;
        int pos;
        Arithmetic(String s){source=s;}
        boolean take(char c){
            while(pos<source.length() && source.charAt(pos)==' ')pos++;
            if(pos==source.length() || source.charAt(pos)!=c)return false;
            pos++;return true;
        }
        BigDecimal sum(){
            BigDecimal value=product();
            for(;;){
                if(take('+'))value=value.add(product(),MathContext.DECIMAL128);
                else if(take('-'))value=value.subtract(product(),MathContext.DECIMAL128);
                else return value;
            }
        }
        BigDecimal product(){
            BigDecimal value=atom();
            for(;;){
                if(take('*'))value=value.multiply(atom(),MathContext.DECIMAL128);
                else if(take('/')){
                    BigDecimal denominator=atom();
                    if(denominator.signum()==0)throw new ArithmeticException();
                    value=value.divide(denominator,MathContext.DECIMAL128);
                }else return value;
            }
        }
        BigDecimal atom(){
            if(take('+'))return atom();
            if(take('-'))return atom().negate();
            if(take('(')){
                BigDecimal n=sum();
                if(!take(')'))throw new IllegalArgumentException();
                return n;
            }
            int start=pos;
            while(pos<source.length() && "0123456789.".indexOf(source.charAt(pos))>=0)pos++;
            if(start==pos || pos-start>20)throw new IllegalArgumentException();
            return new BigDecimal(source.substring(start,pos));
        }
    }
    static String calc(String s){
        if(s.length()>160)return "التعبير طويل";
        StringBuilder b=new StringBuilder();
        for(char c:s.toCharArray())b.append(Character.isDigit(c)?Character.forDigit(Character.digit(c,10),10):c);
        String normalized=b.toString().replace('٫','.').replace('×','*').replace('÷','/').replace('−','-').replace('٪','%').replace('\t',' ');
        normalized=normalized.replaceFirst("(?i)^([+-]?(?:[0-9]+(?:[.][0-9]+)?|[.][0-9]+)) *% *(?:من|of) +([+-]?(?:[0-9]+(?:[.][0-9]+)?|[.][0-9]+))$","($1/100)*($2)");
        Arithmetic a=new Arithmetic(normalized);
        try{
            BigDecimal result=a.sum();
            a.take(' ');
            if(a.pos!=normalized.length())throw new IllegalArgumentException();
            return result.setScale(10,RoundingMode.HALF_UP).stripTrailingZeros().toPlainString();
        }catch(ArithmeticException e){return "القسمة على صفر غير ممكنة";}
        catch(IllegalArgumentException e){return "تأكد من الأرقام والأقواس والعمليات";}
    }
    static String fold(String text){
        return text.replaceAll("[ـً-ٰٟ]","").replaceAll("[أإآٱ]","ا").replace('ى','ي').toLowerCase(java.util.Locale.ROOT);
    }
    static String findNotes(String notes,String query){
        java.util.Set<String> terms=new java.util.LinkedHashSet<>();
        for(String word:fold(query).split("\\s+"))if(!word.isEmpty())terms.add(word);
        if(terms.isEmpty()||terms.size()>8)return "أدخل من كلمة إلى ثماني كلمات";
        StringBuilder result=new StringBuilder();
        int count=0;
        for(String line:notes.split("\n")){
            String text=fold(line);
            boolean matched=true;
            for(String word:terms)if(!text.contains(word)){matched=false;break;}
            if(matched){
                result.append(line.trim()).append("\n");
                if(++count==30)break;
            }
        }
        return count==0?"لم أجد ملاحظة مطابقة":result.toString().trim();
    }
    static String restoreProject(String recipe,boolean upgrade){
        if(!recipe.matches("[12][ء-غف-ي٠-٩0-9 ]{1,40}")||recipe.substring(1).trim().isEmpty())return "";
        return "برنامج محل هواتف"+(upgrade||recipe.charAt(0)=='2'?" بالأقساط":"")+" باسم "+recipe.substring(1);
    }
    void execute(){
        String s=text();
        String topic=toolTopic(s);
        if(!topic.isEmpty()){
            try(InputStream stream=getAssets().open("tools.tsv")){
                output.setText(toolReport(topic,decodeNotes(stream)));
                if(fold(s).startsWith("افتح ادوات "))offerTopic(topic);
            }catch(IOException e){output.setText("تعذّر فتح دليل الأدوات");}
            return;
        }
        int scene=sceneIndex(s);if(scene>=0){images(scene);return;}
        if(s.equals("تراجع عن الاستيراد")){undoImport();return;}
        if(handleSkill(s))return;
        if(s.matches("[اإ]نس[َ]? [آا]خر مشروع")){
            new AlertDialog.Builder(this).setMessage("مسح وصف المشروع فقط وإبقاء الملفات؟")
                .setNegativeButton("إلغاء",null).setPositiveButton("مسح",(d,i)->{
                    generation.incrementAndGet();
                    memory.edit().remove("project").apply();
                    output.setText("مُسح وصف المشروع");
                }).show();
            return;
        }
        if(s.matches("(?:كرر |[أا]ضف [أا]قساط ل)?[آا]خر مشروع")){
            boolean show=s.startsWith("آخر")||s.startsWith("اخر");
            s=restoreProject(memory.getString("project",""),s.contains("قساط"));
            if(s.isEmpty()){output.setText("لا يوجد مشروع محفوظ");return;}
            if(show){output.setText(s);return;}
        }
        String expr=s.replaceFirst("(?i)^(?:احسب(?: +لي)?|أحسب(?: +لي)?|كم +يساوي|قديش +بيطلع|calculate|/calc|/احسب) +","");
        if(!expr.equals(s))output.setText(calc(expr.replaceFirst("[؟?]$","").trim()));
        else if(s.startsWith("تذكر ")||s.startsWith("احفظ ")){
            String note="• "+s.substring(5).trim();
            String old=memory.getString("list","");
            if(old.length()+note.length()+1>60000){output.setText("الملاحظات ممتلئة. احفظها في ملف قبل المسح.");return;}
            memory.edit().remove("undoImport").putString("list",note+"\n"+old).apply();
            input.setText("");output.setText("حُفظت على الجهاز\n"+note);
        } else if(s.equals("ملاحظاتي"))output.setText(memory.getString("list","لا توجد ملاحظات"));
        else if(s.equals("تعديل الملاحظات"))editNotes();
        else if(s.startsWith("قائمة ")){
            StringBuilder b=new StringBuilder();
            for(String item:s.substring(6).split("[،,;؛\\n]"))if(!item.trim().isEmpty())b.append("☐ ").append(item.trim()).append("\n");
            output.setText(b.toString());
        } else if(s.startsWith("فواتير ")) invoice(s.substring(7).trim());
        else if(s.startsWith("فيديو "))video(s.substring(6));
        else if(s.startsWith("إعلان "))poster(s.substring(6).trim());
        else if(s.startsWith("ابحث في ملاحظاتي "))output.setText(findNotes(memory.getString("list",""),s.substring("ابحث في ملاحظاتي ".length()).trim()));
        else if(s.matches(".*(?:محل|متجر) (?:ال)?(?:هواتف|تليفونات|جوالات|موبايلات).*")){
            String[] parts=s.split(" باسم ",-1);
            if(parts.length>2){output.setText("حدد اسماً واحداً للمتجر");return;}
            String shop=parts.length==2?parts[1].trim():"متجر الهواتف";
            boolean payments=parts[0].matches(".*[أا]قساط.*");
            if(!shop.matches("[ء-غف-ي٠-٩0-9 ]{1,40}")){output.setText("اكتب اسم المتجر بالعربية حتى ٤٠ حرفاً");return;}
            new AlertDialog.Builder(this).setTitle(shop)
                .setMessage("إنشاء مشروع محلي للمخزون والمبيعات والفواتير والديون والتقارير"+(payments?" والأقساط":"")+
                ". سنحفظ اسم المتجر والإصدار محلياً بعد التحقق. فك الضغط في مجلد جديد وافتح index.html. لن تُنقل بيانات متجر سابق إلا باسترجاع نسخة JSON.")
                .setNegativeButton("إلغاء",null).setPositiveButton("إنشاء ZIP",(dialog,i)->{
                    try{save(payments?"phones-v2.zip":"phones-v1.zip","application/zip",projectZip(getAssets(),shop,true,payments),(payments?"2":"1")+shop);}
                    catch(IOException e){notifySave("تعذر تجهيز المشروع");}
                }).show();
            return;
        }
        else output.setText(help);
    }
    void invoice(String shop){
        if(!shop.matches("[ء-غف-ي٠-٩0-9 ]{1,40}")||shop.trim().isEmpty()){output.setText("اكتب اسم المتجر بالعربية فقط");return;}
        try{
            save("invoice.zip","application/zip",projectZip(getAssets(),shop,false,false));
        }catch(IOException e){output.setText("تعذر تجهيز المشروع");}
    }
    static byte[] projectZip(android.content.res.AssetManager assets,String shop,boolean phones,boolean payments)throws IOException{
        if(!shop.matches("[ء-غف-ي٠-٩0-9 ]{1,40}")||shop.trim().isEmpty())throw new IOException();
        String[] files=phones?new String[]{"index.html","README.txt","test.cjs"}:new String[]{"index.html","tests.csv","calculator.wat"};
        ByteArrayOutputStream bytes=new ByteArrayOutputStream();
        try(ZipOutputStream zip=new ZipOutputStream(bytes)){
            for(String name:files){
                try(InputStream in=assets.open((phones?"shop/":"")+name)){
                    ByteArrayOutputStream src=new ByteArrayOutputStream();byte[] buf=new byte[4096];int n;
                    while((n=in.read(buf))!=-1)src.write(buf,0,n);
                    String content=src.toString("UTF-8").replace("اسم المنشأة",shop);
                    if(phones&&payments)content=content.replace("const installments=false;","const installments=true;");
                    zip.putNextEntry(new ZipEntry(name));
                    zip.write(content.getBytes(UTF_8));zip.closeEntry();
                }
            }
        }
        return bytes.toByteArray();
    }
    static byte[] adPart(android.content.res.AssetManager assets,String name)throws IOException{
        try(InputStream in=assets.open("ad/"+name)){
            return LocalTransfer.readLocal(in);
        }
    }
    static byte[] adEditor(android.content.res.AssetManager assets,String request)throws IOException{
        String[] lines=request.split("[|]",-1);
        if(lines.length!=3)throw new IllegalArgumentException();
        for(int i=0;i<3;i++){
            lines[i]=lines[i].trim();
            if(lines[i].isEmpty()||lines[i].length()>32||Pattern.compile("\\p{Cc}").matcher(lines[i]).find())throw new IllegalArgumentException();
        }
        java.util.Base64.Encoder encoder=java.util.Base64.getEncoder();
        return new String(adPart(assets,"editor.html"),UTF_8)
            .replace("/*LICENSE*/","/*"+new String(adPart(assets,"LICENSE.txt"),UTF_8)+"*/")
            .replace("/*MUX*/",new String(adPart(assets,"mux.js"),UTF_8))
            .replace("WIND64",encoder.encodeToString(adPart(assets,"wind.aac")))
            .replace("LINES64",encoder.encodeToString(String.join("\n",lines).getBytes(UTF_8))).getBytes(UTF_8);
    }
    void video(String request){
        try{
            byte[] editor=adEditor(getAssets(),request);
            output.setText("افتح القالب المحفوظ بمتصفح يدعم WebCodecs واختر ثلاث صور ثم أنشئ واحفظ MP4. المدة ٣٠ ثانية مع صوت هواء.");
            save("advert.html","text/html",editor);
        }catch(IllegalArgumentException e){output.setText("فيديو متجر النور | خصم اليوم | اتصل الآن • حتى ٣٢ حرفاً للعبارة");}
        catch(IOException e){output.setText("تعذّر تجهيز قالب الفيديو");}
    }
    void poster(String text){
        String[] lines=text.split("[|]",-1);
        if(lines.length!=3){output.setText("مثال   متجر الورد | خصم ٢٠٪ | اطلب اليوم");return;}
        for(String s:lines)if(s.trim().isEmpty()||s.length()>32||s.contains("\n")){output.setText("اكتب ثلاث عبارات حتى ٣٢ حرفاً لكل منها");return;}
        Bitmap bitmap=Bitmap.createBitmap(1080,1350,Bitmap.Config.ARGB_8888);
        Canvas c=new Canvas(bitmap);Paint p=new Paint(Paint.ANTI_ALIAS_FLAG);
        c.drawColor(0xff103946);p.setColor(0xff17535c);c.drawCircle(900,90,480,p);
        p.setColor(0xffefbf74);c.drawCircle(160,250,66,p);c.drawRoundRect(96,945,984,1110,82,82,p);
        p.setTextAlign(Paint.Align.CENTER);p.setFakeBoldText(true);
        for(int i=0;i<3;i++){
            String line=lines[i].trim();p.setTextSize(i==1?112:68);
            p.setTextSize(p.getTextSize()*Math.min(1f,800f/p.measureText(line)));
            p.setColor(i==0?Color.WHITE:i==1?0xffefbf74:0xff103946);
            c.drawText(line,540,new int[]{490,740,1028}[i]-(p.ascent()+p.descent())/2,p);
        }
        ByteArrayOutputStream out=new ByteArrayOutputStream();
        bitmap.compress(Bitmap.CompressFormat.PNG,100,out);bitmap.recycle();
        save("poster.png","image/png",out.toByteArray());
    }
    void save(String name,String type,byte[] data){
        save(name,type,data,null);
    }
    void save(String name,String type,byte[] data,String recipe){
        pendingRecipe=recipe;
        pending=data;
        try{startActivityForResult(new Intent(Intent.ACTION_CREATE_DOCUMENT).setType(type)
            .addCategory(Intent.CATEGORY_OPENABLE).putExtra(Intent.EXTRA_TITLE,name),1);}
        catch(ActivityNotFoundException e){pending=null;pendingRecipe=null;Toast.makeText(this,"تعذّر فتح منتقي الملفات",Toast.LENGTH_LONG).show();}
    }
    static String decodeNotes(InputStream in)throws IOException{
        if(in==null)throw new IOException();
        byte[] bytes=new byte[240001];
        int length=0;
        while(length<bytes.length){
            int n=in.read(bytes,length,bytes.length-length);
            if(n==-1)break;
            if(n==0)throw new IOException();
            length+=n;
        }
        if(length==bytes.length)throw new IOException();
        String text=UTF_8.newDecoder().decode(java.nio.ByteBuffer.wrap(bytes,0,length)).toString();
        if(text.startsWith("\uFEFF"))text=text.substring(1);
        text=text.replace("\r\n","\n").replace('\r','\n');
        for(int i=0;i<text.length();i++){
            char c=text.charAt(i);
            if(Character.isISOControl(c)&&c!='\t'&&c!='\n')throw new IOException();
        }
        if(text.trim().isEmpty()||text.length()>60000)throw new IOException();
        return text;
    }
    static String checkEdit(String original,String current,String draft){
        if(!original.equals(current))return "تغيّرت الملاحظات. انسخ تعديلاتك وأعد فتح المحرر.";
        if(draft.trim().isEmpty())return "للحذف الكامل استخدم مسح الملاحظات";
        if(draft.length()>60000)return "الحد الأقصى ٦٠ ألف حرف";
        for(int i=0;i<draft.length();i++){
            char c=draft.charAt(i);
            if(Character.isISOControl(c)&&c!='\t'&&c!='\r'&&c!='\n')return "النص يحتوي على محارف تحكم";
        }
        return "";
    }
    void editNotes(){
        String original=memory.getString("list","");
        EditText editor=new EditText(this);
        editor.setMinLines(4);editor.setMaxLines(10);
        editor.setGravity(Gravity.TOP|Gravity.START);
        editor.setText(original);
        editor.setImeOptions(android.view.inputmethod.EditorInfo.IME_FLAG_NO_PERSONALIZED_LEARNING);
        AlertDialog dialog=new AlertDialog.Builder(this).setTitle("ملاحظاتي على الجهاز")
            .setView(editor).setNegativeButton("إلغاء",null).setPositiveButton("تأكيد الحفظ",null).create();
        dialog.setOnShowListener(d->dialog.getButton(AlertDialog.BUTTON_POSITIVE).setOnClickListener(v->{
            String draft=editor.getText().toString();
            String error=checkEdit(original,memory.getString("list",""),draft);
            if(!error.isEmpty()){editor.setError(error);return;}
            if(!draft.equals(original))memory.edit().remove("undoImport").putString("list",draft).apply();
            output.setText(draft);
            dialog.dismiss();
        }));
        dialog.show();
    }
    static String mergeNotes(String incoming,String old){
        if(old.isEmpty())return incoming;
        return incoming+(incoming.endsWith("\n")?"":"\n")+old;
    }
    static String beforeImport(String current,int prefix){
        return prefix<1||prefix>current.length()?null:current.substring(prefix);
    }
    void undoImport(){
        String current=memory.getString("list","");
        int prefix=memory.getInt("undoImport",-1);
        String old=beforeImport(current,prefix);
        if(old==null){output.setText("لا يوجد استيراد قابل للتراجع بعد آخر تعديل");return;}
        new AlertDialog.Builder(this).setTitle("تراجع عن الاستيراد")
            .setMessage("إزالة آخر نص مستورد فقط؟ سيبقى الملف الأصلي كما هو.")
            .setNegativeButton("إلغاء",null).setPositiveButton("تراجع",(d,i)->{
                if(!current.equals(memory.getString("list",""))||memory.getInt("undoImport",-1)!=prefix){
                    output.setText("تغيّرت الملاحظات، أعد المحاولة");return;
                }
                SharedPreferences.Editor edit=memory.edit().remove("undoImport");
                if(old.isEmpty())edit.remove("list");else edit.putString("list",old);
                edit.apply();
                output.setText(old.isEmpty()?"لا توجد ملاحظات":old);
            }).show();
    }
    void previewNotes(String incoming){
        if(isFinishing()||isDestroyed())return;
        String old=memory.getString("list","");
        new AlertDialog.Builder(this).setTitle("معاينة ملف نصي").setMessage(incoming)
            .setNeutralButton("عرض فقط",(d,i)->output.setText(incoming))
            .setNegativeButton("إلغاء",null).setPositiveButton("إضافة إلى ملاحظاتي",(d,i)->{
                if(old.equals(incoming)||old.startsWith(incoming.endsWith("\n")?incoming:incoming+"\n")){
                    notifySave("النص موجود بالفعل في بداية الملاحظات");return;
                }
                String combined=mergeNotes(incoming,old);
                if(combined.length()>60000){notifySave("مساحة الملاحظات لا تكفي، لم يتغير المحتوى.");return;}
                if(!old.equals(memory.getString("list",""))){notifySave("تغيّرت الملاحظات، أعد المعاينة.");return;}
                memory.edit().putInt("undoImport",combined.length()-old.length()).putString("list",combined).apply();
                output.setText("تمت الإضافة. للتراجع قبل أي تعديل اكتب «تراجع عن الاستيراد».\n"+combined);
            }).show();
    }
    @Override protected void onActivityResult(int req,int code,Intent data){
        super.onActivityResult(req,code,data);
        if(transfer.picked(req,code,data))return;
        if(req==2){
            if(code!=RESULT_OK||data==null||data.getData()==null||!"content".equals(data.getData().getScheme()))return;
            saves.execute(()->{
                try(InputStream in=getContentResolver().openInputStream(data.getData())){
                    String incoming=decodeNotes(in);
                    runOnUiThread(()->previewNotes(incoming));
                }catch(Exception e){notifySave("اختر ملف TXT بترميز UTF-8 حتى ٢٤٠ كيلوبايت.");}
            });
            return;
        }
        byte[] bytes=pending;pending=null;
        String recipe=pendingRecipe;pendingRecipe=null;
        if(code!=RESULT_OK||data==null||data.getData()==null)return;
        android.net.Uri uri=data.getData();
        if(bytes==null || !"content".equals(uri.getScheme())){
            notifySave("أعد اختيار الملف للحفظ");return;
        }
        long token=recipe==null?0:generation.incrementAndGet();
        saves.execute(()->{
            try(OutputStream stream=getContentResolver().openOutputStream(uri,"wt")){
                if(stream==null)throw new IOException();
                stream.write(bytes);
            }catch(Exception e){notifySave("تعذر الحفظ، أعد المحاولة");return;}
            try(InputStream stream=getContentResolver().openInputStream(uri)){
                if(!Attachment.matches(stream,bytes,LocalTransfer.MAX)){notifySave("لم تتطابق النسخة المحفوظة، اختر وجهة أخرى");return;}
            }catch(Exception e){notifySave("اكتملت الكتابة وتعذرت إعادة القراءة للتحقق");return;}
            runOnUiThread(()->{
                if(recipe!=null&&generation.get()==token)memory.edit().putString("project",recipe).apply();
                notifySave("تم الحفظ والتحقق من الملف");
            });
        });
    }
}
