// swift-tools-version: 6.0
// Compiles Plugins/iOS/HeraldUnityBridge.swift against the herald-ios package in this repo, in Swift 5 language mode
// as Unity's Xcode project does. Run:
//   xcodebuild -scheme HeraldUnityBridgeCheck -destination 'generic/platform=iOS Simulator' build
import PackageDescription

let package = Package(
    name: "HeraldUnityBridgeCheck",
    platforms: [.iOS(.v16)],
    products: [.library(name: "HeraldUnityBridge", targets: ["HeraldUnityBridge"])],
    dependencies: [.package(path: "../../../ios")],
    targets: [
        .target(
            name: "HeraldUnityBridge",
            dependencies: [
                .product(name: "HeraldSDK", package: "ios"),
                .product(name: "HeraldUI", package: "ios"),
            ],
            sources: ["HeraldUnityBridge.swift"],
            swiftSettings: [.swiftLanguageMode(.v5)]
        ),
    ]
)
