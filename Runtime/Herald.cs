using System;
using System.Collections.Generic;

namespace HeraldSDK
{
    /// <summary>
    /// The Herald SDK for Unity: a C# API over the native iOS (herald-ios) and Android (herald-android) SDKs, with the
    /// same names. Call it from Unity's main thread. Calls return at once and never throw; the native SDK validates
    /// input and logs what it skips. In the Editor and on other platforms each call is logged and nothing is sent.
    /// </summary>
    public static class Herald
    {
        /// <summary>The native SDK version this package wraps (herald-ios and herald-android).</summary>
        public const string SdkVersion = "0.8.2";

        internal static IHeraldPlatform Platform = CreatePlatform();

        static IReadOnlyList<ContentCard> contentCards = new ContentCard[0];

        /// <summary>The current user's cards, unexpired and not dismissed, in server order. Empty until the first sync.</summary>
        public static IReadOnlyList<ContentCard> ContentCards => contentCards;

        /// <summary>Raised on Unity's main thread with the new list whenever the cards change.</summary>
        public static event Action<IReadOnlyList<ContentCard>> ContentCardsChanged;

        /// <summary>Decides whether an in-app message shows now, later or never. Null shows every message.</summary>
        public static IInAppMessageDelegate InAppMessageDelegate { get; set; }

        static IHeraldPlatform CreatePlatform()
        {
#if UNITY_IOS && !UNITY_EDITOR
            return new HeraldIos();
#elif UNITY_ANDROID && !UNITY_EDITOR
            return new HeraldAndroid();
#else
            return new HeraldEditorPlatform();
#endif
        }

        // Setup

        /// <summary>
        /// Starts the SDK and installs the native default in-app message presenter. Call it once, as early as you can
        /// (for example from a [RuntimeInitializeOnLoadMethod]). A second call is ignored.
        /// </summary>
        public static void Configure(string appKey, string endpoint, HeraldOptions options = null)
        {
            HeraldMainThread.Ensure();
            Platform.Configure(appKey, endpoint, (options ?? new HeraldOptions()).ToJson());
        }

        // Identity

        public static void Identify(string userId, IDictionary<string, object> traits = null) =>
            Platform.Identify(userId, Json(traits));

        /// <summary>Null or "" clears it.</summary>
        public static void SetUserToken(string token) => Platform.SetUserToken(NullIfEmpty(token));

        public static void Reset() => Platform.Reset();

        /// <summary>The identified person's User ID (XXXX-XXXX) for a "Support ID" line; null until known.</summary>
        public static string HeraldId => Platform.HeraldId;

        /// <summary>
        /// The person's value for an experience (for example "onboarding_flow") from the last sync, or null:
        /// before the first sync, for an unknown key. Keep your own default then.
        /// Reading a value reports experience_viewed once per session.
        /// </summary>
        public static IReadOnlyDictionary<string, object> Experience(string key) =>
            Platform.ExperienceJson(key) is string json ? HeraldJson.Parse(json) as Dictionary<string, object> : null;

        // Events and attributes

        public static void Track(string eventName, IDictionary<string, object> properties = null, string schemaVersion = null) =>
            Platform.Track(eventName, Json(properties), schemaVersion);

        public static void Screen(string name, IDictionary<string, object> properties = null) =>
            Platform.Screen(name, Json(properties));

        public static void TrackPurchase(string productId, double price, string currency, int quantity = 1, IDictionary<string, object> properties = null) =>
            Platform.TrackPurchase(productId, price, currency, quantity, Json(properties));

        /// <summary>Value: string, number, bool, null, or a list of strings.</summary>
        public static void SetAttribute(string key, object value) =>
            Platform.SetAttributes(HeraldJson.Serialize(new Dictionary<string, object> { { key ?? "", value } }));

        public static void SetAttributes(IDictionary<string, object> attributes) => Platform.SetAttributes(Json(attributes));

        /// <summary>Null or "" clears it.</summary>
        public static void SetEmail(string email) => Platform.SetEmail(NullIfEmpty(email));

        /// <summary>E.164, such as +15551234567. Null or "" clears it.</summary>
        public static void SetPhone(string phone) => Platform.SetPhone(NullIfEmpty(phone));

        // Push

        /// <summary>
        /// Asks for notification permission (iOS, and Android 13 and later) and registers for push. Push taps are
        /// handled for you: the open is logged and the deep link opened.
        /// </summary>
        public static void RequestPushAuthorization() => Platform.RequestPushAuthorization();

        // Data control

        /// <summary>Sends queued events now.</summary>
        public static void Flush() => Platform.Flush();

        public static void SetEnabled(bool enabled) => Platform.SetEnabled(enabled);

        public static bool IsEnabled => Platform.IsEnabled;

        public static void WipeData() => Platform.WipeData();

        // Content cards

        /// <summary>Fetches the latest cards and in-app messages now.</summary>
        public static void RefreshContentCards() => Platform.RefreshContentCards();

        public static void LogImpression(ContentCard card) => LogCard(card, CardAction.Impression);

        public static void LogClick(ContentCard card) => LogCard(card, CardAction.Click);

        public static void LogDismissal(ContentCard card) => LogCard(card, CardAction.Dismissal);

        // Banners

        /// <summary>
        /// The banner for <paramref name="placement"/> (such as "home_top"), or null when there is none for this person.
        /// Draw it yourself; report what happened with LogImpression (once per showing) and LogClick. Main thread only.
        /// </summary>
        public static Banner GetBanner(string placement)
        {
            try
            {
                return HeraldJson.Parse(Platform.BannerJson(placement ?? "")) is Dictionary<string, object> j ? Banner.FromJson(j) : null;
            }
            catch (FormatException e)
            {
                UnityEngine.Debug.LogError("[Herald] Unreadable banner from the native SDK: " + e.Message);
                return null;
            }
        }

        public static void LogImpression(Banner banner) => LogBanner(banner, CardAction.Impression);

        public static void LogClick(Banner banner) => LogBanner(banner, CardAction.Click);

        // In-app messages

        /// <summary>Offers the highest-priority pending message now, ignoring the minimum interval.</summary>
        public static void ShowNext() => Platform.ShowNext();

        // Tooltip anchors

        /// <summary>
        /// Registers the anchor <paramref name="id"/> that tooltip messages point at (for example "log-workout") at
        /// <paramref name="screenRect"/>: Unity screen pixels, origin at the bottom left (as Camera.WorldToScreenPoint
        /// and RectTransformUtility.WorldToScreenPoint give). The native SDK keeps an invisible stand-in there that never
        /// takes touches; call it again when the rect moves (an unchanged rect is not sent again). Register each id once on screen.
        /// </summary>
        public static void RegisterAnchor(string id, UnityEngine.Rect screenRect)
        {
            id = id ?? "";
            var f = ScreenFractions(screenRect, UnityEngine.Screen.width, UnityEngine.Screen.height);
            // Games may call it every frame: send only a changed rect, so the window isn't laid out again each frame.
            if (anchors.TryGetValue(id, out var last) && last.Equals(f)) return;
            anchors[id] = f;
            Platform.RegisterAnchor(id, f.x, f.y, f.width, f.height);
        }

        /// <summary>Removes the anchor's stand-in: a tooltip that hasn't shown yet waits until the anchor is back.</summary>
        public static void UnregisterAnchor(string id)
        {
            anchors.Remove(id ?? "");
            Platform.UnregisterAnchor(id ?? "");
        }

        static readonly Dictionary<string, UnityEngine.Rect> anchors = new Dictionary<string, UnityEngine.Rect>();

        /// <summary>A screen rect (pixels, origin bottom left) as fractions of the screen from its top left.</summary>
        internal static UnityEngine.Rect ScreenFractions(UnityEngine.Rect r, float width, float height) =>
            new UnityEngine.Rect(r.x / width, 1 - r.yMax / height, r.width / width, r.height / height);

        // Internals

        static void LogCard(ContentCard card, CardAction action)
        {
            if (card == null)
            {
                UnityEngine.Debug.LogWarning("[Herald] Log" + action + " called with a null card; ignored");
                return;
            }
            Platform.LogCard(card.Id, action);
        }

        static void LogBanner(Banner banner, CardAction action)
        {
            if (banner == null)
            {
                UnityEngine.Debug.LogWarning("[Herald] Log" + action + " called with a null banner; ignored");
                return;
            }
            Platform.LogBanner(banner.Id, action);
        }

        // Android sends a C# null as "" and maps it back, so "" must mean null on iOS too.
        static string NullIfEmpty(string value) => string.IsNullOrEmpty(value) ? null : value;

        static string Json(IDictionary<string, object> values) => HeraldJson.Serialize(values ?? new Dictionary<string, object>());

        /// <summary>Called by the platform bridge on Unity's main thread.</summary>
        internal static void OnContentCards(string json)
        {
            var cards = new List<ContentCard>();
            try
            {
                if (HeraldJson.Parse(json) is List<object> list)
                    foreach (var item in list)
                        if (item is Dictionary<string, object> card) cards.Add(ContentCard.FromJson(card));
            }
            catch (FormatException e)
            {
                UnityEngine.Debug.LogError("[Herald] Unreadable content cards from the native SDK: " + e.Message);
                return;
            }
            contentCards = cards;
            ContentCardsChanged?.Invoke(cards);
        }

        /// <summary>Called by the platform bridge on the native UI thread; returns the choice as an int.</summary>
        internal static int ShouldDisplay(string json)
        {
            var d = InAppMessageDelegate;
            if (d == null) return (int)InAppMessageDisplayChoice.Display;
            try
            {
                if (HeraldJson.Parse(json) is Dictionary<string, object> message)
                    return (int)d.ShouldDisplay(InAppMessage.FromJson(message));
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogError("[Herald] IInAppMessageDelegate failed; showing the message: " + e.Message);
            }
            return (int)InAppMessageDisplayChoice.Display;
        }
    }

    internal enum CardAction { Impression, Click, Dismissal }

    /// <summary>One implementation per platform. JSON strings carry dictionaries across the native boundary.</summary>
    internal interface IHeraldPlatform
    {
        void Configure(string appKey, string endpoint, string optionsJson);
        void Identify(string userId, string traitsJson);
        void SetUserToken(string token);
        void Reset();
        string HeraldId { get; }
        string ExperienceJson(string key);
        void Track(string eventName, string propertiesJson, string schemaVersion);
        void Screen(string name, string propertiesJson);
        void TrackPurchase(string productId, double price, string currency, int quantity, string propertiesJson);
        void SetAttributes(string attributesJson);
        void SetEmail(string email);
        void SetPhone(string phone);
        void RequestPushAuthorization();
        void Flush();
        void SetEnabled(bool enabled);
        bool IsEnabled { get; }
        void WipeData();
        void RefreshContentCards();
        void LogCard(string cardId, CardAction action);
        /// <summary>The placement's banner as JSON, or "null".</summary>
        string BannerJson(string placement);
        void LogBanner(string bannerId, CardAction action);
        void ShowNext();
        /// <summary>x, y, width and height are fractions of the screen from its top left.</summary>
        void RegisterAnchor(string id, float x, float y, float width, float height);
        void UnregisterAnchor(string id);
    }
}
