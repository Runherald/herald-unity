# Herald SDK for Unity

`com.herald.sdk` is a Unity package with a C# API over the native [Herald](https://runherald.com) SDKs: herald-ios (Swift Package Manager) on
iOS and herald-android (JitPack) on Android. It is a thin wrapper: every call goes to the native SDK, which does the
work (queueing, sessions, push, the in-app message presenter). In the Editor and on other platforms each call is logged
and nothing is sent.

Docs: heraldsdk.com/docs/overview/install-unity.

## Requirements

- Unity 6 (6000.0) or later, IL2CPP.
- iOS: Target minimum iOS Version 16.0 (the build fails with a message otherwise). Xcode 16 or later; App Store uploads need Xcode 26 (Apple's requirement since 2026-04-28).
- Android: minimum API level 26, Application Entry Point **GameActivity** (the native in-app presenter needs a
  `ComponentActivity`; with the legacy Activity entry point in-app messages wait and a warning is logged).

## Install

Package Manager > **+** > **Add package from git URL**:

```
https://github.com/Runherald/herald-unity.git#0.7.0
```

or in `Packages/manifest.json`: `"com.herald.sdk": "https://github.com/Runherald/herald-unity.git#0.7.0"`.
Append `#<tag or commit>` to pin a version.

The herald repo is private, so today that URL only works for people with access to it (Unity uses your git
credentials). Publishing a public mirror of `sdks/unity` (as `ios/` and `android/` are mirrored to herald-ios and
herald-android) is a later step.

## Use

```csharp
using System.Collections.Generic;
using HeraldSDK;

Herald.Configure("YOUR_APP_KEY", "https://YOUR_HERALD_HOST", new HeraldOptions { LogLevel = HeraldLogLevel.Debug });
Herald.Identify("user-123", new Dictionary<string, object> { { "plan", "free" } });
Herald.Track("level_completed", new Dictionary<string, object> { { "level", 3 } });
Herald.RequestPushAuthorization();
Herald.ContentCardsChanged += cards => { /* draw them; Herald.LogImpression(card) when shown */ };
```

The **Basic** sample (Package Manager > Herald SDK > Samples) shows each call, including an `IInAppMessageDelegate`
that holds messages during gameplay.

| C# | iOS | Android |
|---|---|---|
| `Configure(appKey, endpoint, options)` | `Herald.configure` + `useDefaultInAppUI()` | `Herald.configure` + `HeraldInAppPresenter.install()` |
| `Identify`, `SetUserToken`, `Reset`, `HeraldId` | same names | same names |
| `Experience(key)` (native 0.7.0) | `Herald.shared.experience` | `Herald.experience` |
| `Track`, `Screen`, `TrackPurchase` | same names | same names |
| `SetAttribute(s)`, `SetEmail`, `SetPhone` | same names | same names |
| `RequestPushAuthorization()` | `requestPushAuthorization()` | `requestPushAuthorization(activity)` |
| `Flush`, `SetEnabled`, `IsEnabled`, `WipeData` | same names | same names |
| `ContentCards`, `ContentCardsChanged`, `RefreshContentCards` | `contentCards.updates` | `contentCards` (StateFlow) |
| `LogImpression`, `LogClick`, `LogDismissal` (cards) | same names | same names |
| `InAppMessageDelegate`, `ShowNext` | `inAppMessageDelegate`, `showNext` | `inAppMessageDelegate`, `showNext` |
| `RegisterAnchor(id, screenRect)`, `UnregisterAnchor(id)` | `registerAnchor` on an invisible stand-in view | `registerAnchor` on an invisible stand-in view |

Not wrapped in this version (call them from native code if you need them): `setSubscription`, `setLocation`,
`setConsent`, `trackExternalPush`, custom in-app presenters, `deepLinkHandler`, Live Activities, push stories and
geofences. Deep links from pushes, cards and messages open through the system, so links with your app's scheme arrive
in `Application.deepLinkActivated`.

## How it hooks in

- iOS: `Plugins/iOS/HeraldUnityBridge.swift` exposes C functions that `Runtime/HeraldIos.cs` calls with
  `DllImport("__Internal")`. `HeraldUnityLoader.m` installs a `UNUserNotificationCenter` delegate as the app finishes
  launching (taps go to Herald; other notifications, and foreground presentation, go to a delegate that was there
  before; a plugin that sets its own delegate later, such as Unity Mobile Notifications, replaces it and must forward
  responses to `Herald.shared.handleNotificationResponse`) and forwards the APNs token Unity broadcasts. `Editor/HeraldIosPostProcess.cs` adds the herald-ios package
  (`HeraldSDK`, `HeraldUI`, exact version `Herald.SdkVersion`) to the UnityFramework target with Unity's
  `PBXProject.AddRemotePackageReferenceAtVersion`, sets `SWIFT_VERSION` 5.0 there, and sets
  `UNITY_USES_REMOTE_NOTIFICATIONS` to 1 in `Classes/Preprocessor.h` so Unity forwards the token.
- Android: `Plugins/Android/HeraldUnityBridge.java` is called from `Runtime/HeraldAndroid.cs` through JNI and calls
  herald-core; content cards and the in-app delegate come back through an `AndroidJavaProxy`.
  `Editor/HeraldAndroidGradle.cs` (an `IPostGenerateGradleAndroidProject`) adds JitPack to `settings.gradle`,
  `herald-core`, `herald-ui`, `herald-fcm` and `kotlinx-coroutines-android` to `unityLibrary/build.gradle`, and R8
  keep rules to `unityLibrary/proguard-unity.txt`. No External Dependency Manager or custom Gradle template.
  Because Unity runs C# after its activity has started, the bridge replays that activity's start and resume into
  herald-core so the session, flush timer and in-app display start at once.

## Push setup

- iOS: add the Push Notifications capability (and Background Modes > Remote notifications if you want silent pushes
  to wake the app) to the Unity-iPhone target, and upload your APNs key in the console. A silent sync push doesn't
  refresh messages in the background here (Unity answers the fetch handler itself); they refresh at the next session.
- Android: `herald-fcm` registers its `FirebaseMessagingService`. Firebase must be initialized in the app, which the
  Firebase Unity SDK's **FirebaseApp** package does from your `google-services.json`. Don't add the **Firebase
  Messaging** Unity package as well: only one messaging service receives each push.

## Tests

From this folder (`Tests~` is ignored by Unity):

```bash
cd Tests~/dotnet && dotnet run                                  # C# tests (JSON, models, routing, Gradle and Xcode helpers)
dotnet build -p:HeraldDefines=UNITY_IOS                         # compiles the iOS DllImport layer against stubs
dotnet build -p:HeraldDefines=UNITY_ANDROID                     # compiles the Android JNI layer against stubs
cd ../ios-bridge && xcodebuild -scheme HeraldUnityBridgeCheck -destination 'generic/platform=iOS Simulator' build
cd ../android && ../../../android/gradlew -p . testDebugUnitTest # compiles and tests the Java bridge (JitPack artifacts)
```

The stubs mirror only the Unity signatures this package calls. What needs a Unity build to check: the post-process
steps against a real generated Xcode and Gradle project, IL2CPP marshaling of the callbacks, `AndroidJavaProxy`
dispatch, push token delivery, taps and the native presenters inside a Unity app.

## Releasing

`Herald.SdkVersion` (`Runtime/Herald.cs`) pins the native versions the build adds, and `package.json` carries the same
version. Bump both with the native SDKs (see `sdks/README.md`).

## Unity metadata

Unity reads a package from git as read-only, so every file and folder Unity imports ships with a hand-written `.meta`
(GUID and importer settings: the Swift and Objective-C files are iOS-only plugins, the Java file Android-only). Add a
`.meta` with a new random GUID for any file you add outside the `~` folders.
