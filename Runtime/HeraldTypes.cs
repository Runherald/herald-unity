using System;
using System.Collections.Generic;

namespace HeraldSDK
{
    /// <summary>Which device data tiers are sent. See the iOS and Android API references.</summary>
    public enum DeviceDataCollection { Standard, Minimal }

    /// <summary>Lowest level the native SDK writes to the unified log (iOS) or Logcat (Android).</summary>
    public enum HeraldLogLevel { None, Error, Warning, Info, Debug }

    /// <summary>
    /// Settings for <see cref="Herald.Configure"/>. Each maps to the native setting of the same name; a null field keeps
    /// the native SDK's default.
    /// </summary>
    public sealed class HeraldOptions
    {
        public DeviceDataCollection? DeviceDataCollection;
        public HeraldLogLevel? LogLevel;
        /// <summary>Seconds between automatic flushes in the foreground.</summary>
        public int? FlushIntervalSeconds;
        /// <summary>Queued event count that starts a flush.</summary>
        public int? FlushAt;
        /// <summary>Minimum seconds between two triggered in-app messages.</summary>
        public int? InAppMinimumIntervalSeconds;
        public bool? TrackLifecycleEvents;
        public bool? TrackDeepLinks;
        /// <summary>Records a push your app sent itself (not from Herald) as <c>$external_push</c>. On by default.</summary>
        public bool? TrackExternalPushes;
        /// <summary>Foreground inactivity that ends a session. Android rounds up to whole minutes.</summary>
        public int? ForegroundSessionTimeoutSeconds;
        /// <summary>Time in the background that ends a session. Android rounds up to whole minutes.</summary>
        public int? BackgroundSessionTimeoutSeconds;

        internal string ToJson()
        {
            var o = new Dictionary<string, object>
            {
                { "deviceDataCollection", DeviceDataCollection?.ToString().ToLowerInvariant() },
                { "logLevel", LogLevel?.ToString().ToLowerInvariant() },
                { "flushIntervalSeconds", FlushIntervalSeconds },
                { "flushAt", FlushAt },
                { "inAppMinimumIntervalSeconds", InAppMinimumIntervalSeconds },
                { "trackLifecycleEvents", TrackLifecycleEvents },
                { "trackDeepLinks", TrackDeepLinks },
                { "trackExternalPushes", TrackExternalPushes },
                { "foregroundSessionTimeoutSeconds", ForegroundSessionTimeoutSeconds },
                { "backgroundSessionTimeoutSeconds", BackgroundSessionTimeoutSeconds },
            };
            foreach (var key in new List<string>(o.Keys)) if (o[key] == null) o.Remove(key);
            return HeraldJson.Serialize(o);
        }
    }

    /// <summary>The banner Herald picked for this person in one placement, for your own banner UI.</summary>
    public sealed class Banner
    {
        public string Id { get; private set; }
        /// <summary>The placement key, such as "home_top".</summary>
        public string Placement { get; private set; }
        public string Title { get; private set; }
        public string Body { get; private set; }
        public string ImageUrl { get; private set; }
        public string Cta { get; private set; }
        /// <summary>Deep link or web URL to open on click.</summary>
        public string Url { get; private set; }
        public DateTimeOffset? ExpiresAt { get; private set; }
        public string DecisionId { get; private set; }

        internal static Banner FromJson(Dictionary<string, object> j)
        {
            var expires = ContentCard.Number(j, "expiresAt");
            return new Banner
            {
                Id = ContentCard.Text(j, "id"),
                Placement = ContentCard.Text(j, "placement"),
                Title = ContentCard.Text(j, "title"),
                Body = ContentCard.Text(j, "body"),
                ImageUrl = ContentCard.Text(j, "imageUrl"),
                Cta = ContentCard.Text(j, "cta"),
                Url = ContentCard.Text(j, "url"),
                ExpiresAt = expires.HasValue ? DateTimeOffset.FromUnixTimeMilliseconds((long)expires.Value) : (DateTimeOffset?)null,
                DecisionId = ContentCard.Text(j, "decisionId"),
            };
        }
    }

    public enum ContentCardType { Classic, CaptionedImage, ImageOnly }

    /// <summary>A content card synced from Herald, for your own card UI.</summary>
    public sealed class ContentCard
    {
        public string Id { get; private set; }
        public ContentCardType Type { get; private set; }
        public string Title { get; private set; }
        public string Body { get; private set; }
        public string Cta { get; private set; }
        public string ImageUrl { get; private set; }
        /// <summary>Deep link or web URL to open on click.</summary>
        public string Url { get; private set; }
        public string VideoUrl { get; private set; }
        /// <summary>The video's poster image (the same as <see cref="ImageUrl"/>).</summary>
        public string VideoPosterUrl { get; private set; }
        /// <summary>Play the video muted and looped while the card is on screen.</summary>
        public bool VideoAutoplay { get; private set; }
        /// <summary>Attribution for a stock photo or video; show it with the media. Null when there is none.</summary>
        public MediaCredit Credit { get; private set; }
        /// <summary>Custom key-value data: string, double, bool, null, List&lt;object&gt; or Dictionary&lt;string, object&gt; values.</summary>
        public IReadOnlyDictionary<string, object> Extras { get; private set; }
        public bool Pinned { get; private set; }
        public bool Dismissible { get; private set; }
        public IReadOnlyList<string> Categories { get; private set; }
        public DateTimeOffset CreatedAt { get; private set; }
        public DateTimeOffset? ExpiresAt { get; private set; }
        public bool Viewed { get; private set; }
        public bool Clicked { get; private set; }
        public bool Dismissed { get; private set; }
        public string DecisionId { get; private set; }

        internal static ContentCard FromJson(Dictionary<string, object> j)
        {
            var categories = new List<string>();
            if (j.TryGetValue("categories", out var c) && c is List<object> list)
                foreach (var item in list) if (item is string s) categories.Add(s);
            var expires = Number(j, "expiresAt");
            return new ContentCard
            {
                Id = Text(j, "id"),
                Type = Text(j, "type") == "captioned_image" ? ContentCardType.CaptionedImage
                    : Text(j, "type") == "image_only" ? ContentCardType.ImageOnly : ContentCardType.Classic,
                Title = Text(j, "title"),
                Body = Text(j, "body"),
                Cta = Text(j, "cta"),
                ImageUrl = Text(j, "imageUrl"),
                Url = Text(j, "url"),
                VideoUrl = Text(j, "videoUrl"),
                VideoPosterUrl = Text(j, "videoPosterUrl"),
                VideoAutoplay = Flag(j, "videoAutoplay"),
                Credit = j.TryGetValue("credit", out var cr) && cr is Dictionary<string, object> credit && Text(credit, "name") != null
                    ? new MediaCredit { Name = Text(credit, "name"), ProfileUrl = Text(credit, "profileUrl"), SourceUrl = Text(credit, "sourceUrl") }
                    : null,
                Extras = j.TryGetValue("extras", out var e) && e is Dictionary<string, object> extras ? extras : new Dictionary<string, object>(),
                Pinned = Flag(j, "pinned"),
                Dismissible = Flag(j, "dismissible"),
                Categories = categories,
                CreatedAt = DateTimeOffset.FromUnixTimeMilliseconds((long)(Number(j, "createdAt") ?? 0)),
                ExpiresAt = expires.HasValue ? DateTimeOffset.FromUnixTimeMilliseconds((long)expires.Value) : (DateTimeOffset?)null,
                Viewed = Flag(j, "viewed"),
                Clicked = Flag(j, "clicked"),
                Dismissed = Flag(j, "dismissed"),
                DecisionId = Text(j, "decisionId"),
            };
        }

        internal static string Text(Dictionary<string, object> j, string key) => j.TryGetValue(key, out var v) ? v as string : null;
        internal static bool Flag(Dictionary<string, object> j, string key) => j.TryGetValue(key, out var v) && v is bool b && b;
        internal static double? Number(Dictionary<string, object> j, string key) => j.TryGetValue(key, out var v) && v is double d ? d : (double?)null;
    }

    /// <summary>Who made a stock photo or video, and where it came from.</summary>
    public sealed class MediaCredit
    {
        public string Name { get; internal set; }
        public string ProfileUrl { get; internal set; }
        /// <summary>The photo or video on its provider's site.</summary>
        public string SourceUrl { get; internal set; }
    }

    public enum InAppMessageType { Slideup, Modal, Full, Html, Survey, Screens, Tooltip }

    /// <summary>The in-app message the native presenter is about to show, as passed to <see cref="IInAppMessageDelegate"/>.</summary>
    public sealed class InAppMessage
    {
        public string Id { get; private set; }
        public InAppMessageType Type { get; private set; }
        /// <summary>Higher wins when several messages match.</summary>
        public int Priority { get; private set; }
        public string Header { get; private set; }
        public string Body { get; private set; }
        public string ImageUrl { get; private set; }
        public string DecisionId { get; private set; }

        internal static InAppMessage FromJson(Dictionary<string, object> j)
        {
            var type = ContentCard.Text(j, "type");
            return new InAppMessage
            {
                Id = ContentCard.Text(j, "id"),
                Type = type == "modal" ? InAppMessageType.Modal
                    : type == "full" ? InAppMessageType.Full
                    : type == "html" ? InAppMessageType.Html
                    : type == "survey" ? InAppMessageType.Survey
                    : type == "screens" ? InAppMessageType.Screens
                    : type == "tooltip" ? InAppMessageType.Tooltip : InAppMessageType.Slideup,
                Priority = (int)(ContentCard.Number(j, "priority") ?? 0),
                Header = ContentCard.Text(j, "header"),
                Body = ContentCard.Text(j, "body"),
                ImageUrl = ContentCard.Text(j, "imageUrl"),
                DecisionId = ContentCard.Text(j, "decisionId"),
            };
        }
    }

    public enum InAppMessageDisplayChoice
    {
        /// <summary>Show now.</summary>
        Display,
        /// <summary>Keep it pending; offered again automatically or with <see cref="Herald.ShowNext"/>.</summary>
        Later,
        /// <summary>Drop this occurrence; the message stays eligible for its next trigger.</summary>
        Discard,
    }

    /// <summary>
    /// Asked when an in-app message is about to appear. On Android it is called on the Android UI thread, not Unity's
    /// main thread, so don't call Unity APIs from it. Return quickly: the native SDK waits for the answer. It can be
    /// asked more than once for the same message. If it throws, the message shows.
    /// </summary>
    public interface IInAppMessageDelegate
    {
        InAppMessageDisplayChoice ShouldDisplay(InAppMessage message);
    }
}
