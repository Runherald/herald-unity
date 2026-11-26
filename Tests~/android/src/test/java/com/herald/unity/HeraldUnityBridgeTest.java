package com.herald.unity;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertNotNull;
import static org.junit.Assert.assertNull;

import com.herald.sdk.DeviceDataCollection;
import com.herald.sdk.HeraldOptions;
import com.herald.sdk.LogLevel;

import java.util.Arrays;
import java.util.LinkedHashMap;
import java.util.Map;

import org.junit.Test;

public class HeraldUnityBridgeTest {
    @Test
    public void readsHeraldCoreLifecycleCallbacks() throws Exception {
        // The bridge replays the activity lifecycle through this private field; a herald-core bump that renames it fails here.
        assertNotNull(HeraldUnityBridge.sdkLifecycle());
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

    @Test
    public void mapsEmptyStringsToNull() {
        assertNull(HeraldUnityBridge.nullIfEmpty(""));
        assertEquals("a", HeraldUnityBridge.nullIfEmpty("a"));
    }
}
