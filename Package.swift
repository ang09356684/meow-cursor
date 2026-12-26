// swift-tools-version:5.9
import PackageDescription

let package = Package(
    name: "CatCursor",
    platforms: [.macOS(.v14)],
    targets: [
        .executableTarget(name: "CatCursor", path: "Sources/CatCursor")
    ]
)
