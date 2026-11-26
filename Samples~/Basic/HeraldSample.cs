using System.Collections.Generic;
using HeraldSDK;
using UnityEngine;

/// <summary>
/// Add this to a GameObject in your first scene, fill in your app key and Herald URL, and build for iOS or Android.
/// In the Editor every call is logged and nothing is sent.
/// </summary>
public class HeraldSample : MonoBehaviour, IInAppMessageDelegate
{
    [SerializeField] string appKey = "YOUR_APP_KEY";
    [SerializeField] string endpoint = "https://YOUR_HERALD_HOST";

    /// <summary>Set while a level is being played, so in-app messages wait for a break.</summary>
    public static volatile bool InLevel;

    void Start()
    {
        Herald.Configure(appKey, endpoint, new HeraldOptions { LogLevel = HeraldLogLevel.Debug });
        Herald.InAppMessageDelegate = this;
        Herald.ContentCardsChanged += OnContentCards;

        Herald.Identify("user-123", new Dictionary<string, object> { { "plan", "free" } });
        Herald.SetEmail("player@example.com");
        Herald.Track("level_completed", new Dictionary<string, object> { { "level", 3 }, { "stars", 2 } });
        Herald.RequestPushAuthorization();
        Debug.Log("Herald Support ID: " + (Herald.HeraldId ?? "not known yet"));
    }

    void OnDestroy()
    {
        Herald.ContentCardsChanged -= OnContentCards;
    }

    void OnContentCards(IReadOnlyList<ContentCard> cards)
    {
        foreach (var card in cards)
        {
            Debug.Log("Card " + card.Id + ": " + card.Title);
            Herald.LogImpression(card); // when your UI shows it; LogClick and LogDismissal when the player acts
        }
    }

    // Called on the Android UI thread: read a flag, don't call Unity APIs.
    public InAppMessageDisplayChoice ShouldDisplay(InAppMessage message) =>
        InLevel ? InAppMessageDisplayChoice.Later : InAppMessageDisplayChoice.Display;

    /// <summary>Call when a level ends to offer a message that waited.</summary>
    public static void LevelEnded()
    {
        InLevel = false;
        Herald.ShowNext();
    }
}
