# Changelog

## 0.7.0

Released 2026-12-08. The first Unity package (`com.herald.sdk`). It pins herald-ios and herald-android 0.7.0: configure,
identify and reset, user token, track, screen, purchases, attributes, email and phone, push permission and taps,
`HeraldId`, flush, `SetEnabled` and `WipeData`, content cards (list, change event, impression, click and dismissal) and
in-app messages shown by the native presenter with an `IInAppMessageDelegate` to show, defer or discard them, and banners as data (`Herald.GetBanner`, `LogImpression`, `LogClick`).
`Herald.Experience(key)` returns the person's experience value (needs herald-ios and herald-android 0.7.0).
