import Foundation
import HeraldSDK
import HeraldUI
import UIKit
import UserNotifications

// C functions called from C# (Runtime/HeraldIos.cs) through DllImport("__Internal"), and from HeraldUnityLoader.m.
// Strings arrive as UTF-8 C strings (NULL for a C# null); dictionaries as JSON.

public typealias HeraldUnityCardsCallback = @convention(c) (UnsafePointer<CChar>?) -> Void
public typealias HeraldUnityShouldDisplayCallback = @convention(c) (UnsafePointer<CChar>?) -> Int32

private func string(_ pointer: UnsafePointer<CChar>?) -> String? {
    pointer.map { String(cString: $0) }
}

private func values(_ json: UnsafePointer<CChar>?) -> [String: HeraldValue] {
    guard let data = string(json)?.data(using: .utf8) else { return [:] }
    do {
        return try JSONDecoder().decode([String: HeraldValue].self, from: data)
    } catch {
        NSLog("[Herald] Unreadable JSON from C#: %@", String(describing: error))
        return [:]
    }
}

@_cdecl("HeraldUnity_configure")
public func HeraldUnity_configure(
    _ appKey: UnsafePointer<CChar>?, _ endpoint: UnsafePointer<CChar>?, _ optionsJson: UnsafePointer<CChar>?,
    _ onCards: HeraldUnityCardsCallback, _ shouldDisplay: HeraldUnityShouldDisplayCallback
) {
    guard let url = string(endpoint).flatMap(URL.init(string:)) else {
        NSLog("[Herald] Configure: the endpoint is not a URL; the SDK did not start")
        return
    }
    let options = string(optionsJson)?.data(using: .utf8)
        .flatMap { try? JSONSerialization.jsonObject(with: $0) } as? [String: Any] ?? [:]
    Herald.configure(appKey: string(appKey) ?? "", endpoint: url) { c in
        if options["deviceDataCollection"] as? String == "minimal" { c.deviceDataCollection = .minimal }
        switch options["logLevel"] as? String {
        case "none": c.logLevel = .none
        case "error": c.logLevel = .error
        case "info": c.logLevel = .info
        case "debug": c.logLevel = .debug
        case "warning": c.logLevel = .warning
        default: break // not set: keep the native default
        }
        if let v = options["flushIntervalSeconds"] as? Double { c.flushInterval = v }
        if let v = options["flushAt"] as? Int { c.flushAt = v }
        if let v = options["inAppMinimumIntervalSeconds"] as? Double { c.inAppMinimumInterval = v }
        if let v = options["trackLifecycleEvents"] as? Bool { c.trackLifecycleEvents = v }
        if let v = options["trackDeepLinks"] as? Bool { c.trackDeepLinks = v }
        if let v = options["trackExternalPushes"] as? Bool { c.trackExternalPushes = v }
        if let v = options["foregroundSessionTimeoutSeconds"] as? Double { c.foregroundSessionTimeout = v }
        if let v = options["backgroundSessionTimeoutSeconds"] as? Double { c.backgroundSessionTimeout = v }
    }
    Task { @MainActor in HeraldUnityBridge.shared.start(onCards: onCards, shouldDisplay: shouldDisplay) }
}

@_cdecl("HeraldUnity_identify")
public func HeraldUnity_identify(_ userId: UnsafePointer<CChar>?, _ traitsJson: UnsafePointer<CChar>?) {
    Herald.shared.identify(userId: string(userId) ?? "", traits: values(traitsJson))
}

@_cdecl("HeraldUnity_setUserToken")
public func HeraldUnity_setUserToken(_ token: UnsafePointer<CChar>?) {
    Herald.shared.setUserToken(string(token))
}

@_cdecl("HeraldUnity_reset")
public func HeraldUnity_reset() {
    Herald.shared.reset()
}

/// The caller (IL2CPP) frees the returned string.
@_cdecl("HeraldUnity_heraldId")
public func HeraldUnity_heraldId() -> UnsafeMutablePointer<CChar>? {
    Herald.shared.heraldId.flatMap { strdup($0) }
}

/// The experience's value as JSON, or null. The caller (IL2CPP) frees the returned string.
@_cdecl("HeraldUnity_experience")
public func HeraldUnity_experience(_ key: UnsafePointer<CChar>?) -> UnsafeMutablePointer<CChar>? {
    Herald.shared.experience(string(key) ?? "").flatMap { strdup(encode($0)) }
}

@_cdecl("HeraldUnity_track")
public func HeraldUnity_track(_ event: UnsafePointer<CChar>?, _ propertiesJson: UnsafePointer<CChar>?, _ schemaVersion: UnsafePointer<CChar>?) {
    Herald.shared.track(string(event) ?? "", properties: values(propertiesJson), schemaVersion: string(schemaVersion))
}

@_cdecl("HeraldUnity_screen")
public func HeraldUnity_screen(_ name: UnsafePointer<CChar>?, _ propertiesJson: UnsafePointer<CChar>?) {
    Herald.shared.screen(string(name) ?? "", properties: values(propertiesJson))
}

@_cdecl("HeraldUnity_trackPurchase")
public func HeraldUnity_trackPurchase(
    _ productId: UnsafePointer<CChar>?, _ price: Double, _ currency: UnsafePointer<CChar>?, _ quantity: Int32,
    _ propertiesJson: UnsafePointer<CChar>?
) {
    Herald.shared.trackPurchase(
        productId: string(productId) ?? "", price: price, currency: string(currency) ?? "", quantity: Int(quantity),
        properties: values(propertiesJson)
    )
}

@_cdecl("HeraldUnity_setAttributes")
public func HeraldUnity_setAttributes(_ attributesJson: UnsafePointer<CChar>?) {
    Herald.shared.setAttributes(values(attributesJson))
}

@_cdecl("HeraldUnity_setEmail")
public func HeraldUnity_setEmail(_ email: UnsafePointer<CChar>?) {
    Herald.shared.setEmail(string(email))
}

@_cdecl("HeraldUnity_setPhone")
public func HeraldUnity_setPhone(_ phone: UnsafePointer<CChar>?) {
    Herald.shared.setPhone(string(phone))
}

@_cdecl("HeraldUnity_requestPushAuthorization")
public func HeraldUnity_requestPushAuthorization() {
    Task { _ = await Herald.shared.requestPushAuthorization() }
}

@_cdecl("HeraldUnity_flush")
public func HeraldUnity_flush() {
    Herald.shared.flush()
}

@_cdecl("HeraldUnity_setEnabled")
public func HeraldUnity_setEnabled(_ enabled: Int32) {
    Herald.shared.setEnabled(enabled != 0)
}

@_cdecl("HeraldUnity_isEnabled")
public func HeraldUnity_isEnabled() -> Int32 {
    Herald.shared.isEnabled ? 1 : 0
}

@_cdecl("HeraldUnity_wipeData")
public func HeraldUnity_wipeData() {
    Herald.shared.wipeData()
}

@_cdecl("HeraldUnity_refreshContentCards")
public func HeraldUnity_refreshContentCards() {
    Herald.shared.refreshContentCards()
}

/// action: 0 impression, 1 click, 2 dismissal (C# CardAction).
@_cdecl("HeraldUnity_logCard")
public func HeraldUnity_logCard(_ cardId: UnsafePointer<CChar>?, _ action: Int32) {
    let id = string(cardId)
    Task { @MainActor in
        guard let card = Herald.shared.contentCards.cards.first(where: { $0.id == id }) else {
            NSLog("[Herald] No content card with id %@; ignored", id ?? "nil")
            return
        }
        switch action {
        case 0: Herald.shared.logImpression(card)
        case 1: Herald.shared.logClick(card)
        default: Herald.shared.logDismissal(card)
        }
    }
}

/// The placement's banner as JSON (C#'s Banner.FromJson), or "null". Unity calls it on the main thread.
@_cdecl("HeraldUnity_banner")
public func HeraldUnity_banner(_ placement: UnsafePointer<CChar>?) -> UnsafeMutablePointer<CChar>? {
    let banner = MainActor.assumeIsolated { Herald.shared.banner(for: string(placement) ?? "") }
    return strdup(banner.map { encode(BannerJSON($0)) } ?? "null")
}

/// action: 0 impression, 1 click (C# CardAction).
@_cdecl("HeraldUnity_logBanner")
public func HeraldUnity_logBanner(_ bannerId: UnsafePointer<CChar>?, _ action: Int32) {
    let id = string(bannerId)
    Task { @MainActor in
        guard let banner = Herald.shared.banners.banners.first(where: { $0.id == id }) else {
            NSLog("[Herald] No banner with id %@; ignored", id ?? "nil")
            return
        }
        if action == 0 { Herald.shared.logImpression(banner) } else { Herald.shared.logClick(banner) }
    }
}

@_cdecl("HeraldUnity_showNext")
public func HeraldUnity_showNext() {
    Herald.shared.showNext()
}

/// x, y, width and height are fractions of the screen from its top left (C# converts Unity's screen pixels). Unity calls
/// it on the main thread.
@_cdecl("HeraldUnity_registerAnchor")
public func HeraldUnity_registerAnchor(_ id: UnsafePointer<CChar>?, _ x: Double, _ y: Double, _ width: Double, _ height: Double) {
    let id = string(id) ?? ""
    MainActor.assumeIsolated { AnchorProxies.set(id, CGRect(x: x, y: y, width: width, height: height)) }
}

@_cdecl("HeraldUnity_unregisterAnchor")
public func HeraldUnity_unregisterAnchor(_ id: UnsafePointer<CChar>?) {
    let id = string(id) ?? ""
    MainActor.assumeIsolated { AnchorProxies.remove(id) }
}

/// Invisible stand-ins for anchors that Unity draws: laid over the app's window at the anchor's rect, they never take
/// touches, and HeraldUI's tooltip points at them through the native `registerAnchor`. Removing one takes the anchor
/// off screen (the SDK holds it weakly and needs a window).
@MainActor
enum AnchorProxies {
    private static var views: [String: UIView] = [:]

    /// `fraction` of the screen from its top left; Unity's view fills the app's window.
    static func set(_ id: String, _ fraction: CGRect) {
        guard let window = appWindow else { return }
        let view = views[id] ?? UIView()
        view.isUserInteractionEnabled = false
        view.frame = frame(fraction, in: window.bounds.size)
        if view.superview !== window { window.addSubview(view) }
        views[id] = view
        // Every update: a tooltip that waited while the anchor was off screen is offered again.
        Herald.registerAnchor(id, view)
    }

    static func remove(_ id: String) { views.removeValue(forKey: id)?.removeFromSuperview() }

    static func frame(_ fraction: CGRect, in size: CGSize) -> CGRect {
        CGRect(x: fraction.minX * size.width, y: fraction.minY * size.height,
               width: fraction.width * size.width, height: fraction.height * size.height)
    }

    /// The app's own window in the foreground scene (any scene while launching), not Herald's message overlay (one level above).
    private static var appWindow: UIWindow? {
        let scenes = UIApplication.shared.connectedScenes.compactMap { $0 as? UIWindowScene }
        let scene = scenes.first { $0.activationState == .foregroundActive } ?? scenes.first
        return scene?.windows.first { $0.windowLevel == .normal && !$0.isHidden }
    }
}

// Push, called from HeraldUnityLoader.m

/// Installs the notification center delegate. Called when the app finishes launching, before a tap that launched it is
/// delivered, so taps work even before C# calls Configure (the SDK keeps the call until then).
@_cdecl("HeraldUnity_installNotificationDelegate")
public func HeraldUnity_installNotificationDelegate() {
    let center = UNUserNotificationCenter.current()
    if center.delegate !== HeraldUnityNotifications.shared {
        HeraldUnityNotifications.shared.previous = center.delegate
        center.delegate = HeraldUnityNotifications.shared
    }
}

@_cdecl("HeraldUnity_setPushToken")
public func HeraldUnity_setPushToken(_ bytes: UnsafeRawPointer?, _ length: Int32) {
    guard let bytes, length > 0 else { return }
    Herald.shared.setPushToken(Data(bytes: bytes, count: Int(length)))
}

/// Taps go to Herald; other notifications to the delegate that was installed before (for example another plugin's).
/// `previous` is set once, on the main thread, as the app finishes launching.
final class HeraldUnityNotifications: NSObject, UNUserNotificationCenterDelegate, @unchecked Sendable {
    static let shared = HeraldUnityNotifications()
    weak var previous: UNUserNotificationCenterDelegate?

    func userNotificationCenter(
        _ center: UNUserNotificationCenter, didReceive response: UNNotificationResponse,
        withCompletionHandler completionHandler: @escaping () -> Void
    ) {
        if !Herald.shared.handleNotificationResponse(response),
            let previous, previous.responds(to: #selector(UNUserNotificationCenterDelegate.userNotificationCenter(_:didReceive:withCompletionHandler:))) {
            previous.userNotificationCenter?(center, didReceive: response, withCompletionHandler: completionHandler)
            return
        }
        completionHandler()
    }

    func userNotificationCenter(
        _ center: UNUserNotificationCenter, willPresent notification: UNNotification,
        withCompletionHandler completionHandler: @escaping (UNNotificationPresentationOptions) -> Void
    ) {
        if let previous, previous.responds(to: #selector(UNUserNotificationCenterDelegate.userNotificationCenter(_:willPresent:withCompletionHandler:))) {
            previous.userNotificationCenter?(center, willPresent: notification, withCompletionHandler: completionHandler)
            return
        }
        completionHandler([.banner, .list, .sound])
    }
}

/// Main actor: the in-app message delegate, the default presenter and the content card stream.
@MainActor
final class HeraldUnityBridge: InAppMessageDelegate {
    static let shared = HeraldUnityBridge()
    private var shouldDisplay: HeraldUnityShouldDisplayCallback?
    private var cardsTask: Task<Void, Never>?

    func start(onCards: @escaping HeraldUnityCardsCallback, shouldDisplay: @escaping HeraldUnityShouldDisplayCallback) {
        self.shouldDisplay = shouldDisplay
        Herald.shared.inAppMessageDelegate = self
        Herald.useDefaultInAppUI()
        cardsTask?.cancel()
        cardsTask = Task { @MainActor in
            for await cards in Herald.shared.contentCards.updates {
                encode(cards.map(CardJSON.init)).withCString { onCards($0) }
            }
        }
    }

    func shouldDisplay(_ message: InAppMessage) -> InAppMessageDisplayChoice {
        guard let shouldDisplay else { return .display }
        switch encode(MessageJSON(message)).withCString({ shouldDisplay($0) }) {
        case 1: return .later
        case 2: return .discard
        default: return .display
        }
    }
}

private func encode<T: Encodable>(_ value: T) -> String {
    guard let data = try? JSONEncoder().encode(value) else { return "null" }
    return String(decoding: data, as: UTF8.self)
}

/// The JSON C#'s Banner.FromJson reads. Times are epoch milliseconds.
private struct BannerJSON: Encodable {
    let id, placement: String
    let title, body, imageUrl, cta, url, decisionId: String?
    let expiresAt: Double?

    init(_ b: Banner) {
        id = b.id
        placement = b.placement
        title = b.title
        body = b.body
        imageUrl = b.imageUrl?.absoluteString
        cta = b.cta
        url = b.url?.absoluteString
        decisionId = b.decisionId
        expiresAt = b.expiresAt.map { ($0.timeIntervalSince1970 * 1000).rounded() }
    }
}

/// The JSON C#'s ContentCard.FromJson reads. Times are epoch milliseconds.
private struct CardJSON: Encodable {
    let id: String
    let type: String
    let title, body, cta, imageUrl, url, videoUrl, videoPosterUrl, decisionId: String?
    let extras: [String: HeraldValue]
    let pinned, dismissible, viewed, clicked, dismissed, videoAutoplay: Bool
    let credit: CreditJSON?
    let categories: [String]
    let createdAt: Double
    let expiresAt: Double?

    init(_ c: ContentCard) {
        id = c.id
        type = c.type.rawValue
        title = c.title
        body = c.body
        cta = c.cta
        imageUrl = c.imageUrl?.absoluteString
        url = c.url?.absoluteString
        videoUrl = c.videoUrl?.absoluteString
        videoPosterUrl = c.videoPosterUrl?.absoluteString
        videoAutoplay = c.videoAutoplay
        credit = c.credit.map { CreditJSON(name: $0.name, profileUrl: $0.profileUrl?.absoluteString, sourceUrl: $0.sourceUrl?.absoluteString) }
        decisionId = c.decisionId
        extras = c.extras
        pinned = c.pinned
        dismissible = c.dismissible
        viewed = c.viewed
        clicked = c.clicked
        dismissed = c.dismissed
        categories = c.categories
        createdAt = (c.createdAt.timeIntervalSince1970 * 1000).rounded()
        expiresAt = c.expiresAt.map { ($0.timeIntervalSince1970 * 1000).rounded() }
    }
}

private struct CreditJSON: Encodable {
    let name: String
    let profileUrl, sourceUrl: String?
}

/// The JSON C#'s InAppMessage.FromJson reads.
private struct MessageJSON: Encodable {
    let id: String
    let type: String
    let priority: Int
    let header, body, imageUrl, decisionId: String?

    init(_ m: InAppMessage) {
        id = m.id
        type = m.type.rawValue
        priority = m.priority
        header = m.content.header
        body = m.content.body
        imageUrl = m.content.imageUrl?.absoluteString
        decisionId = m.decisionId
    }
}
