// swift-tools-version: 6.0
import PackageDescription

let package = Package(
    name: "PadDeck",
    platforms: [.macOS("26.0")],
    targets: [
        .target(name: "PadCore"),
        .executableTarget(name: "PadDeck", dependencies: ["PadCore"]),
        .executableTarget(name: "CoreCheck", dependencies: ["PadCore"]),
    ],
    swiftLanguageModes: [.v5]
)
