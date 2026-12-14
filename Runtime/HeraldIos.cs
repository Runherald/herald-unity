#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
using AOT;

namespace HeraldSDK
{
    /// <summary>Calls the Swift bridge (Plugins/iOS/HeraldUnityBridge.swift), linked into UnityFramework.</summary>
    internal sealed class HeraldIos : IHeraldPlatform
    {
        delegate void CardsCallback(string json);
        delegate int ShouldDisplayCallback(string json);

        [DllImport("__Internal")] static extern void HeraldUnity_configure(string appKey, string endpoint, string optionsJson, CardsCallback onCards, ShouldDisplayCallback shouldDisplay);
        [DllImport("__Internal")] static extern void HeraldUnity_identify(string userId, string traitsJson);
        [DllImport("__Internal")] static extern void HeraldUnity_setUserToken(string token);
        [DllImport("__Internal")] static extern void HeraldUnity_reset();
        [DllImport("__Internal")] static extern string HeraldUnity_heraldId();
        [DllImport("__Internal")] static extern string HeraldUnity_experience(string key);
        [DllImport("__Internal")] static extern void HeraldUnity_track(string eventName, string propertiesJson, string schemaVersion);
        [DllImport("__Internal")] static extern void HeraldUnity_screen(string name, string propertiesJson);
        [DllImport("__Internal")] static extern void HeraldUnity_trackPurchase(string productId, double price, string currency, int quantity, string propertiesJson);
        [DllImport("__Internal")] static extern void HeraldUnity_setAttributes(string attributesJson);
        [DllImport("__Internal")] static extern void HeraldUnity_setEmail(string email);
        [DllImport("__Internal")] static extern void HeraldUnity_setPhone(string phone);
        [DllImport("__Internal")] static extern void HeraldUnity_requestPushAuthorization();
        [DllImport("__Internal")] static extern void HeraldUnity_flush();
        [DllImport("__Internal")] static extern void HeraldUnity_setEnabled(int enabled);
        [DllImport("__Internal")] static extern int HeraldUnity_isEnabled();
        [DllImport("__Internal")] static extern void HeraldUnity_wipeData();
        [DllImport("__Internal")] static extern void HeraldUnity_refreshContentCards();
        [DllImport("__Internal")] static extern void HeraldUnity_logCard(string cardId, int action);
        [DllImport("__Internal")] static extern void HeraldUnity_showNext();
        [DllImport("__Internal")] static extern void HeraldUnity_registerAnchor(string id, double x, double y, double width, double height);
        [DllImport("__Internal")] static extern void HeraldUnity_unregisterAnchor(string id);
        [DllImport("__Internal")] static extern string HeraldUnity_banner(string placement);
        [DllImport("__Internal")] static extern void HeraldUnity_logBanner(string bannerId, int action);

        [MonoPInvokeCallback(typeof(CardsCallback))]
        static void OnCards(string json) => HeraldMainThread.Post(() => Herald.OnContentCards(json));

        [MonoPInvokeCallback(typeof(ShouldDisplayCallback))]
        static int OnShouldDisplay(string json) => Herald.ShouldDisplay(json);

        public void Configure(string appKey, string endpoint, string optionsJson) =>
            HeraldUnity_configure(appKey, endpoint, optionsJson, OnCards, OnShouldDisplay);
        public void Identify(string userId, string traitsJson) => HeraldUnity_identify(userId, traitsJson);
        public void SetUserToken(string token) => HeraldUnity_setUserToken(token);
        public void Reset() => HeraldUnity_reset();
        public string HeraldId => HeraldUnity_heraldId();
        public string ExperienceJson(string key) => HeraldUnity_experience(key);
        public void Track(string eventName, string propertiesJson, string schemaVersion) => HeraldUnity_track(eventName, propertiesJson, schemaVersion);
        public void Screen(string name, string propertiesJson) => HeraldUnity_screen(name, propertiesJson);
        public void TrackPurchase(string productId, double price, string currency, int quantity, string propertiesJson) =>
            HeraldUnity_trackPurchase(productId, price, currency, quantity, propertiesJson);
        public void SetAttributes(string attributesJson) => HeraldUnity_setAttributes(attributesJson);
        public void SetEmail(string email) => HeraldUnity_setEmail(email);
        public void SetPhone(string phone) => HeraldUnity_setPhone(phone);
        public void RequestPushAuthorization() => HeraldUnity_requestPushAuthorization();
        public void Flush() => HeraldUnity_flush();
        public void SetEnabled(bool enabled) => HeraldUnity_setEnabled(enabled ? 1 : 0);
        public bool IsEnabled => HeraldUnity_isEnabled() != 0;
        public void WipeData() => HeraldUnity_wipeData();
        public void RefreshContentCards() => HeraldUnity_refreshContentCards();
        public void LogCard(string cardId, CardAction action) => HeraldUnity_logCard(cardId, (int)action);
        public void ShowNext() => HeraldUnity_showNext();
        public void RegisterAnchor(string id, float x, float y, float width, float height) => HeraldUnity_registerAnchor(id, x, y, width, height);
        public void UnregisterAnchor(string id) => HeraldUnity_unregisterAnchor(id);
        public string BannerJson(string placement) => HeraldUnity_banner(placement);
        public void LogBanner(string bannerId, CardAction action) => HeraldUnity_logBanner(bannerId, (int)action);
    }
}
#endif
