package ai.maenish.device;

import androidx.test.core.app.ActivityScenario;
import org.junit.Test;
import static org.junit.Assert.*;

public class DeviceTest {
    @Test public void offline() {
        assertEquals("60",DeviceActivity.calc("١٢ × ٥"));
        assertEquals("3.75",DeviceActivity.calc("٧٫٥ / ٢"));
        assertEquals("القسمة على صفر غير ممكنة",DeviceActivity.calc("5/0"));
        try (ActivityScenario<DeviceActivity> app=ActivityScenario.launch(DeviceActivity.class)) {
            app.onActivity(a->{
                a.input.setText("احسب ١٢ × ٥");
                a.execute();
                assertEquals("60",a.output.getText().toString());
                a.input.setText("تذكر شراء القهوة");
                a.execute();
                assertTrue(a.memory.contains("list"));
            });
            app.recreate();
            app.onActivity(a->{
                a.input.setText("ملاحظاتي");
                a.execute();
                assertTrue(a.output.getText().toString().contains("شراء القهوة"));
                a.memory.edit().clear().apply();
            });
        }
    }
}
