import SwitcherCore
import Combine
import Foundation
import ServiceManagement
import AppKit

enum LaunchAtLoginState: Equatable {
    case disabled
    case enabled
    case requiresApproval

    /// `status` only describes a registration made by earlier versions. `.notFound` is normal after
    /// an update of an ad-hoc signed app, so it just means "off".
    init(status: SMAppService.Status, agentEnabled: Bool) {
        if agentEnabled {
            self = .enabled
            return
        }
        switch status {
        case .enabled:
            self = .enabled
        case .requiresApproval:
            self = .requiresApproval
        default:
            self = .disabled
        }
    }

    var isOn: Bool {
        self == .enabled || self == .requiresApproval
    }
}

@MainActor
final class AppModel: AccountController, @MainActor ObservableObject {
    let objectWillChange = ObservableObjectPublisher()
    @Published private(set) var launchAtLoginState: LaunchAtLoginState = .disabled

    override init(store: AccountStore, codex: any AccountClient, switchService: any SwitchServicing) {
        super.init(store: store, codex: codex, switchService: switchService)
        onChange = { [weak self] in self?.objectWillChange.send() }
        refreshLaunchAtLoginStatus()
    }

    static func live() -> AppModel {
        let store = AccountStore()
        let codex = CodexClient()
        return AppModel(store: store, codex: codex,
                        switchService: SwitchService(desktop: DesktopController(), store: store, codex: CredentialIdentity()))
    }

    var launchesAtLogin: Bool { launchAtLoginState.isOn }
    var launchAtLoginRequiresApproval: Bool { launchAtLoginState == .requiresApproval }

    // `launchctl` is a separate process and waiting for it spins the run loop, so keep it off the main thread.
    func refreshLaunchAtLoginStatus() {
        let agent = LoginAgent.current
        Task {
            let enabled = await Task.detached { agent.isEnabled }.value
            launchAtLoginState = LaunchAtLoginState(status: SMAppService.mainApp.status, agentEnabled: enabled)
        }
    }

    func setLaunchAtLogin(_ enabled: Bool) {
        let agent = LoginAgent.current
        Task {
            do {
                // Drop the registration of earlier versions, so that the app does not start twice.
                let status = SMAppService.mainApp.status
                if status == .enabled || status == .requiresApproval {
                    try await SMAppService.mainApp.unregister()
                }
                try await Task.detached { try agent.setEnabled(enabled) }.value
            } catch {
                visibleError = OperationError(stage: nil, titleKey: "operation_failed", messageKey: nil,
                                              message: error.localizedDescription, underlyingDescription: nil)
            }
            refreshLaunchAtLoginStatus()
        }
    }

    func openLoginItemsSettings() { SMAppService.openSystemSettingsLoginItems() }

    func revealResetExpiryLog() {
        if FileManager.default.fileExists(atPath: resetExpiryLogURL.path) {
            NSWorkspace.shared.activateFileViewerSelecting([resetExpiryLogURL])
        } else {
            NSWorkspace.shared.activateFileViewerSelecting([resetExpiryLogURL.deletingLastPathComponent()])
        }
    }
}
