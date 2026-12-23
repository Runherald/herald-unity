#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine;

namespace HeraldSDK
{
    /// <summary>Calls the Java bridge (Plugins/Android/HeraldUnityBridge.java), which calls herald-core.</summary>
    internal sealed class HeraldAndroid : IHeraldPlatform
    {
        readonly AndroidJavaClass bridge = new AndroidJavaClass("com.herald.unity.HeraldUnityBridge");

        // AndroidJavaObject can't find a method from a null argument's type, so null strings cross as "" (the bridge maps "" back to null).
        static string S(string value) => value ?? "";

        static AndroidJavaObject CurrentActivity()
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                return player.GetStatic<AndroidJavaObject>("currentActivity");
        }

        /// <summary>Called by the bridge on the Android UI thread.</summary>
        // Called from Java by name: code stripping would see no C# caller and remove them.
        [UnityEngine.Scripting.Preserve]
        sealed class Listener : AndroidJavaProxy
        {
            public Listener() : base("com.herald.unity.HeraldUnityBridge$Listener") { }

            [UnityEngine.Scripting.Preserve]
            public void onContentCards(string json) => HeraldMainThread.Post(() => Herald.OnContentCards(json));

            [UnityEngine.Scripting.Preserve]
            public int shouldDisplay(string json) => Herald.ShouldDisplay(json);
        }

        public void Configure(string appKey, string endpoint, string optionsJson) =>
            bridge.CallStatic("configure", CurrentActivity(), S(appKey), S(endpoint), optionsJson, new Listener());
        public void Identify(string userId, string traitsJson) => bridge.CallStatic("identify", S(userId), traitsJson);
        public void SetUserToken(string token) => bridge.CallStatic("setUserToken", S(token));
        public void Reset() => bridge.CallStatic("reset");
        public string HeraldId => bridge.CallStatic<string>("heraldId");
        public string ExperienceJson(string key) => bridge.CallStatic<string>("experience", key);
        public void Track(string eventName, string propertiesJson, string schemaVersion) => bridge.CallStatic("track", S(eventName), propertiesJson, S(schemaVersion));
        public void Screen(string name, string propertiesJson) => bridge.CallStatic("screen", S(name), propertiesJson);
        public void TrackPurchase(string productId, double price, string currency, int quantity, string propertiesJson) =>
            bridge.CallStatic("trackPurchase", S(productId), price, S(currency), quantity, propertiesJson);
        public void SetAttributes(string attributesJson) => bridge.CallStatic("setAttributes", attributesJson);
        public void SetEmail(string email) => bridge.CallStatic("setEmail", S(email));
        public void SetPhone(string phone) => bridge.CallStatic("setPhone", S(phone));
        public void RequestPushAuthorization() => bridge.CallStatic("requestPushAuthorization", CurrentActivity());
        public void Flush() => bridge.CallStatic("flush");
        public void SetEnabled(bool enabled) => bridge.CallStatic("setEnabled", enabled);
        public bool IsEnabled => bridge.CallStatic<bool>("isEnabled", CurrentActivity());
        public void WipeData() => bridge.CallStatic("wipeData");
        public void RefreshContentCards() => bridge.CallStatic("refreshContentCards");
        public void LogCard(string cardId, CardAction action) => bridge.CallStatic("logCard", S(cardId), (int)action);
        public void ShowNext() => bridge.CallStatic("showNext");
        // Games may call these every frame: free the activity's JNI reference at once instead of at garbage collection.
        public void RegisterAnchor(string id, float x, float y, float width, float height)
        {
            using (var activity = CurrentActivity()) bridge.CallStatic("registerAnchor", activity, id, x, y, width, height);
        }
        public void UnregisterAnchor(string id)
        {
            using (var activity = CurrentActivity()) bridge.CallStatic("unregisterAnchor", activity, id);
        }
        public string BannerJson(string placement) => bridge.CallStatic<string>("banner", S(placement));
        public void LogBanner(string bannerId, CardAction action) => bridge.CallStatic("logBanner", S(bannerId), (int)action);
    }
}
#endif
