using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using HeraldSDK;
#if UNITY_EDITOR
using HeraldSDK.Editor;
#endif

internal static class Tests
{
#if UNITY_EDITOR
    static int passed;
    static int failed;
#endif

    static int Main()
    {
#if UNITY_EDITOR
        // A comma-decimal culture: JSON must still use invariant formatting.
        Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
        Run(nameof(SerializesValues), SerializesValues);
        Run(nameof(ParsesValues), ParsesValues);
        Run(nameof(RejectsBadJson), RejectsBadJson);
        Run(nameof(WritesOptions), WritesOptions);
        Run(nameof(RoutesCallsToThePlatform), RoutesCallsToThePlatform);
        Run(nameof(MapsEmptyStringsToNull), MapsEmptyStringsToNull);
        Run(nameof(ReadsExperiences), ReadsExperiences);
        Run(nameof(ReadsContentCards), ReadsContentCards);
        Run(nameof(KeepsCardsOnBadJson), KeepsCardsOnBadJson);
        Run(nameof(ReadsBanners), ReadsBanners);
        Run(nameof(AsksTheInAppDelegate), AsksTheInAppDelegate);
        Run(nameof(SendsAnchorsAsScreenFractions), SendsAnchorsAsScreenFractions);
        Run(nameof(PatchesUnityGradleFiles), PatchesUnityGradleFiles);
        Run(nameof(ChecksIosSettings), ChecksIosSettings);
        Console.WriteLine(passed + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
#else
        Console.WriteLine("Compile-only build (" + typeof(Herald).Assembly.GetName().Name + ")");
        return 0;
#endif
    }

#if UNITY_EDITOR
    static void Run(string name, Action test)
    {
        try
        {
            test();
            passed++;
        }
        catch (Exception e)
        {
            failed++;
            Console.WriteLine("FAIL " + name + ": " + e.Message);
        }
    }

    static void Equal<T>(T expected, T actual, string what = "")
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new Exception(what + " expected <" + expected + "> but was <" + actual + ">");
    }

    static void True(bool condition, string what)
    {
        if (!condition) throw new Exception(what);
    }

    static void SerializesValues()
    {
        var json = HeraldJson.Serialize(new Dictionary<string, object>
        {
            { "s", "a \"q\" \\ \n\t\u0001 é" },
            { "i", 3 },
            { "l", 9007199254740993L },
            { "d", 1.5 },
            { "f", 0.25f },
            { "b", true },
            { "n", null },
            { "nan", double.NaN },
            { "list", new List<object> { "x", 2, false } },
            { "arr", new[] { "a", "b" } },
            { "o", new Dictionary<string, object> { { "k", "v" } } },
        });
        Equal("{\"s\":\"a \\\"q\\\" \\\\ \\n\\t\\u0001 é\",\"i\":3,\"l\":9007199254740993,\"d\":1.5,\"f\":0.25,\"b\":true,\"n\":null,\"nan\":null,"
            + "\"list\":[\"x\",2,false],\"arr\":[\"a\",\"b\"],\"o\":{\"k\":\"v\"}}", json);
    }

    static void ParsesValues()
    {
        var o = (Dictionary<string, object>)HeraldJson.Parse(" {\"a\": [1, -2.5e2, true, false, null, \"\\u00e9\\n\\\"\"], \"b\": {}, \"c\": []} ");
        var a = (List<object>)o["a"];
        Equal(1.0, (double)a[0]);
        Equal(-250.0, (double)a[1]);
        Equal(true, (bool)a[2]);
        Equal(false, (bool)a[3]);
        Equal(null, a[4]);
        Equal("é\n\"", (string)a[5]);
        Equal(0, ((Dictionary<string, object>)o["b"]).Count);
        Equal(0, ((List<object>)o["c"]).Count);
        var roundTrip = HeraldJson.Serialize(HeraldJson.Parse("{\"x\":[1,\"y\",{\"z\":null}]}"));
        Equal("{\"x\":[1,\"y\",{\"z\":null}]}", roundTrip);
    }

    static void RejectsBadJson()
    {
        foreach (var bad in new[] { "", "{", "{\"a\" 1}", "[1,]", "tru", "{\"a\":1} x", "\"open" })
        {
            var threw = false;
            try { HeraldJson.Parse(bad); }
            catch (FormatException) { threw = true; }
            True(threw, "no FormatException for: " + bad);
        }
    }

    static void WritesOptions()
    {
        // Audit K2-06: only the fields the app set, so the native defaults apply to the rest.
        Equal("{}", new HeraldOptions().ToJson());
        Equal("{\"trackExternalPushes\":false,\"foregroundSessionTimeoutSeconds\":45}",
            new HeraldOptions { TrackExternalPushes = false, ForegroundSessionTimeoutSeconds = 45 }.ToJson());
        var custom = new HeraldOptions { DeviceDataCollection = DeviceDataCollection.Minimal, LogLevel = HeraldLogLevel.Debug, TrackDeepLinks = false };
        var parsed = (Dictionary<string, object>)HeraldJson.Parse(custom.ToJson());
        Equal("minimal", (string)parsed["deviceDataCollection"]);
        Equal("debug", (string)parsed["logLevel"]);
        Equal(false, (bool)parsed["trackDeepLinks"]);
    }

    static FakePlatform UseFake()
    {
        var fake = new FakePlatform();
        Herald.Platform = fake;
        return fake;
    }

    static void RoutesCallsToThePlatform()
    {
        var fake = UseFake();
        Herald.Configure("key", "https://h.example");
        Herald.Identify("u1");
        Herald.Identify("u2", new Dictionary<string, object> { { "plan", "pro" } });
        Herald.Track("level", new Dictionary<string, object> { { "n", 3 } }, "1-0-0");
        Herald.Screen("home");
        Herald.TrackPurchase("gems", 4.99, "usd", 2);
        Herald.SetAttribute("tags", new List<string> { "a" });
        Herald.SetEmail(null);
        Herald.LogClick(null);
        Equal(string.Join("|", new[]
        {
            "Configure key https://h.example " + new HeraldOptions().ToJson(),
            "Identify u1 {}",
            "Identify u2 {\"plan\":\"pro\"}",
            "Track level {\"n\":3} 1-0-0",
            "Screen home {}",
            "TrackPurchase gems 4.99 usd 2 {}",
            "SetAttributes {\"tags\":[\"a\"]}",
            "SetEmail <null>",
        }), string.Join("|", fake.Calls), "calls");
        True(UnityEngine.Debug.Messages.Exists(m => m.Contains("LogClick called with a null card")), "null card warning");
    }

    static void ReadsExperiences()
    {
        UseFake();
        Equal(1.0, (double)Herald.Experience("onboarding_flow")["steps"], "experience value");
        True(Herald.Experience("unknown") == null, "unknown experience");
    }

    static void MapsEmptyStringsToNull()
    {
        var fake = UseFake();
        Herald.SetEmail("");
        Herald.SetPhone("");
        Herald.SetUserToken("");
        Herald.SetEmail("a@b.co");
        Equal("SetEmail <null>|SetPhone <null>|SetUserToken <null>|SetEmail a@b.co", string.Join("|", fake.Calls));
    }

    // The shape HeraldUnityBridge.swift (CardJSON) and HeraldUnityBridge.java (cardsJson) write.
    const string CardsJson = "[{\"id\":\"c1\",\"type\":\"captioned_image\",\"title\":\"Hi\",\"body\":\"B\",\"cta\":\"Go\",\"imageUrl\":\"https://i\","
        + "\"url\":\"app://x\",\"extras\":{\"rank\":2,\"tags\":[\"a\"]},\"pinned\":true,\"dismissible\":false,\"categories\":[\"news\"],"
        + "\"createdAt\":1764150000000,\"expiresAt\":1764160000000,\"viewed\":true,\"clicked\":false,\"dismissed\":false,\"decisionId\":\"d1\","
        + "\"videoUrl\":\"https://v\",\"videoPosterUrl\":\"https://i\",\"videoAutoplay\":true,\"credit\":{\"name\":\"Ana\",\"sourceUrl\":\"https://s\"}},"
        + "{\"id\":\"c2\",\"type\":\"classic\",\"extras\":{},\"pinned\":false,\"dismissible\":true,\"categories\":[],\"createdAt\":0,"
        + "\"viewed\":false,\"clicked\":false,\"dismissed\":false}]";

    static void ReadsContentCards()
    {
        var fake = UseFake();
        IReadOnlyList<ContentCard> raised = null;
        Action<IReadOnlyList<ContentCard>> handler = cards => raised = cards;
        Herald.ContentCardsChanged += handler;
        Herald.OnContentCards(CardsJson);
        Herald.ContentCardsChanged -= handler;

        Equal(2, Herald.ContentCards.Count);
        True(ReferenceEquals(raised, Herald.ContentCards), "event carries the new list");
        var c = Herald.ContentCards[0];
        Equal("c1", c.Id);
        Equal(ContentCardType.CaptionedImage, c.Type);
        Equal("Hi", c.Title);
        Equal("Go", c.Cta);
        Equal("app://x", c.Url);
        Equal(2.0, (double)c.Extras["rank"]);
        Equal(true, c.Pinned);
        Equal(false, c.Dismissible);
        Equal("news", c.Categories[0]);
        Equal(1764150000000L, c.CreatedAt.ToUnixTimeMilliseconds());
        Equal(1764160000000L, c.ExpiresAt.Value.ToUnixTimeMilliseconds());
        Equal(true, c.Viewed);
        Equal("d1", c.DecisionId);
        // Audit K2-01: video poster, autoplay and media credit reach C#.
        Equal("https://v", c.VideoUrl);
        Equal("https://i", c.VideoPosterUrl);
        Equal(true, c.VideoAutoplay);
        Equal("Ana", c.Credit.Name);
        Equal(null, c.Credit.ProfileUrl);
        Equal("https://s", c.Credit.SourceUrl);
        var plain = Herald.ContentCards[1];
        Equal(ContentCardType.Classic, plain.Type);
        Equal(null, plain.Title);
        Equal(null, plain.ExpiresAt);
        Equal(false, plain.VideoAutoplay);
        Equal(null, plain.Credit);

        Herald.LogImpression(c);
        Herald.LogDismissal(plain);
        Equal("LogCard c1 Impression|LogCard c2 Dismissal", string.Join("|", fake.Calls));
    }

    static void ReadsBanners()
    {
        var fake = new FakePlatform { BannerReply = "{\"id\":\"b1\",\"placement\":\"home_top\",\"title\":\"Spring sale\",\"cta\":\"Shop\",\"expiresAt\":1764160000000}" };
        Herald.Platform = fake;
        var b = Herald.GetBanner("home_top");
        Equal("b1", b.Id);
        Equal("home_top", b.Placement);
        Equal("Spring sale", b.Title);
        Equal(null, b.Body);
        Equal("Shop", b.Cta);
        Equal(1764160000000L, b.ExpiresAt.Value.ToUnixTimeMilliseconds());
        fake.BannerReply = "null";
        Equal(null, Herald.GetBanner("feed_top"));
        Herald.LogImpression(b);
        Herald.LogClick(b);
        Equal("BannerJson home_top|BannerJson feed_top|LogBanner b1 Impression|LogBanner b1 Click", string.Join("|", fake.Calls));
    }

    static void KeepsCardsOnBadJson()
    {
        Herald.OnContentCards(CardsJson);
        Herald.OnContentCards("[{\"id\":");
        Equal(2, Herald.ContentCards.Count);
        True(UnityEngine.Debug.Messages.Exists(m => m.Contains("Unreadable content cards")), "error logged");
    }

    sealed class Delegate : IInAppMessageDelegate
    {
        public InAppMessage Seen;
        public Func<InAppMessage, InAppMessageDisplayChoice> Answer;
        public InAppMessageDisplayChoice ShouldDisplay(InAppMessage message)
        {
            Seen = message;
            return Answer(message);
        }
    }

    static void AsksTheInAppDelegate()
    {
        const string message = "{\"id\":\"m1\",\"type\":\"modal\",\"priority\":5,\"header\":\"H\",\"body\":\"B\",\"imageUrl\":\"https://i\",\"decisionId\":\"d\"}";
        Herald.InAppMessageDelegate = null;
        Equal(0, Herald.ShouldDisplay(message), "no delegate");

        var d = new Delegate { Answer = _ => InAppMessageDisplayChoice.Later };
        Herald.InAppMessageDelegate = d;
        Equal(1, Herald.ShouldDisplay(message), "later");
        Equal("m1", d.Seen.Id);
        Equal(InAppMessageType.Modal, d.Seen.Type);
        Equal(5, d.Seen.Priority);
        Equal("H", d.Seen.Header);
        Equal("d", d.Seen.DecisionId);

        d.Answer = _ => InAppMessageDisplayChoice.Discard;
        Equal(2, Herald.ShouldDisplay(message), "discard");
        d.Answer = _ => throw new InvalidOperationException("boom");
        Equal(0, Herald.ShouldDisplay(message), "a throwing delegate shows the message");
        Herald.InAppMessageDelegate = null;
    }

    // What Unity 6 generates (settings.gradle and unityLibrary/build.gradle), placeholders already replaced.
    const string Unity6Settings = "pluginManagement {\n    repositories {\n        gradlePluginPortal()\n        google()\n        mavenCentral()\n    }\n}\n\n"
        + "include ':launcher', ':unityLibrary'\n\ndependencyResolutionManagement {\n    repositoriesMode.set(RepositoriesMode.PREFER_SETTINGS)\n"
        + "    repositories {\n        google()\n        mavenCentral()\n        flatDir {\n            dirs \"${project(':unityLibrary').projectDir}/libs\"\n        }\n    }\n}\n";

    const string Unity6LibraryBuild = "apply plugin: 'com.android.library'\napply from: '../shared/keepUnitySymbols.gradle'\n\n"
        + "dependencies {\n    implementation fileTree(dir: 'libs', include: ['*.jar'])\n\n}\n\nandroid {\n    namespace \"com.unity3d.player\"\n}\n";

    static void PatchesUnityGradleFiles()
    {
        var settings = HeraldAndroidGradle.AddJitPack(Unity6Settings);
        var plugins = settings.IndexOf("pluginManagement", StringComparison.Ordinal);
        var resolution = settings.IndexOf("dependencyResolutionManagement", StringComparison.Ordinal);
        var jitpack = settings.IndexOf("jitpack.io", StringComparison.Ordinal);
        True(jitpack > resolution && resolution > plugins, "JitPack goes in dependencyResolutionManagement");
        True(settings.Contains("        mavenCentral()\n        maven { url 'https://jitpack.io' }\n        flatDir"), "after mavenCentral: " + settings);
        Equal(settings, HeraldAndroidGradle.AddJitPack(settings), "idempotent");

        var build = HeraldAndroidGradle.AddDependencies(Unity6LibraryBuild);
        True(build.Contains("dependencies {\n" + HeraldAndroidGradle.Dependencies + "    implementation fileTree"), build);
        True(build.Contains("herald-core:" + Herald.SdkVersion + "'"), "pins the wrapped version");
        Equal(build, HeraldAndroidGradle.AddDependencies(build), "idempotent");

        foreach (var broken in new Func<string>[]
        {
            () => HeraldAndroidGradle.AddJitPack("include ':launcher'\n"),
            () => HeraldAndroidGradle.AddDependencies("android {\n    dependencies {\n    }\n}\n"),
        })
        {
            var threw = false;
            try { broken(); }
            catch (UnityEditor.Build.BuildFailedException) { threw = true; }
            True(threw, "fails the build when the Gradle file isn't Unity 6's");
        }
    }

    static void ChecksIosSettings()
    {
        True(!HeraldIosPostProcess.SupportsHerald("15.0"), "15.0");
        True(!HeraldIosPostProcess.SupportsHerald("13"), "13");
        True(HeraldIosPostProcess.SupportsHerald("16.0"), "16.0");
        True(HeraldIosPostProcess.SupportsHerald("16"), "16");
        True(HeraldIosPostProcess.SupportsHerald("17.2"), "17.2");
        Equal("x\n#define UNITY_USES_REMOTE_NOTIFICATIONS 1\ny",
            HeraldIosPostProcess.EnableRemoteNotifications("x\n#define UNITY_USES_REMOTE_NOTIFICATIONS 0\ny"));
    }

    static void SendsAnchorsAsScreenFractions()
    {
        var fake = UseFake();
        UnityEngine.Screen.width = 1000;
        UnityEngine.Screen.height = 2000;
        // 100 px from the left, its bottom edge 400 px above the screen's bottom: its top is 1500 px from the top.
        Herald.RegisterAnchor("log-workout", new UnityEngine.Rect(100, 400, 200, 100));
        Herald.RegisterAnchor("log-workout", new UnityEngine.Rect(100, 400, 200, 100)); // unchanged: not sent
        Herald.UnregisterAnchor("log-workout");
        Equal("RegisterAnchor log-workout 0.1 0.75 0.2 0.05|UnregisterAnchor log-workout", string.Join("|", fake.Calls), "anchor calls");
    }

    sealed class FakePlatform : IHeraldPlatform
    {
        public readonly List<string> Calls = new List<string>();
        void Add(params object[] parts) => Calls.Add(string.Join(" ", Array.ConvertAll(parts, p => p ?? "<null>")));

        public void Configure(string appKey, string endpoint, string optionsJson) => Add("Configure", appKey, endpoint, optionsJson);
        public void Identify(string userId, string traitsJson) => Add("Identify", userId, traitsJson);
        public void SetUserToken(string token) => Add("SetUserToken", token);
        public void Reset() => Add("Reset");
        public string HeraldId => "7K3M-9QXA";
        public string ExperienceJson(string key) => key == "onboarding_flow" ? "{\"steps\":1}" : null;
        public void Track(string eventName, string propertiesJson, string schemaVersion) => Add("Track", eventName, propertiesJson, schemaVersion);
        public void Screen(string name, string propertiesJson) => Add("Screen", name, propertiesJson);
        public void TrackPurchase(string productId, double price, string currency, int quantity, string propertiesJson) =>
            Add("TrackPurchase", productId, price.ToString(CultureInfo.InvariantCulture), currency, quantity, propertiesJson);
        public void SetAttributes(string attributesJson) => Add("SetAttributes", attributesJson);
        public void SetEmail(string email) => Add("SetEmail", email);
        public void SetPhone(string phone) => Add("SetPhone", phone);
        public void RequestPushAuthorization() => Add("RequestPushAuthorization");
        public void Flush() => Add("Flush");
        public void SetEnabled(bool enabled) => Add("SetEnabled", enabled);
        public bool IsEnabled => true;
        public void WipeData() => Add("WipeData");
        public void RefreshContentCards() => Add("RefreshContentCards");
        public void LogCard(string cardId, CardAction action) => Add("LogCard", cardId, action);
        public void ShowNext() => Add("ShowNext");
        public void RegisterAnchor(string id, float x, float y, float width, float height) =>
            Add("RegisterAnchor", id, F(x), F(y), F(width), F(height));
        public void UnregisterAnchor(string id) => Add("UnregisterAnchor", id);
        static string F(float v) => v.ToString(CultureInfo.InvariantCulture);
        public string BannerReply = "null";
        public string BannerJson(string placement) { Add("BannerJson", placement); return BannerReply; }
        public void LogBanner(string bannerId, CardAction action) => Add("LogBanner", bannerId, action);
    }
#endif
}
