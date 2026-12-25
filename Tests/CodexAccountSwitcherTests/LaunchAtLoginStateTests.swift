@testable import SwitcherCore
import ServiceManagement
import Testing
@testable import CodexAccountSwitcher

struct LaunchAtLoginStateTests {
    @Test func agentWinsOverTheOldRegistration() {
        #expect(LaunchAtLoginState(status: .notFound, agentEnabled: true) == .enabled)
        #expect(LaunchAtLoginState(status: .requiresApproval, agentEnabled: true) == .enabled)
    }

    @Test func mapsEveryServiceManagementStatusWithoutAgent() {
        #expect(LaunchAtLoginState(status: .notRegistered, agentEnabled: false) == .disabled)
        #expect(LaunchAtLoginState(status: .enabled, agentEnabled: false) == .enabled)
        #expect(LaunchAtLoginState(status: .requiresApproval, agentEnabled: false) == .requiresApproval)
        #expect(LaunchAtLoginState(status: .notFound, agentEnabled: false) == .disabled)
    }
}
