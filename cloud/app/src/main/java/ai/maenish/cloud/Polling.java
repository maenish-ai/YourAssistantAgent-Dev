package ai.maenish.cloud;

import java.math.BigInteger;
import org.json.JSONObject;

final class Polling {
    static final long DEFAULT_DELAY_MS = 2000L;
    static final int MIN_DELAY_SECONDS = 2;
    static final int MAX_DELAY_SECONDS = 15;
    static final int IMAGE_MAX_POLLS = 400;
    static final int DEFAULT_MAX_POLLS = 100;
    static final long IMAGE_MAX_WAIT_MS = IMAGE_MAX_POLLS * DEFAULT_DELAY_MS;
    static final long DEFAULT_MAX_WAIT_MS = DEFAULT_MAX_POLLS * DEFAULT_DELAY_MS;

    static boolean isImageJob(JSONObject response) {
        return response != null && response.opt("image_state") instanceof String;
    }

    static long delayMillis(JSONObject response) {
        if (response == null) return DEFAULT_DELAY_MS;
        Object state = response.opt("image_state");
        Object pollAfter = response.opt("poll_after_seconds");
        JSONObject progress = response.optJSONObject("image_progress");
        Object retryAfter = progress == null ? null : progress.opt("retry_after");
        return delayMillis(state, pollAfter, retryAfter);
    }

    static long delayMillis(Object imageState, Object pollAfterSeconds, Object retryAfter) {
        if (!(imageState instanceof String)) return DEFAULT_DELAY_MS;
        String state = (String) imageState;
        if ("running".equals(state)) return DEFAULT_DELAY_MS;
        int parsed = parsePositiveSeconds(pollAfterSeconds);
        if (parsed > 0) return parsed * 1000L;
        if ("queued".equals(state) || "waiting".equals(state)) {
            int fallback = parsePositiveSeconds(retryAfter);
            if (fallback > 0) return fallback * 1000L;
        }
        return DEFAULT_DELAY_MS;
    }

    static int parsePositiveSeconds(Object raw) {
        if (raw == null || raw instanceof Boolean) return 0;
        if (raw instanceof BigInteger) {
            BigInteger value = (BigInteger) raw;
            if (value.signum() <= 0) return 0;
            if (value.compareTo(BigInteger.valueOf(MAX_DELAY_SECONDS)) >= 0) return MAX_DELAY_SECONDS;
            return Math.max(MIN_DELAY_SECONDS, value.intValue());
        }
        if (raw instanceof Byte || raw instanceof Short || raw instanceof Integer || raw instanceof Long) {
            long value = ((Number) raw).longValue();
            if (value <= 0L) return 0;
            if (value >= MAX_DELAY_SECONDS) return MAX_DELAY_SECONDS;
            return Math.max(MIN_DELAY_SECONDS, (int) value);
        }
        return 0;
    }

    static long nextDelayMillis(boolean imageJob, int count, long startedAtMs, long nowMs, long desiredDelayMs) {
        int maxPolls = imageJob ? IMAGE_MAX_POLLS : DEFAULT_MAX_POLLS;
        long maxWaitMs = imageJob ? IMAGE_MAX_WAIT_MS : DEFAULT_MAX_WAIT_MS;
        if (count >= maxPolls) return -1L;
        long elapsed = Math.max(0L, nowMs - startedAtMs);
        long remaining = maxWaitMs - elapsed;
        if (remaining <= 0L) return -1L;
        long bounded = desiredDelayMs < DEFAULT_DELAY_MS
                ? DEFAULT_DELAY_MS
                : Math.min(desiredDelayMs, MAX_DELAY_SECONDS * 1000L);
        return Math.min(bounded, remaining);
    }
}
