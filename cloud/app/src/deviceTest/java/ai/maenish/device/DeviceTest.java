package ai.maenish.device;

import androidx.test.core.app.ActivityScenario;
import org.junit.Test;
import static org.junit.Assert.*;

public class DeviceTest {
    @Test public void verifySavedBytes() throws Exception {
        byte[] file=new byte[LocalTransfer.MAX];
        assertTrue(ai.maenish.cloud.Attachment.matches(new java.io.ByteArrayInputStream(file),file,LocalTransfer.MAX));
        assertFalse(ai.maenish.cloud.Attachment.matches(new java.io.ByteArrayInputStream(file),file));
        byte[] expected={1,2,3};
        for(byte[] actual:new byte[][]{expected,{1,2},{1,2,3,4},{1,2,4}}){
            assertEquals(actual==expected,ai.maenish.cloud.Attachment.matches(
                new java.io.ByteArrayInputStream(actual),expected));
        }
    }
    @Test public void importTextOnly() throws Exception {
        assertEquals("",DeviceActivity.checkEdit("أ","أ","ب"));
        assertFalse(DeviceActivity.checkEdit("أ","ب","ج").isEmpty());
        assertFalse(DeviceActivity.checkEdit("أ","أ"," ").isEmpty());
        assertFalse(DeviceActivity.checkEdit("","",new String(new char[60001]).replace((char)0,'x')).isEmpty());
        for(String old:new String[]{"","ملاحظاتي السابقة","  سطر\nثانٍ  "}){
            String incoming="  تجربة نقل الملاحظات\nسطر ثانٍ 📘  ";
            String decoded=DeviceActivity.decodeNotes(new java.io.ByteArrayInputStream(incoming.getBytes(java.nio.charset.StandardCharsets.UTF_8)));
            assertEquals(incoming,decoded);
            String merged=DeviceActivity.mergeNotes(decoded,old);
            assertEquals(old,DeviceActivity.beforeImport(merged,merged.length()-old.length()));
            assertNull(DeviceActivity.beforeImport(merged,merged.length()+1));
        }
        assertEquals("ملاحظة\nثانية",DeviceActivity.decodeNotes(new java.io.ByteArrayInputStream(
            "\uFEFFملاحظة\r\nثانية".getBytes(java.nio.charset.StandardCharsets.UTF_8))));
        for(byte[] bad:new byte[][]{new byte[240001],{}, {65,0,66},{(byte)0xc3,40}}){
            try{
                DeviceActivity.decodeNotes(new java.io.ByteArrayInputStream(bad));
                fail("Invalid document accepted");
            }catch(java.io.IOException expected){}
        }
    }
    @Test public void phoneProject() throws Exception {
        assertEquals("برنامج محل هواتف بالأقساط باسم النور",DeviceActivity.restoreProject("1النور",true));
        assertEquals(DeviceActivity.restoreProject("1النور",true),DeviceActivity.restoreProject("2النور",false));
        assertEquals("",DeviceActivity.restoreProject("1<bad>",false));
        android.content.res.AssetManager assets=androidx.test.platform.app.InstrumentationRegistry.getInstrumentation().getTargetContext().getAssets();
        try(java.io.InputStream stream=assets.open("tools.tsv")){
            String table=DeviceActivity.decodeNotes(stream);
            for(String topic:new String[]{"text-to-image","video-editing","code-generation"})
                assertTrue(DeviceActivity.toolReport(topic,table).contains("رخصة الكود"));
            assertEquals("https://github.com/topics/text-to-image",DeviceActivity.topicUrl(DeviceActivity.toolTopic("افتح أدوات الصور طلب خاص")));
            assertEquals("",DeviceActivity.topicUrl("../"));
            assertEquals("",DeviceActivity.toolTopic("تذكر أدوات الفيديو"));
        }
        assertEquals(1,DeviceActivity.sceneIndex("ثلاث صور عن قارب"));
        assertEquals(-1,DeviceActivity.sceneIndex("تذكر ثلاث صور"));
        try(java.io.InputStream stream=assets.open("images.html")){
            assertTrue(DeviceActivity.decodeNotes(stream).contains("SCENE_INDEX"));
        }
        String html=new String(DeviceActivity.adEditor(assets,"عنوان|عرض|</script><script>bad()"),java.nio.charset.StandardCharsets.UTF_8);
        assertTrue(html.contains("Mp4Muxer")&&html.length()>300000);
        assertFalse(html.contains("bad()")||html.contains("LINES64")||html.contains("WIND64"));
        try{DeviceActivity.adEditor(assets,"أ||ج");fail("Blank caption");}
        catch(IllegalArgumentException expected){}
        for(boolean payments:new boolean[]{false,true}){
            byte[] bytes=DeviceActivity.projectZip(assets,"متجر النور",true,payments);
            try(java.util.zip.ZipInputStream archive=new java.util.zip.ZipInputStream(new java.io.ByteArrayInputStream(bytes))){
                assertEquals("index.html",archive.getNextEntry().getName());
                java.io.ByteArrayOutputStream doc=new java.io.ByteArrayOutputStream();
                byte[] buffer=new byte[4096];
                int n;
                while((n=archive.read(buffer))!=-1)doc.write(buffer,0,n);
                String content=doc.toString("UTF-8");
                assertTrue(content.contains("متجر النور"));
                assertTrue(content.contains("const installments="+payments+";"));
                assertEquals("README.txt",archive.getNextEntry().getName());
                assertEquals("test.cjs",archive.getNextEntry().getName());
                assertNull(archive.getNextEntry());
            }
        }
        try{DeviceActivity.projectZip(assets,"<script>",true,false);fail("Unexpected shop name");}
        catch(java.io.IOException expected){}
    }
    @Test public void offline() {
        String plan="احسب ٣٠٠ - ٥٠؛ احسب الناتج × ٢؛ قائمة توفير الناتج، مراجعة";
        assertTrue(DeviceActivity.skillResult(plan,1).endsWith("250"));
        assertTrue(DeviceActivity.skillResult(plan,2).endsWith("500"));
        assertTrue(DeviceActivity.skillResult(plan,3).contains("توفير 500"));
        assertEquals("",DeviceActivity.skillResult(plan,4));
        for(String invalid:new String[]{"احسب الناتج","احسب 1/0","قائمة أ،","احذف مهارة ميزانية","احسب 1|2"})
            assertEquals("",DeviceActivity.skillResult(invalid,1));
        assertEquals("شراء هاتف أحمد",DeviceActivity.findNotes("شراء هاتف أحمد\nشراء شاحن","احمد هاتف"));
        assertEquals("20",DeviceActivity.calc("(٢ + ٣) × ٤"));
        assertEquals("30",DeviceActivity.calc("١٥٪ من ٢٠٠"));
        assertEquals("تأكد من الأرقام والأقواس والعمليات",DeviceActivity.calc("abs(1)"));
        assertEquals("60",DeviceActivity.calc("١٢ × ٥"));
        assertEquals("3.75",DeviceActivity.calc("٧٫٥ / ٢"));
        assertEquals("القسمة على صفر غير ممكنة",DeviceActivity.calc("5/0"));
        try (ActivityScenario<DeviceActivity> app=ActivityScenario.launch(DeviceActivity.class)) {
            app.onActivity(a->{
                if("true".equals(androidx.test.platform.app.InstrumentationRegistry.getArguments().getString("upgrade")))
                    assertTrue(a.memory.getString("list","").contains("شراء القهوة"));
                a.input.setText("احسب ١٢ × ٥");
                a.execute();
                assertEquals("60",a.output.getText().toString());
                a.input.setText("تذكر شراء القهوة");
                a.execute();
                assertTrue(a.memory.contains("list"));
                a.memory.edit().putString("project","1النور").apply();
                a.memory.edit().putString("skills","ميزانية | 3 "+plan+"\n").apply();
                a.pending=new byte[]{1};a.pendingRecipe="2النور";
                a.onActivityResult(1,android.app.Activity.RESULT_CANCELED,null);
                assertNull(a.pending);assertNull(a.pendingRecipe);
            });
            app.recreate();
            app.onActivity(a->{
                a.input.setText("تابع مهارة ميزانية");a.execute();
                assertTrue(a.output.getText().toString().contains("توفير 500"));
                a.input.setText("آخر مشروع");a.execute();
                assertEquals("برنامج محل هواتف باسم النور",a.output.getText().toString());
                a.input.setText("ملاحظاتي");
                a.execute();
                assertTrue(a.output.getText().toString().contains("شراء القهوة"));
                a.memory.edit().clear().apply();
            });
        }
    }
}
