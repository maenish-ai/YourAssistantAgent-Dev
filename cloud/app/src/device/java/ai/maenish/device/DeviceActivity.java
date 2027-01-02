package ai.maenish.device;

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
    byte[] pending;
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
        add(new TextView(this),"على هذا الجهاز فقط   •   0.3.0-local.1",14,0);
        input=add(new EditText(this),"",18,Color.WHITE);
        input.setHint("مثلاً احسب ١٢ × ٥ أو تذكر موعد الطبيب");
        input.setMinLines(2); input.setId(101);
        input.setFilters(new android.text.InputFilter[]{new android.text.InputFilter.LengthFilter(4000)});
        button("نفّذ على الجهاز",this::execute);
        output=add(new TextView(this),help,17,Color.WHITE);
        output.setTextIsSelectable(true);output.setId(102);output.setFreezesText(true);
        button("ملاحظاتي",()->output.setText(memory.getString("list","لا توجد ملاحظات")));
        button("حفظ النتيجة TXT",()->save("assistant.txt","text/plain",output.getText().toString().getBytes(UTF_8)));
        button("تصميم إعلان PNG من النص",()->poster(text()));
        button("مشروع فواتير ZIP باسم المتجر",()->invoice(text()));
        button("مسح الملاحظات",()->new AlertDialog.Builder(this).setMessage("حذف الملاحظات المحفوظة على الجهاز؟")
            .setNegativeButton("إلغاء",null).setPositiveButton("حذف",(d,i)->{
                memory.edit().clear().apply();output.setText("تم المسح");input.setText("");
            }).show());
    }
    static final String help="جرّب «قائمة خبز، تفاح» أو «احسب 120 - 35» أو «تذكر شراء القهوة». لإنشاء إعلان اكتب العنوان | العرض | الدعوة. للفواتير اكتب اسم المتجر.";
    static String calc(String s){
        StringBuilder b=new StringBuilder();
        for(char c:s.toCharArray()) b.append(Character.isDigit(c)?Character.forDigit(Character.digit(c,10),10):c);
        Matcher m=Pattern.compile("(-?[0-9]{1,14}(?:[.][0-9]{1,6})?) *([-+*/×÷]) *(-?[0-9]{1,14}(?:[.][0-9]{1,6})?)").matcher(b.toString().replace('٫','.'));
        if(!m.matches()) return "مثال للحساب  25 × 4";
        BigDecimal a=new BigDecimal(m.group(1)), v=new BigDecimal(m.group(3)),r;
        switch(m.group(2)){
            case "+":r=a.add(v);break;
            case "-":r=a.subtract(v);break;
            case "*":case "×":r=a.multiply(v);break;
            default:if(v.signum()==0)return "القسمة على صفر غير ممكنة";
                r=a.divide(v,10,RoundingMode.HALF_UP);
        }
        return r.stripTrailingZeros().toPlainString();
    }
    void execute(){
        String s=text();
        if(s.startsWith("احسب "))output.setText(calc(s.substring(5).trim()));
        else if(s.startsWith("تذكر ")||s.startsWith("احفظ ")){
            String note="• "+s.substring(5).trim();
            String old=memory.getString("list","");
            if(old.length()+note.length()>60000){output.setText("الملاحظات ممتلئة. احفظها في ملف قبل المسح.");return;}
            memory.edit().putString("list",note+"\n"+old).apply();
            input.setText("");output.setText("حُفظت على الجهاز\n"+note);
        } else if(s.equals("ملاحظاتي"))output.setText(memory.getString("list","لا توجد ملاحظات"));
        else if(s.startsWith("قائمة ")){
            StringBuilder b=new StringBuilder();
            for(String item:s.substring(6).split("[،,;؛\\n]"))if(!item.trim().isEmpty())b.append("☐ ").append(item.trim()).append("\n");
            output.setText(b.toString());
        } else if(s.startsWith("فواتير ")) invoice(s.substring(7).trim());
        else if(s.startsWith("إعلان "))poster(s.substring(6).trim());
        else output.setText(help);
    }
    void invoice(String shop){
        if(!shop.matches("[ء-غف-ي٠-٩0-9 ]{1,40}")||shop.trim().isEmpty()){output.setText("اكتب اسم المتجر بالعربية فقط");return;}
        try{
            ByteArrayOutputStream bytes=new ByteArrayOutputStream();
            try(ZipOutputStream zip=new ZipOutputStream(bytes)){
                for(String name:new String[]{"index.html","tests.csv","calculator.wat"}){
                    try(InputStream in=getAssets().open(name)){
                        ByteArrayOutputStream src=new ByteArrayOutputStream();byte[] buf=new byte[4096];int n;
                        while((n=in.read(buf))!=-1)src.write(buf,0,n);
                        zip.putNextEntry(new ZipEntry(name));
                        zip.write(src.toString("UTF-8").replace("اسم المنشأة",shop).getBytes(UTF_8));zip.closeEntry();
                    }
                }
            }
            save("invoice.zip","application/zip",bytes.toByteArray());
        }catch(IOException e){output.setText("تعذر تجهيز المشروع");}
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
        pending=data;
        try{startActivityForResult(new Intent(Intent.ACTION_CREATE_DOCUMENT).setType(type)
            .addCategory(Intent.CATEGORY_OPENABLE).putExtra(Intent.EXTRA_TITLE,name),1);}
        catch(ActivityNotFoundException e){pending=null;Toast.makeText(this,"تعذّر فتح منتقي الملفات",Toast.LENGTH_LONG).show();}
    }
    @Override protected void onActivityResult(int req,int code,Intent data){
        super.onActivityResult(req,code,data);
        byte[] bytes=pending;pending=null;
        if(code!=RESULT_OK||data==null||data.getData()==null)return;
        try{
            if(bytes==null)throw new IOException();
            try(OutputStream stream=getContentResolver().openOutputStream(data.getData(),"wt")){
                if(stream==null)throw new IOException();stream.write(bytes);
            }
            Toast.makeText(this,"تم الحفظ",Toast.LENGTH_LONG).show();
        }catch(Exception e){Toast.makeText(this,"تعذر الحفظ، أعد المحاولة",Toast.LENGTH_LONG).show();}
    }
}
