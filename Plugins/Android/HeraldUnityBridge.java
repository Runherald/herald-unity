package com.herald.unity;

import android.app.Activity;
import android.app.Application;
import android.os.Bundle;
import android.util.Log;
import android.view.Gravity;
import android.view.View;
import android.view.ViewGroup;
import android.widget.FrameLayout;

import androidx.activity.ComponentActivity;

import com.herald.fcm.HeraldMessagingService;
import com.herald.sdk.Banner;
import com.herald.sdk.ContentCard;
import com.herald.sdk.DeviceDataCollection;
import com.herald.sdk.Herald;
import com.herald.sdk.HeraldOptions;
import com.herald.sdk.InAppDisplayDecision;
import com.herald.sdk.InAppMessage;
import com.herald.sdk.LogLevel;
import com.herald.sdk.MediaCredit;
import com.herald.ui.HeraldInAppPresenter;
import com.herald.ui.TooltipMessageViewKt;

import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;

import java.lang.reflect.Field;
import java.util.ArrayList;
import java.util.Collections;
import java.util.HashMap;
import java.util.Iterator;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Locale;
import java.util.Map;

import kotlin.Unit;
import kotlinx.coroutines.CoroutineScopeKt;
import kotlinx.coroutines.flow.FlowKt;

/** Called from C# (HeraldAndroid.cs) through JNI. Strings cross as "" for null; dictionaries as JSON. */
public final class HeraldUnityBridge {
    private static final String TAG = "Herald";

    /** Implemented in C# by an AndroidJavaProxy. Called on the main thread. */
    public interface Listener {
        void onContentCards(String json);

        /** 0 display, 1 later, 2 discard. */
        int shouldDisplay(String json);
    }

    private static boolean configured;

    private HeraldUnityBridge() {}

    public static synchronized void configure(final Activity activity, String appKey, String endpoint, String optionsJson, final Listener listener) {
        if (configured) {
            Log.w(TAG, "Herald.Configure called more than once; ignored");
            return;
        }
        if (activity == null) {
            Log.e(TAG, "Herald.Configure: no current activity yet; the SDK did not start. Call Configure again once the activity exists.");
            return;
        }
        Herald.configure(activity, appKey, endpoint, options(optionsJson));
        configured = true; // only once herald-core started, so a failed call can be retried
        // Registered after herald-core's callbacks, so whatever the probe sees, herald-core saw too.
        final LifecycleProbe probe = new LifecycleProbe(activity);
        activity.getApplication().registerActivityLifecycleCallbacks(probe);
        activity.runOnUiThread(() -> { // lifecycle callbacks run on the main thread, so the probe's flags are settled here
            activity.getApplication().unregisterActivityLifecycleCallbacks(probe);
            startLifecycle(activity, probe);
        });
        Herald.INSTANCE.setInAppMessageDelegate(message -> {
            switch (listener.shouldDisplay(messageJson(message))) {
                case 1: return InAppDisplayDecision.LATER;
                case 2: return InAppDisplayDecision.DISCARD;
                default: return InAppDisplayDecision.DISPLAY;
            }
        });
        HeraldInAppPresenter.install();
        if (!(activity instanceof ComponentActivity)) {
            Log.w(TAG, "In-app messages need a ComponentActivity: set Application Entry Point to GameActivity in Unity's Player Settings. Messages wait until then.");
        }
        FlowKt.launchIn(FlowKt.onEach(Herald.INSTANCE.getContentCards(), (cards, continuation) -> {
            listener.onContentCards(cardsJson(cards));
            return Unit.INSTANCE;
        }), CoroutineScopeKt.MainScope());
        // UnityPlayerActivity and UnityPlayerGameActivity call setIntent in onNewIntent, so a resume sees each tap's intent.
        activity.getApplication().registerActivityLifecycleCallbacks(new ResumeCallbacks());
        Herald.handleNotificationIntent(activity.getIntent());
        try {
            HeraldMessagingService.syncToken(activity);
        } catch (Throwable t) {
            Log.w(TAG, "FCM token sync failed; push needs Firebase in the app", t);
        }
    }

    /**
     * Unity usually calls configure after its activity is started and resumed, so herald-core's lifecycle callbacks
     * missed both and the session, flush timer and in-app display would wait. Replay the ones herald-core didn't see
     * (the probe saw those it did), so a start or resume is never counted twice.
     * shortcut: reads herald-core's private lifecycle field (pinned version, checked by Tests~/android); replace with a
     * public herald-core hook for late configure when one exists.
     */
    static void startLifecycle(Activity activity, LifecycleProbe probe) {
        try {
            replayMissed(sdkLifecycle(), activity, probe);
        } catch (ReflectiveOperationException | RuntimeException e) {
            Log.e(TAG, "Couldn't start the Herald session for the current activity; the session starts the next time the app returns to the foreground", e);
        }
    }

    static void replayMissed(Application.ActivityLifecycleCallbacks callbacks, Activity activity, LifecycleProbe probe) {
        if (!probe.started) callbacks.onActivityStarted(activity);
        if (!probe.resumed) callbacks.onActivityResumed(activity);
    }

    /** Records whether the activity's start and resume were dispatched after configure registered herald-core. Main thread only. */
    static final class LifecycleProbe implements Application.ActivityLifecycleCallbacks {
        private final Activity activity;
        boolean started;
        boolean resumed;

        LifecycleProbe(Activity activity) { this.activity = activity; }

        @Override public void onActivityStarted(Activity a) { if (a == activity) started = true; }
        @Override public void onActivityResumed(Activity a) { if (a == activity) resumed = true; }
        @Override public void onActivityCreated(Activity a, Bundle savedInstanceState) {}
        @Override public void onActivityPaused(Activity a) {}
        @Override public void onActivityStopped(Activity a) {}
        @Override public void onActivitySaveInstanceState(Activity a, Bundle outState) {}
        @Override public void onActivityDestroyed(Activity a) {}
    }

    static Application.ActivityLifecycleCallbacks sdkLifecycle() throws ReflectiveOperationException {
        Field field = Herald.class.getDeclaredField("lifecycle");
        field.setAccessible(true);
        return (Application.ActivityLifecycleCallbacks) field.get(null);
    }

    private static final class ResumeCallbacks implements Application.ActivityLifecycleCallbacks {
        @Override public void onActivityResumed(Activity activity) { Herald.handleNotificationIntent(activity.getIntent()); }
        @Override public void onActivityCreated(Activity activity, Bundle savedInstanceState) {}
        @Override public void onActivityStarted(Activity activity) {}
        @Override public void onActivityPaused(Activity activity) {}
        @Override public void onActivityStopped(Activity activity) {}
        @Override public void onActivitySaveInstanceState(Activity activity, Bundle outState) {}
        @Override public void onActivityDestroyed(Activity activity) {}
    }

    /** Only the fields C# set; every other one keeps herald-core's default. */
    @SuppressWarnings("deprecation")
    static HeraldOptions options(String json) {
        JSONObject o = object(json);
        HeraldOptions d = new HeraldOptions();
        String level = o.optString("logLevel");
        LogLevel logLevel = "debug".equals(level) ? LogLevel.DEBUG
            : "info".equals(level) ? LogLevel.INFO
            : "warning".equals(level) ? LogLevel.WARN
            : "error".equals(level) ? LogLevel.ERROR
            : "none".equals(level) ? LogLevel.NONE : d.getLogLevel();
        String data = o.optString("deviceDataCollection");
        return new HeraldOptions(
            "minimal".equals(data) ? DeviceDataCollection.MINIMAL : "standard".equals(data) ? DeviceDataCollection.STANDARD : d.getDeviceDataCollection(),
            o.optLong("flushIntervalSeconds", d.getFlushIntervalSeconds()),
            o.optInt("flushAt", d.getFlushAt()),
            d.getSessionTimeoutMinutes(),
            o.optLong("inAppMinimumIntervalSeconds", d.getInAppMinimumIntervalSeconds()),
            logLevel,
            o.optBoolean("trackExternalPushes", d.getTrackExternalPushes()),
            o.has("foregroundSessionTimeoutSeconds") ? minutes(o.optLong("foregroundSessionTimeoutSeconds")) : d.getForegroundSessionTimeoutMinutes(),
            o.has("backgroundSessionTimeoutSeconds") ? minutes(o.optLong("backgroundSessionTimeoutSeconds")) : d.getBackgroundSessionTimeoutMinutes(),
            o.optBoolean("trackLifecycleEvents", d.getTrackLifecycleEvents()),
            o.optBoolean("trackDeepLinks", d.getTrackDeepLinks()),
            d.getTrackDeepLinkQuery(),
            d.getMaxQueuedEventAgeDays(),
            d.getAdivoKey(),
            d.getAdivoURL()
        );
    }

    /** Seconds rounded up to minutes, as React Native and Flutter do: flooring 1-59 s to 0 would end the session on every call. */
    static Long minutes(long seconds) { return (long) Math.ceil(seconds / 60.0); }

    public static void identify(String userId, String traitsJson) { Herald.identify(userId, map(traitsJson)); }

    public static void setUserToken(String token) { Herald.setUserToken(nullIfEmpty(token)); }

    public static void reset() { Herald.reset(); }

    public static String heraldId() { return Herald.getHeraldId(); }

    /** The experience's value as JSON, or null. */
    public static String experience(String key) {
        java.util.Map<String, Object> value = Herald.experience(key);
        return value == null ? null : new JSONObject(value).toString();
    }

    public static void track(String event, String propertiesJson, String schemaVersion) {
        Herald.track(event, map(propertiesJson), nullIfEmpty(schemaVersion));
    }

    public static void screen(String name, String propertiesJson) { Herald.screen(name, map(propertiesJson)); }

    public static void trackPurchase(String productId, double price, String currency, int quantity, String propertiesJson) {
        Herald.trackPurchase(productId, price, currency, quantity, map(propertiesJson));
    }

    public static void setAttributes(String attributesJson) { Herald.setAttributes(map(attributesJson)); }

    public static void setEmail(String email) { Herald.setEmail(nullIfEmpty(email)); }

    public static void setPhone(String phone) { Herald.setPhone(nullIfEmpty(phone)); }

    public static void requestPushAuthorization(final Activity activity) {
        activity.runOnUiThread(() -> Herald.requestPushAuthorization(activity));
    }

    public static void flush() { Herald.flush(); }

    public static void setEnabled(boolean enabled) { Herald.setEnabled(enabled); }

    public static boolean isEnabled(Activity activity) { return Herald.isEnabled(activity); }

    public static void wipeData() { Herald.wipeData(); }

    public static void refreshContentCards() { Herald.refreshContentCards(); }

    /** action: 0 impression, 1 click, 2 dismissal (C# CardAction). */
    public static void logCard(String cardId, int action) {
        for (ContentCard card : Herald.INSTANCE.getContentCards().getValue()) {
            if (!card.getId().equals(cardId)) continue;
            if (action == 0) Herald.logImpression(card);
            else if (action == 1) Herald.logClick(card);
            else Herald.logDismissal(card);
            return;
        }
        Log.w(TAG, "No content card with id " + cardId + "; ignored");
    }

    public static void showNext() { Herald.showNext(); }

    // Tooltip anchors: invisible stand-ins for anchors that Unity draws, laid over the window at the anchor's rect.
    // They never take touches or TalkBack focus, and herald-ui's tooltip points at them through the native
    // registerAnchor. Removing one takes the anchor off screen. Touched on the UI thread only.
    private static final Map<String, View> anchorProxies = new HashMap<>();

    /** x, y, width and height are fractions of the screen from its top left (C# converts Unity's screen pixels). */
    public static void registerAnchor(final Activity activity, final String id, final float x, final float y, final float width, final float height) {
        if (activity == null) return;
        activity.runOnUiThread(() -> {
            ViewGroup decor = (ViewGroup) activity.getWindow().getDecorView();
            // Unity's view fills the window's content area.
            View content = activity.findViewById(android.R.id.content);
            int[] origin = new int[2];
            content.getLocationInWindow(origin);
            int[] b = anchorPixels(x, y, width, height, origin[0], origin[1], content.getWidth(), content.getHeight());
            FrameLayout.LayoutParams params = anchorParams(b);
            View view = anchorProxies.get(id);
            if (view != null && view.getParent() == decor) {
                view.setLayoutParams(params);
            } else {
                removeAnchor(id); // left on another activity's window
                view = new View(activity);
                view.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);
                decor.addView(view, params);
                anchorProxies.put(id, view);
            }
            // Every update: a tooltip that waited while the anchor was off screen is offered again.
            TooltipMessageViewKt.registerAnchor(Herald.INSTANCE, id, view);
        });
    }

    public static void unregisterAnchor(final Activity activity, final String id) {
        if (activity != null) activity.runOnUiThread(() -> removeAnchor(id));
    }

    private static void removeAnchor(String id) {
        View view = anchorProxies.remove(id);
        if (view != null && view.getParent() instanceof ViewGroup) ((ViewGroup) view.getParent()).removeView(view);
    }

    /** On the decor view at the window's top left. LEFT, not START: START would put it at the right edge in a right-to-left layout. */
    static FrameLayout.LayoutParams anchorParams(int[] b) {
        FrameLayout.LayoutParams params = new FrameLayout.LayoutParams(b[2], b[3]);
        params.gravity = Gravity.TOP | Gravity.LEFT;
        params.leftMargin = b[0];
        params.topMargin = b[1];
        return params;
    }

    /** Screen fractions as window pixels in a view at (left, top) of size width x height: left, top, width, height. */
    static int[] anchorPixels(float x, float y, float width, float height, int left, int top, int viewWidth, int viewHeight) {
        return new int[] {
            left + Math.round(x * viewWidth), top + Math.round(y * viewHeight),
            Math.round(width * viewWidth), Math.round(height * viewHeight),
        };
    }

    /** The placement's banner as JSON (C#'s Banner.FromJson), or "null". */
    public static String banner(String placement) {
        Banner b = Herald.banner(placement == null ? "" : placement);
        if (b == null) return "null";
        JSONObject j = new JSONObject();
        try {
            j.put("id", b.getId());
            j.put("placement", b.getPlacement());
            j.put("title", b.getTitle());
            j.put("body", b.getBody());
            j.put("imageUrl", b.getImageUrl());
            j.put("cta", b.getCta());
            j.put("url", b.getUrl());
            j.put("expiresAt", b.getExpiresAt());
            j.put("decisionId", b.getDecisionId());
        } catch (JSONException e) {
            Log.e(TAG, "Couldn't encode the banner", e);
            return "null";
        }
        return j.toString();
    }

    /** action: 0 impression, 1 click (C# CardAction). */
    public static void logBanner(String bannerId, int action) {
        for (Banner b : Herald.INSTANCE.getBanners().getValue()) {
            if (!b.getId().equals(bannerId)) continue;
            if (action == 0) Herald.logImpression(b);
            else Herald.logClick(b);
            return;
        }
        Log.w(TAG, "No banner with id " + bannerId + "; ignored");
    }

    // JSON

    static String nullIfEmpty(String s) { return s == null || s.isEmpty() ? null : s; }

    static JSONObject object(String json) {
        try {
            return json == null || json.isEmpty() ? new JSONObject() : new JSONObject(json);
        } catch (JSONException e) {
            Log.e(TAG, "Unreadable JSON from C#", e);
            return new JSONObject();
        }
    }

    @SuppressWarnings("unchecked")
    static Map<String, Object> map(String json) {
        Object value = unwrap(object(json));
        return value instanceof Map ? (Map<String, Object>) value : Collections.<String, Object>emptyMap();
    }

    /** JSONObject and JSONArray to Map and List, JSONObject.NULL to null; herald-core takes plain Java values. */
    static Object unwrap(Object value) {
        if (value == null || value == JSONObject.NULL) return null;
        if (value instanceof JSONObject) {
            JSONObject o = (JSONObject) value;
            Map<String, Object> out = new LinkedHashMap<>();
            for (Iterator<String> keys = o.keys(); keys.hasNext(); ) {
                String key = keys.next();
                out.put(key, unwrap(o.opt(key)));
            }
            return out;
        }
        if (value instanceof JSONArray) {
            JSONArray a = (JSONArray) value;
            List<Object> out = new ArrayList<>(a.length());
            for (int i = 0; i < a.length(); i++) out.add(unwrap(a.opt(i)));
            return out;
        }
        return value;
    }

    static String cardsJson(List<ContentCard> cards) {
        JSONArray out = new JSONArray();
        try {
            for (ContentCard c : cards) {
                JSONObject j = new JSONObject();
                j.put("id", c.getId());
                j.put("type", c.getType().name().toLowerCase(Locale.ROOT));
                j.put("title", c.getTitle());
                j.put("body", c.getBody());
                j.put("cta", c.getCta());
                j.put("imageUrl", c.getImageUrl());
                j.put("url", c.getUrl());
                j.put("videoUrl", c.getVideoUrl());
                j.put("videoPosterUrl", c.getVideoPosterUrl());
                j.put("videoAutoplay", c.getVideoAutoplay());
                MediaCredit credit = c.getCredit();
                if (credit != null) {
                    j.put("credit", new JSONObject().put("name", credit.getName()).put("profileUrl", credit.getProfileUrl()).put("sourceUrl", credit.getSourceUrl()));
                }
                j.put("extras", JSONObject.wrap(c.getExtras()));
                j.put("pinned", c.getPinned());
                j.put("dismissible", c.getDismissible());
                j.put("categories", new JSONArray(c.getCategories()));
                j.put("createdAt", c.getCreatedAt());
                j.put("expiresAt", c.getExpiresAt());
                j.put("viewed", c.getViewed());
                j.put("clicked", c.getClicked());
                j.put("dismissed", c.getDismissed());
                j.put("decisionId", c.getDecisionId());
                out.put(j);
            }
        } catch (JSONException e) {
            Log.e(TAG, "Couldn't encode content cards", e);
        }
        return out.toString();
    }

    static String messageJson(InAppMessage m) {
        JSONObject j = new JSONObject();
        try {
            j.put("id", m.getId());
            j.put("type", m.getType().name().toLowerCase(Locale.ROOT));
            j.put("priority", m.getPriority());
            j.put("header", m.getContent().getHeader());
            j.put("body", m.getContent().getBody());
            j.put("imageUrl", m.getContent().getImageUrl());
            j.put("decisionId", m.getDecisionId());
        } catch (JSONException e) {
            Log.e(TAG, "Couldn't encode an in-app message", e);
        }
        return j.toString();
    }
}
