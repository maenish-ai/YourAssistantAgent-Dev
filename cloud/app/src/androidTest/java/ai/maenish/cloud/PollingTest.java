package ai.maenish.cloud;

import java.math.BigInteger;
import org.json.JSONArray;
import org.json.JSONObject;
import org.junit.Test;
import static org.junit.Assert.*;

public class PollingTest {
    @Test public void restaurantAnswersStayInTheirSlots() {
        assertEquals("فيديو إعلاني لمطعم | دار الياسمين | مشاوي | احجز الآن",
            MainActivity.restaurantDraft(new String[]{"دار الياسمين","مشاوي","احجز الآن"}));
        assertNull(MainActivity.restaurantDraft(new String[]{"مطعم","","احجز"}));
        assertNull(MainActivity.restaurantDraft(new String[]{"مطعم","عرض | زائد","احجز"}));
    }
    @Test public void resumeRequiresFailedImageAndValidTicket() throws Exception {
        JSONObject reply=new JSONObject().put("image_state","failed").put("prompt","sea");
        assertFalse(MainActivity.canResume(reply));
        reply.put("resume_ticket","0123456789abcdef0123456789abcdef");
        assertTrue(MainActivity.canResume(reply));
        assertFalse(MainActivity.canResume(reply.put("image_state","waiting")));
        assertFalse(MainActivity.canResume(reply.put("image_state","failed").put("resume_ticket","bad")));
    }

    @Test public void prefersTopLevelPollAfterSeconds() throws Exception {
        for (String state : new String[]{"queued", "waiting"}) {
            JSONObject response = new JSONObject()
                .put("image_state", state)
                .put("poll_after_seconds", 7)
                .put("image_progress", new JSONObject().put("retry_after", 46));
            assertEquals(7000L, Polling.delayMillis(response));
        }
    }

    @Test public void fallsBackToRetryAfterForQueuedAndWaitingOnly() throws Exception {
        for (String state : new String[]{"queued", "waiting"}) {
            JSONObject older = new JSONObject()
                .put("image_state", state)
                .put("image_progress", new JSONObject().put("retry_after", 12));
            assertEquals(12000L, Polling.delayMillis(older));

            JSONObject capped = new JSONObject()
                .put("image_state", state)
                .put("image_progress", new JSONObject().put("retry_after", 3600));
            assertEquals(15000L, Polling.delayMillis(capped));
        }
        for (String state : new String[]{"packaging", "offline", "running"}) {
            JSONObject nonRetry = new JSONObject()
                .put("image_state", state)
                .put("image_progress", new JSONObject().put("retry_after", 46));
            assertEquals(2000L, Polling.delayMillis(nonRetry));
        }
    }

    @Test public void keepsTextRunningAndTranslatedTextAtDefaultRate() throws Exception {
        JSONObject text = new JSONObject()
            .put("poll_after_seconds", 15)
            .put("progress_text", "الانتظار 90 ثانية على الأقل");
        assertFalse(Polling.isImageJob(text));
        assertEquals(2000L, Polling.delayMillis(text));

        JSONObject running = new JSONObject()
            .put("image_state", "running")
            .put("poll_after_seconds", 15)
            .put("image_progress", new JSONObject().put("retry_after", 46));
        assertTrue(Polling.isImageJob(running));
        assertEquals(2000L, Polling.delayMillis(running));

        JSONObject translatedOnly = new JSONObject()
            .put("image_state", "waiting")
            .put("progress_text", "مهلة حدّ الطلبات • الانتظار 90 ثانية على الأقل");
        assertEquals(2000L, Polling.delayMillis(translatedOnly));

        assertEquals(2000L, Polling.delayMillis(null));
        assertFalse(Polling.isImageJob(new JSONObject().put("image_state", JSONObject.NULL)));
    }

    @Test public void handlesMalformedZeroNegativeAndHugeValuesWithoutThrowing() throws Exception {
        assertEquals(2000L, Polling.delayMillis("waiting", 0, 0));
        assertEquals(2000L, Polling.delayMillis("waiting", -5, -10));
        assertEquals(2000L, Polling.delayMillis("waiting", 1, 1));
        assertEquals(2000L, Polling.delayMillis("waiting", 2, 2));
        assertEquals(3000L, Polling.delayMillis("waiting", 3, null));
        assertEquals(15000L, Polling.delayMillis("waiting", 15, null));
        assertEquals(15000L, Polling.delayMillis("waiting", 16, null));
        assertEquals(15000L, Polling.delayMillis("waiting", Integer.MAX_VALUE, null));
        assertEquals(15000L, Polling.delayMillis("waiting", Long.MAX_VALUE, null));
        assertEquals(2000L, Polling.delayMillis("waiting", Long.MIN_VALUE, null));
        assertEquals(15000L, Polling.delayMillis("waiting", new BigInteger("999999999999999999999999999999"), null));
        assertEquals(2000L, Polling.delayMillis("waiting", new BigInteger("-999999999999999999999999999999"), null));

        Object[] malformed = {null, "", "10", "abc", true, false, 12.5, 15.0, new JSONObject(), new JSONArray(), JSONObject.NULL};
        for (Object bad : malformed) {
            assertEquals(2000L, Polling.delayMillis("waiting", bad, bad));
            assertEquals(9000L, Polling.delayMillis("waiting", bad, 9));
        }

        JSONObject badProgress = new JSONObject()
            .put("image_state", "waiting")
            .put("image_progress", "not-an-object");
        assertEquals(2000L, Polling.delayMillis(badProgress));

        JSONObject hugeJson = new JSONObject("{\"image_state\":\"waiting\",\"poll_after_seconds\":999999999999999999999999}");
        long hugeDelay = Polling.delayMillis(hugeJson);
        assertTrue(hugeDelay == 2000L || hugeDelay == 15000L);
    }

    @Test public void boundsTotalElapsedWaitTimeAndPollCount() {
        long start = 1000L;
        long now = start;
        int count = 0;
        while (true) {
            long delay = Polling.nextDelayMillis(true, count, start, now, 15000L);
            if (delay < 0) break;
            assertTrue(delay >= 1L && delay <= 15000L);
            now += delay;
            count++;
            assertTrue(now - start <= Polling.IMAGE_MAX_WAIT_MS);
            assertTrue(count <= Polling.IMAGE_MAX_POLLS);
        }
        assertEquals(Polling.IMAGE_MAX_WAIT_MS, now - start);
        assertEquals(54, count);

        // Final delay is clamped to the remaining elapsed-time budget.
        assertEquals(5000L, Polling.nextDelayMillis(true, 10, 0L, 795000L, 15000L));
        assertEquals(-1L, Polling.nextDelayMillis(true, 10, 0L, 800000L, 15000L));
        assertEquals(-1L, Polling.nextDelayMillis(true, 400, 0L, 1000L, 15000L));

        // Non-image jobs keep the 100-poll / 200s bound.
        assertEquals(2000L, Polling.nextDelayMillis(false, 99, 0L, 198000L, 2000L));
        assertEquals(-1L, Polling.nextDelayMillis(false, 100, 0L, 1000L, 2000L));
        assertEquals(-1L, Polling.nextDelayMillis(false, 5, 0L, 200000L, 2000L));

        // Clock moving backwards or out-of-range requested delays stay safe.
        assertEquals(2000L, Polling.nextDelayMillis(true, 0, 5000L, 1000L, 500L));
        assertEquals(15000L, Polling.nextDelayMillis(true, 0, 0L, 0L, 99999L));
    }
}
