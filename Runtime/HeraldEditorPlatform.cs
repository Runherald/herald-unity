using UnityEngine;

namespace HeraldSDK
{
    /// <summary>The Editor and platforms without a native SDK: every call is logged, nothing is sent.</summary>
    internal sealed class HeraldEditorPlatform : IHeraldPlatform
    {
        static void Log(string call) => Debug.Log("[Herald] " + call + ": not sent (the SDK runs only in iOS and Android builds)");

        public void Configure(string appKey, string endpoint, string optionsJson) => Log("Configure(" + endpoint + ")");
        public void Identify(string userId, string traitsJson) => Log("Identify(" + userId + ", " + traitsJson + ")");
        public void SetUserToken(string token) => Log("SetUserToken");
        public void Reset() => Log("Reset");
        public string HeraldId => null;
        public string ExperienceJson(string key) => null;
        public void Track(string eventName, string propertiesJson, string schemaVersion) => Log("Track(" + eventName + ", " + propertiesJson + ")");
        public void Screen(string name, string propertiesJson) => Log("Screen(" + name + ", " + propertiesJson + ")");
        public void TrackPurchase(string productId, double price, string currency, int quantity, string propertiesJson) =>
            Log("TrackPurchase(" + productId + ", " + price + " " + currency + " x" + quantity + ")");
        public void SetAttributes(string attributesJson) => Log("SetAttributes(" + attributesJson + ")");
        public void SetEmail(string email) => Log("SetEmail");
        public void SetPhone(string phone) => Log("SetPhone");
        public void RequestPushAuthorization() => Log("RequestPushAuthorization");
        public void Flush() => Log("Flush");
        public void SetEnabled(bool enabled) => Log("SetEnabled(" + enabled + ")");
        public bool IsEnabled => true;
        public void WipeData() => Log("WipeData");
        public void RefreshContentCards() => Log("RefreshContentCards");
        public void LogCard(string cardId, CardAction action) => Log("Log" + action + "(" + cardId + ")");
        public void ShowNext() => Log("ShowNext");
        public void RegisterAnchor(string id, float x, float y, float width, float height) => Log("RegisterAnchor(" + id + ")");
        public void UnregisterAnchor(string id) => Log("UnregisterAnchor(" + id + ")");
        public string BannerJson(string placement) => "null";
        public void LogBanner(string bannerId, CardAction action) => Log("Log" + action + "(" + bannerId + ")");
    }
}
