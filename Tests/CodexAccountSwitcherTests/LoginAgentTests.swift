import Foundation
import Testing
@testable import CodexAccountSwitcher

private final class Launchctl: @unchecked Sendable {
    var calls: [[String]] = []
    var disabled = ""
}

private func temporaryFolder() -> URL {
    FileManager.default.temporaryDirectory.appending(path: "codex-agent-\(UUID().uuidString)/LaunchAgents")
}

private func agent(_ folder: URL, _ launchctl: Launchctl, app: String = "/Applications/Codex Switch.app") -> LoginAgent {
    LoginAgent(folder: folder, appPath: app, uid: 501) { arguments in
        launchctl.calls.append(arguments)
        return arguments.first == "print-disabled" ? launchctl.disabled : ""
    }
}

struct LoginAgentTests {
    @Test func opensTheAppAtLoginAndCanBeRemoved() throws {
        let folder = temporaryFolder()
        let launchctl = Launchctl()
        let login = agent(folder, launchctl)
        #expect(!login.isEnabled)
        try login.setEnabled(true)
        #expect(login.isEnabled)
        #expect(launchctl.calls.contains(["enable", "gui/501/com.ajjs1ajjs.codex-switch.login"]))

        let file = folder.appending(path: "com.ajjs1ajjs.codex-switch.login.plist")
        let plist = try #require(try PropertyListSerialization.propertyList(
            from: Data(contentsOf: file), format: nil) as? [String: Any])
        #expect(plist["ProgramArguments"] as? [String] == ["/usr/bin/open", "-g", "/Applications/Codex Switch.app"])
        #expect(plist["RunAtLoad"] as? Bool == true)

        try login.setEnabled(false)
        #expect(!FileManager.default.fileExists(atPath: file.path))
        #expect(throws: Never.self) { try login.setEnabled(false) }
    }

    @Test func isOffWhenDisabledOrPointingElsewhere() throws {
        let folder = temporaryFolder()
        let launchctl = Launchctl()
        try agent(folder, launchctl).setEnabled(true)
        #expect(!agent(folder, launchctl, app: "/Applications/Other.app").isEnabled)
        launchctl.disabled = "\t\"com.ajjs1ajjs.codex-switch.login\" => disabled"
        #expect(!agent(folder, launchctl).isEnabled)
    }
}
