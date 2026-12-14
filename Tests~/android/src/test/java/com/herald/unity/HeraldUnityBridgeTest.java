package com.herald.unity;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertNotNull;
import static org.junit.Assert.assertNull;

import com.herald.sdk.DeviceDataCollection;
import com.herald.sdk.HeraldOptions;
import com.herald.sdk.LogLevel;

import android.app.Activity;
import android.app.Application;
import android.os.Bundle;

import java.util.ArrayList;
import java.util.Arrays;
import java.util.List;
import java.util.LinkedHashMap;
import java.util.Map;

import org.junit.Test;

public class HeraldUnityBridgeTest {
    @Test
    public void readsHeraldCoreLifecycleCallbacks() throws Exception {
        // The bridge replays the activity lifecycle through this private field; a herald-core bump that renames it fails here.
        assertNotNull(HeraldUnityBridge.sdkLifecycle());
    }

    /** Records the callbacks the bridge replays into herald-core. */
    static final class Recorder implements Application.ActivityLifecycleCallbacks {
        final List<String> calls = new ArrayList<>();
        @Override public void onActivityStarted(Activity a) { calls.add("started"); }
        @Override public void onActivityResumed(Activity a) { calls.add("resumed"); }
        @Override public void onActivityCreated(Activity a, Bundle b) {}
        @Override public void onActivityPaused(Activity a) {}
        @Override public void onActivityStopped(Activity a) {}
        @Override public void onActivitySaveInstanceState(Activity a, Bundle b) {}
        @Override public void onActivityDestroyed(Activity a) {}
    }

    @Test
    public void replaysStartAndResumeHeraldCoreMissed() {
        Activity activity = new Activity();
        Recorder sdk = new Recorder();
        HeraldUnityBridge.replayMissed(sdk, activity, new HeraldUnityBridge.LifecycleProbe(activity));
        assertEquals(Arrays.asList("started", "resumed"), sdk.calls);
    }

    @Test
    public void neverReplaysWhatHeraldCoreAlreadySaw() {
        Activity activity = new Activity();
        Activity other = new Activity();
        HeraldUnityBridge.LifecycleProbe probe = new HeraldUnityBridge.LifecycleProbe(activity);
        probe.onActivityStarted(other); // another activity doesn't count
        probe.onActivityStarted(activity);
        Recorder startedOnly = new Recorder();
        HeraldUnityBridge.replayMissed(startedOnly, activity, probe);
        assertEquals(Arrays.asList("resumed"), startedOnly.calls);

        probe.onActivityResumed(activity);
        Recorder both = new Recorder();
        HeraldUnityBridge.replayMissed(both, activity, probe);
        assertEquals(new ArrayList<String>(), both.calls);
    }

    @Test
    public void mapsJsonToPlainJavaValues() {
        Map<String, Object> m = HeraldUnityBridge.map("{\"plan\":\"pro\",\"n\":3,\"x\":1.5,\"ok\":true,\"none\":null,\"tags\":[\"a\",\"b\"],\"o\":{\"k\":\"v\"}}");
        Map<String, Object> inner = new LinkedHashMap<>();
        inner.put("k", "v");
        assertEquals("pro", m.get("plan"));
        assertEquals(3, m.get("n"));
        assertEquals(1.5, ((Number) m.get("x")).doubleValue(), 0); // Android's org.json gives Double, the JVM test jar BigDecimal
        assertEquals(true, m.get("ok"));
        assertNull(m.get("none"));
        assertEquals(true, m.containsKey("none"));
        assertEquals(Arrays.asList("a", "b"), m.get("tags"));
        assertEquals(inner, m.get("o"));
        assertEquals(0, HeraldUnityBridge.map("").size());
    }

    @Test
    public void readsOptions() {
        HeraldOptions o = HeraldUnityBridge.options("{\"deviceDataCollection\":\"minimal\",\"logLevel\":\"debug\",\"flushIntervalSeconds\":5,\"flushAt\":7,\"inAppMinimumIntervalSeconds\":9,\"trackLifecycleEvents\":false,\"trackDeepLinks\":false}");
        assertEquals(DeviceDataCollection.MINIMAL, o.getDeviceDataCollection());
        assertEquals(LogLevel.DEBUG, o.getLogLevel());
        assertEquals(5L, o.getFlushIntervalSeconds());
        assertEquals(7, o.getFlushAt());
        assertEquals(9L, o.getInAppMinimumIntervalSeconds());
        assertEquals(false, o.getTrackLifecycleEvents());
        assertEquals(false, o.getTrackDeepLinks());
        assertEquals(new HeraldOptions(), HeraldUnityBridge.options("{}"));
    }

    // Audit K2-06: external-push capture can be turned off; timeouts arrive in seconds and round up to minutes.
    @Test
    public void readsExternalPushesAndSessionTimeouts() {
        HeraldOptions o = HeraldUnityBridge.options("{\"trackExternalPushes\":false,\"foregroundSessionTimeoutSeconds\":45,\"backgroundSessionTimeoutSeconds\":120}");
        assertEquals(false, o.getTrackExternalPushes());
        assertEquals(Long.valueOf(1), o.getForegroundSessionTimeoutMinutes());
        assertEquals(Long.valueOf(2), o.getBackgroundSessionTimeoutMinutes());
    }

    @Test
    public void mapsEmptyStringsToNull() {
        assertNull(HeraldUnityBridge.nullIfEmpty(""));
        assertEquals("a", HeraldUnityBridge.nullIfEmpty("a"));
    }

    @Test
    public void anchorScreenFractionsBecomeWindowPixels() {
        // A 1080 x 2340 Unity view 0 px from the window's left, 63 px from its top.
        int[] px = HeraldUnityBridge.anchorPixels(0.1f, 0.75f, 0.2f, 0.05f, 0, 63, 1080, 2340);
        assertEquals(Arrays.asList(108, 1818, 216, 117), Arrays.asList(px[0], px[1], px[2], px[3]));
    }

    @Test
    public void anchorProxySitsFromTheLeftEvenInRtl() {
        android.widget.FrameLayout.LayoutParams p = HeraldUnityBridge.anchorParams(new int[] {108, 1818, 216, 117});
        assertEquals(android.view.Gravity.TOP | android.view.Gravity.LEFT, p.gravity);
        assertEquals(108, p.leftMargin);
        assertEquals(1818, p.topMargin);
    }
}
