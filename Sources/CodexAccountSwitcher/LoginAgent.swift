import Foundation

/// Launch at login through a LaunchAgent. `SMAppService` ties the registration to the code
/// signature; an ad-hoc signed app gets a new one with every release, and macOS then refuses it.
struct LoginAgent: Sendable {
    typealias Launchctl = @Sendable (_ arguments: [String]) -> String

    static let label = "com.ajjs1ajjs.codex-switch.login"

    private let file: URL
    private let appPath: String
    private let uid: uid_t
    private let launchctl: Launchctl

    init(folder: URL, appPath: String, uid: uid_t = getuid(), launchctl: @escaping Launchctl = LoginAgent.system) {
        file = folder.appending(path: "\(Self.label).plist")
        self.appPath = appPath
        self.uid = uid
        self.launchctl = launchctl
    }

    static var current: LoginAgent {
        LoginAgent(folder: FileManager.default.homeDirectoryForCurrentUser.appending(path: "Library/LaunchAgents"),
                   appPath: Bundle.main.bundlePath)
    }

    /// The file exists, opens this very copy and is not disabled in launchd.
    var isEnabled: Bool {
        guard let data = try? Data(contentsOf: file),
              let plist = try? PropertyListSerialization.propertyList(from: data, format: nil) as? [String: Any],
              (plist["ProgramArguments"] as? [String])?.contains(appPath) == true
        else { return false }
        return !launchctl(["print-disabled", "gui/\(uid)"]).split(separator: "\n").contains {
            $0.contains("\"\(Self.label)\"") && ($0.hasSuffix("=> disabled") || $0.hasSuffix("=> true"))
        }
    }

    /// Takes effect at the next login: launchd reads the file itself.
    func setEnabled(_ on: Bool) throws {
        let manager = FileManager.default
        guard on else {
            if manager.fileExists(atPath: file.path) { try manager.removeItem(at: file) }
            return
        }
        let plist: [String: Any] = [
            "Label": Self.label,
            "ProgramArguments": ["/usr/bin/open", "-g", appPath],
            "RunAtLoad": true,
            "AssociatedBundleIdentifiers": ["com.ajjs1ajjs.codex-switch"],
        ]
        try manager.createDirectory(at: file.deletingLastPathComponent(), withIntermediateDirectories: true)
        try PropertyListSerialization.data(fromPropertyList: plist, format: .xml, options: 0)
            .write(to: file, options: .atomic)
        // It may have been switched off with `launchctl disable`; the file alone would not help.
        _ = launchctl(["enable", "gui/\(uid)/\(Self.label)"])
    }

    static let system: Launchctl = { arguments in
        let process = Process()
        let pipe = Pipe()
        process.executableURL = URL(fileURLWithPath: "/bin/launchctl")
        process.arguments = arguments
        process.standardOutput = pipe
        process.standardError = pipe
        do { try process.run() } catch { return "" }
        let data = pipe.fileHandleForReading.readDataToEndOfFile()
        process.waitUntilExit()
        return String(decoding: data, as: UTF8.self)
    }
}
