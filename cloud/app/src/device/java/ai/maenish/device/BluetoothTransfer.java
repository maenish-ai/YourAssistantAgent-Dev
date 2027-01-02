package ai.maenish.device;

import android.app.AlertDialog;
import android.bluetooth.*;
import android.content.*;
import android.net.Uri;
import android.os.*;
import java.io.*;
import java.util.*;

final class BluetoothTransfer {
    private final DeviceActivity owner;
    private Session current;
    private boolean visible;
    private static final int PICK=73,ACCESS=74;
    BluetoothTransfer(DeviceActivity owner){this.owner=owner;}
    void started(){visible=true;}
    void stopped(){
        visible=false;
        if(current!=null)current.cancel();
    }
    void choose(){
        if(Build.VERSION.SDK_INT>=31&&owner.checkSelfPermission(android.Manifest.permission.BLUETOOTH_CONNECT)!=0){
            owner.requestPermissions(new String[]{android.Manifest.permission.BLUETOOTH_CONNECT},ACCESS);return;
        }
        new AlertDialog.Builder(owner).setTitle("بلوتوث • ابدأ من الهاتف أولاً")
            .setItems(new String[]{"إرسال ملف حتى ٨ ميغابايت","استقبال ملف","طلب إجراء على الكمبيوتر","سجل الجلسات"},(d,i)->{
                if(i==1){peers(null,null);return;}
                if(i==2){actions();return;}
                if(i==3){owner.output.setText(log.isEmpty()?"السجل فارغ":log);return;}
                try{owner.startActivityForResult(new Intent(Intent.ACTION_OPEN_DOCUMENT).setType("*/*")
                    .addCategory(Intent.CATEGORY_OPENABLE).putExtra(Intent.EXTRA_LOCAL_ONLY,true),PICK);}
                catch(ActivityNotFoundException e){owner.output.setText("تعذّر اختيار ملف");}
            }).setNegativeButton("إلغاء",null).show();
    }
    private String log="";
    private void record(String event){
        log=android.text.format.DateFormat.format("HH:mm:ss",System.currentTimeMillis())+"  "+event+"\n"+log;
        if(log.length()>3000)log=log.substring(0,log.lastIndexOf('\n',3000)+1);
    }
    private void actions(){
        new AlertDialog.Builder(owner).setTitle("إجراء واحد بموافقة الكمبيوتر")
            .setItems(LocalTransfer.ACTIONS,(d,i)->{
                String draft=i==3?owner.text():"";
                try{peers(null,LocalTransfer.action(i+1,draft));}
                catch(IOException e){owner.output.setText("اكتب مسودة من سطر واحد حتى ٣٠٠ حرف دون بيانات خاصة");}
            }).setNegativeButton("إلغاء",null).show();
    }
    void permission(int code,int[] results){
        if(code!=ACCESS)return;
        if(results.length>0&&results[0]==0)choose();
        else owner.output.setText("لم يُسمح باتصال بلوتوث");
    }
    boolean picked(int code,int result,Intent data){
        if(code!=PICK)return false;
        if(result==DeviceActivity.RESULT_OK&&data!=null&&data.getData()!=null&&"content".equals(data.getData().getScheme()))peers(data.getData(),null);
        return true;
    }
    private void peers(Uri uri,byte[] action){
        try{
            BluetoothAdapter radio=owner.getSystemService(BluetoothManager.class).getAdapter();
            if(radio==null||!radio.isEnabled()){owner.output.setText("شغّل بلوتوث أولاً");return;}
            BluetoothDevice[] devices=radio.getBondedDevices().toArray(new BluetoothDevice[0]);
            if(devices.length==0){owner.output.setText("اقرن الكمبيوتر من إعدادات بلوتوث");return;}
            String[] labels=new String[devices.length];
            for(int i=0;i<labels.length;i++)labels[i]=devices[i].getAddress()+" • "+devices[i].getName();
            new AlertDialog.Builder(owner).setTitle(action!=null?"إرسال طلب إلى":uri==null?"استقبال ملف من":"إرسال الملف إلى")
                .setItems(labels,(d,i)->new AlertDialog.Builder(owner).setTitle(devices[i].getAddress())
                    .setMessage(action!=null?LocalTransfer.ACTIONS[action[0]-1]+"\n"+new String(action,3,action.length-3,java.nio.charset.StandardCharsets.UTF_8)+"\nاختر «مراجعة طلب» على الكمبيوتر.":uri==null?"السماح باستلام ملف واحد من هذا الجهاز؟":"السماح بإرسال الملف المحدد إلى هذا الجهاز؟")
                    .setNegativeButton("إلغاء",null).setPositiveButton("بدء",(dialog,n)->{
                        if(visible&&current==null){current=new Session();current.start(radio,devices[i],uri,action);}
                    }).show()).setNegativeButton("إلغاء",null).show();
        }catch(RuntimeException e){owner.output.setText("تعذّر الوصول إلى أجهزة بلوتوث المقترنة");}
    }
    private void showReceived(LocalTransfer.FileData file){
        Runnable save=()->owner.save("received."+LocalTransfer.TYPES[file.type],"application/octet-stream",file.data);
        owner.output.setText("تحققت سلامة الملف. اختر مكان الحفظ.");
        if(file.type!=3){save.run();return;}
        new AlertDialog.Builder(owner).setTitle("وصلت صورة PNG")
            .setPositiveButton("حفظ",(d,i)->save.run()).setNegativeButton("تجاهل",null)
            .setNeutralButton("معاينة",(d,i)->{
                android.graphics.BitmapFactory.Options opts=new android.graphics.BitmapFactory.Options();
                opts.inJustDecodeBounds=true;
                android.graphics.BitmapFactory.decodeByteArray(file.data,0,file.data.length,opts);
                if(!"image/png".equals(opts.outMimeType)||opts.outWidth<1||opts.outHeight<1||opts.outWidth>2400||opts.outHeight>1800){
                    owner.output.setText("الصورة غير مناسبة للمعاينة");return;
                }
                opts.inJustDecodeBounds=false;
                opts.inSampleSize=opts.outWidth>1200||opts.outHeight>1000?2:1;
                android.graphics.Bitmap bitmap=android.graphics.BitmapFactory.decodeByteArray(file.data,0,file.data.length,opts);
                if(bitmap==null){owner.output.setText("تعذّرت المعاينة");return;}
                android.widget.ImageView view=new android.widget.ImageView(owner);
                view.setAdjustViewBounds(true);view.setImageBitmap(bitmap);
                new AlertDialog.Builder(owner).setView(view).setNegativeButton("إغلاق",null)
                    .setPositiveButton("حفظ",(a,b)->save.run()).show();
            }).show();
    }
    private final class Session {
        private volatile boolean active=true;
        private volatile BluetoothServerSocket server;
        private volatile BluetoothSocket socket;
        private AlertDialog progress;
        private final Handler main=new Handler(Looper.getMainLooper());
        private final Runnable timeout=this::cancel;
        private void close(){
            try{if(server!=null)server.close();}catch(IOException ignored){}
            try{if(socket!=null)socket.close();}catch(IOException ignored){}
        }
        void cancel(){end();record("توقف");}
        void end(){
            if(!active)return;
            active=false;current=null;main.removeCallbacks(timeout);close();progress.dismiss();
            owner.output.setText("توقف نقل بلوتوث");
        }
        void start(BluetoothAdapter radio,BluetoothDevice peer,Uri uri,byte[] action){
            record(action==null?"بدء نقل ملف":"بدء طلب إجراء");
            progress=new AlertDialog.Builder(owner).setTitle("جلسة بلوتوث نشطة")
                .setMessage("ابدأ من الكمبيوتر الآن. تنتهي الجلسة خلال دقيقتين أو عند مغادرة التطبيق.\n"+peer.getAddress())
                .setNegativeButton("إيقاف",(d,i)->cancel()).setOnCancelListener(d->cancel()).show();
            main.postDelayed(timeout,120000);
            new Thread(()->{
                try{
                    LocalTransfer.FileData outgoing=null;
                    if(uri!=null){
                        String mime=owner.getContentResolver().getType(uri);
                        int kind=Arrays.asList("application/octet-stream","text/plain","application/zip","image/png","video/mp4").indexOf(mime);
                        try(InputStream in=owner.getContentResolver().openInputStream(uri)){
                            outgoing=new LocalTransfer.FileData(Math.max(0,kind),LocalTransfer.readLocal(in));
                        }
                    }
                    if(!active)return;
                    server=radio.listenUsingRfcommWithServiceRecord("Maenish File",LocalTransfer.SERVICE);
                    if(!active)return;
                    socket=server.accept(120000);
                    server.close();
                    BluetoothDevice remote=socket.getRemoteDevice();
                    if(!LocalTransfer.allowed(peer.getAddress(),remote.getAddress(),remote.getBondState()==BluetoothDevice.BOND_BONDED,active))throw new IOException();
                    InputStream in=socket.getInputStream();
                    OutputStream out=socket.getOutputStream();
                    if(action!=null){
                        out.write(65);out.flush();
                        if(in.read()!=66||!active)throw new IOException();
                        out.write(action);out.flush();
                        if(in.read()!=6)throw new IOException();
                        main.post(()->{
                            if(!active||!visible)return;
                            end();record("استلم الكمبيوتر الطلب للمراجعة");
                            owner.output.setText("وصل الطلب إلى الكمبيوتر للمراجعة. لم يُؤكّد تنفيذه.");
                        });
                        return;
                    }
                    out.write(outgoing==null?82:83);out.flush();
                    if(in.read()!=(outgoing==null?83:82))throw new IOException();
                    if(outgoing!=null){
                        LocalTransfer.send(out,outgoing);
                        if(in.read()!=6)throw new IOException();
                        finish(null,true);
                    }else{
                        LocalTransfer.FileData incoming=LocalTransfer.receive(in);
                        if(!active)return;
                        out.write(6);out.flush();
                        finish(incoming,true);
                    }
                }catch(Exception e){finish(null,false);}
                finally{close();}
            },"local-transfer").start();
        }
        void finish(LocalTransfer.FileData received,boolean ok){
            main.post(()->{
                if(!active||!visible)return;
                end();
                record(ok?"تأكيد الاستلام":"تعذّر النقل");
                if(!ok)owner.output.setText("تعذّر النقل. تحقق من الجهاز والاتجاه والحجم.");
                else if(received==null)owner.output.setText("تحقق الكمبيوتر من الملف. يبقى اختيار مكان الحفظ.");
                else showReceived(received);
            });
        }
    }
}
