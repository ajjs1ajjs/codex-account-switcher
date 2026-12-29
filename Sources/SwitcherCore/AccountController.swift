import Foundation

private enum UsageRefreshResult: Sendable {
    case success(UUID, WeeklyUsage)
    case failure(UUID, String)
}

@MainActor
open class AccountController {
    public var onChange: (@MainActor () -> Void)?
    public private(set) var accounts: [AccountProfile] = [] { didSet { notifyChange() } }
    public private(set) var activeAccountID: UUID? { didSet { notifyChange() } }
    public private(set) var usageStates: [UUID: UsageViewState] = [:] { didSet { notifyChange() } }
    public private(set) var subscriptionSnapshots: [UUID: SubscriptionSnapshot] = [:] { didSet { notifyChange() } }
    public private(set) var settings: AppSettings = .default { didSet { notifyChange() } }
    public private(set) var isMutating = false { didSet { notifyChange() } }
    public private(set) var isAddingAccount = false { didSet { notifyChange() } }
    public private(set) var isRefreshingUsage = false { didSet { notifyChange() } }
    public private(set) var lastUsageRefreshAt: Date? { didSet { notifyChange() } }
    public var visibleError: OperationError? { didSet { notifyChange() } }
    public private(set) var activeIdentityConfirmed = true { didSet { notifyChange() } }

    private let store: AccountStore
    private let codex: any AccountClient
    private let switchService: any SwitchServicing
    private var hasStarted = false
    private var usageRefreshTask: Task<Void, Never>?
    private var nextUsageRefreshTask: Task<Void, Never>?
    private var addAccountTask: Task<Void, Never>?
    private var backgroundUsageRefreshInterval: Duration = .seconds(300)
    private var isBackgroundUsageRefreshEnabled = false
    private var batchDepth = 0
    private var pendingChange = false

    public init(
        store: AccountStore,
        codex: any AccountClient,
        switchService: any SwitchServicing
    ) {
        self.store = store
        self.codex = codex
        self.switchService = switchService
    }

    private func notifyChange() {
        if batchDepth > 0 {
            pendingChange = true
        } else {
            onChange?()
        }
    }

    private func batch(_ work: () -> Void) {
        batchDepth += 1
        defer {
            batchDepth -= 1
            if batchDepth == 0, pendingChange {
                pendingChange = false
                onChange?()
            }
        }
        work()
    }

    public func text(_ key: String) -> String {
        L10n.string(key, language: settings.language)
    }

    public func format(_ key: String, _ argument: String) -> String {
        String(format: text(key), argument)
    }

    public var activeRemainingPercent: Int? {
        guard let activeAccountID else { return nil }
        guard let usage = usageStates[activeAccountID]?.displayedUsage else { return nil }
        return settings.statusBarUsageWindow == .fiveHour
            ? (usage.fiveHourRemainingPercent ?? usage.remainingPercent)
            : usage.remainingPercent
    }

    public func start() async {
        guard !hasStarted else { return }
        hasStarted = true
        isMutating = true
        defer { isMutating = false }
        do {
            let loadedSettings = try await store.loadSettings()
            let loadedRegistry = try await store.loadRegistry()
            batch {
                settings = loadedSettings
                apply(loadedRegistry)
            }
            try await syncActiveIdentity()
            await refreshSubscriptionSnapshots()
            do {
                let cache = try await store.loadUsageCache()
                apply(cache)
            } catch {
                showError(error)
            }
        } catch {
            showError(error)
        }
    }

    public func refreshWeeklyUsage() {
        if isBackgroundUsageRefreshEnabled {
            scheduleNextWeeklyUsageRefresh()
        }
        guard !isMutating, usageRefreshTask == nil else { return }
        isRefreshingUsage = true
        usageRefreshTask = Task { [weak self] in
            guard let self else { return }
            await self.performWeeklyUsageRefresh()
            self.batch {
                self.usageRefreshTask = nil
                self.isRefreshingUsage = false
            }
        }
    }

    public func waitForWeeklyUsageRefresh() async {
        await usageRefreshTask?.value
    }

    private func refreshSubscriptionSnapshots() async {
        var snapshots: [UUID: SubscriptionSnapshot] = [:]
        for account in accounts {
            if let snapshot = await store.readSubscriptionSnapshot(
                profile: account, isActive: account.id == activeAccountID
            ) {
                snapshots[account.id] = snapshot
            }
        }
        if subscriptionSnapshots != snapshots {
            subscriptionSnapshots = snapshots
        }
    }

    public func startBackgroundUsageRefresh(every interval: Duration = .seconds(300)) async {
        backgroundUsageRefreshInterval = interval
        isBackgroundUsageRefreshEnabled = true
        await start()
        refreshWeeklyUsage()
    }

    public func stopBackgroundUsageRefresh() {
        isBackgroundUsageRefreshEnabled = false
        nextUsageRefreshTask?.cancel()
        nextUsageRefreshTask = nil
    }

    private func scheduleNextWeeklyUsageRefresh() {
        nextUsageRefreshTask?.cancel()
        let interval = backgroundUsageRefreshInterval
        nextUsageRefreshTask = Task { [weak self] in
            do {
                try await Task.sleep(for: interval)
            } catch {
                return
            }
            guard !Task.isCancelled, let self else { return }
            self.nextUsageRefreshTask = nil
            self.refreshWeeklyUsage()
        }
    }

    private func performWeeklyUsageRefresh() async {
        guard !Task.isCancelled else { return }
        do {
            try await syncActiveIdentity()
        } catch {
            showError(error)
            return
        }
        guard !Task.isCancelled else { return }
        await refreshSubscriptionSnapshots()
        let results = await withTaskGroup(of: UsageRefreshResult.self, returning: [UsageRefreshResult].self) { group in
            for account in accounts {
                group.addTask { [store, codex] in
                    do {
                        let home = await store.profileHome(id: account.id)
                        try Task.checkCancellation()
                        return .success(account.id, try await codex.readWeeklyUsage(profileHome: home))
                    } catch {
                        return .failure(account.id, error.localizedDescription)
                    }
                }
            }
            var collected: [UsageRefreshResult] = []
            for await result in group {
                collected.append(result)
            }
            return collected
        }
        guard !Task.isCancelled else { return }

        var cacheErrors: [any Error] = []
        var updatedStates = usageStates
        var anySucceeded = false
        for result in results {
            switch result {
            case let .success(id, usage):
                guard accounts.contains(where: { $0.id == id }) else { continue }
                updatedStates[id] = .loaded(usage)
                anySucceeded = true
                do {
                    try await store.cacheWeeklyUsage(usage, profileID: id)
                } catch {
                    cacheErrors.append(error)
                }
            case let .failure(id, message):
                guard accounts.contains(where: { $0.id == id }) else { continue }
                if let cached = updatedStates[id]?.displayedUsage {
                    updatedStates[id] = .stale(cached, message)
                } else {
                    updatedStates[id] = .unavailable(message)
                }
            }
        }
        batch {
            usageStates = updatedStates
            if anySucceeded {
                lastUsageRefreshAt = Date()
            }
            if let firstError = cacheErrors.first {
                showError(firstError)
            }
        }
    }

    public func switchAccount(to id: UUID) async {
        guard !isMutating, !isAddingAccount else { return }
        isMutating = true
        await cancelUsageRefresh()
        defer { isMutating = false; refreshWeeklyUsage() }
        do {
            try await syncActiveIdentity()
            guard id != activeAccountID else { return }
            try await switchService.switchAccount(to: id)
            let registry = try await store.loadRegistry()
            batch {
                apply(registry)
                activeIdentityConfirmed = true
            }
            await refreshSubscriptionSnapshots()
        } catch let error as OperationError {
            if error.stage == .reopenDesktop {
                do {
                    let registry = try await store.loadRegistry()
                    batch {
                        apply(registry)
                        activeIdentityConfirmed = true
                        visibleError = OperationError(
                            stage: .reopenDesktop,
                            titleKey: "switched_reopen_title",
                            messageKey: "switched_reopen_message",
                            message: text("switched_reopen_message"),
                            underlyingDescription: error.underlyingDescription
                        )
                    }
                } catch {
                    showError(error)
                }
            } else {
                batch {
                    if error.stage == .saveCurrentCredential { activeIdentityConfirmed = false }
                    visibleError = error
                }
            }
        } catch {
            showError(error)
        }
    }

    public func addAccount() {
        guard !isMutating, !isAddingAccount else { return }
        batch {
            visibleError = nil
            isAddingAccount = true
        }
        addAccountTask = Task { [weak self] in
            guard let self else { return }
            let added = await self.performAddAccount()
            self.batch {
                self.isAddingAccount = false
                self.addAccountTask = nil
            }
            if added {
                self.refreshWeeklyUsage()
            }
        }
    }

    public func reloginAccount(id: UUID) {
        guard !isMutating, !isAddingAccount else { return }
        guard let target = accounts.first(where: { $0.id == id }) else { return }
        batch {
            visibleError = nil
            isAddingAccount = true
        }
        addAccountTask = Task { [weak self] in
            guard let self else { return }
            let refreshed = await self.performReloginAccount(target)
            self.batch {
                self.isAddingAccount = false
                self.addAccountTask = nil
            }
            if refreshed {
                self.refreshWeeklyUsage()
            }
        }
    }

    public func cancelAddingAccount() {
        addAccountTask?.cancel()
    }

    private func performAddAccount() async -> Bool {
        let id = UUID()
        do {
            let home = try await store.createProfileDirectory(id: id)
            try Task.checkCancellation()
            let identity = try await codex.login(profileHome: home)
            try Task.checkCancellation()
            let profile = AccountProfile(
                id: id,
                displayName: identity.suggestedDisplayName,
                email: identity.email,
                accountID: identity.accountID,
                createdAt: Date(),
                lastUsedAt: nil
            )
            try await store.addProfile(profile)
            apply(try await store.loadRegistry())
            await refreshSubscriptionSnapshots()
            return true
        } catch {
            let loginError = error
            do {
                try await store.discardUnregisteredProfile(id: id)
            } catch {
                showError(NSError(domain: "CodexAccountSwitcher.Login", code: 1, userInfo: [
                    NSLocalizedDescriptionKey: "\(loginError.localizedDescription) Removing the incomplete profile also failed: \(error.localizedDescription)",
                ]))
                return false
            }
            if !(loginError is CancellationError) { showError(loginError) }
            return false
        }
    }

    private func performReloginAccount(_ target: AccountProfile) async -> Bool {
        let tempID = UUID()
        do {
            let tempHome = try await store.createProfileDirectory(id: tempID)
            try Task.checkCancellation()
            let identity = try await codex.login(profileHome: tempHome)
            try Task.checkCancellation()
            guard identity.matches(target) else {
                try? await store.discardUnregisteredProfile(id: tempID)
                visibleError = OperationError(
                    stage: nil,
                    titleKey: "operation_failed",
                    messageKey: "relogin_mismatch",
                    message: text("relogin_mismatch"),
                    underlyingDescription: nil
                )
                return false
            }
            try await store.replaceProfileCredential(id: target.id, from: tempHome)
            try? await store.discardUnregisteredProfile(id: tempID)
            await refreshSubscriptionSnapshots()
            return true
        } catch {
            try? await store.discardUnregisteredProfile(id: tempID)
            if !(error is CancellationError) { showError(error) }
            return false
        }
    }

    public func registerCurrentAccount() async {
        guard !isMutating, !isAddingAccount else { return }
        isMutating = true
        await cancelUsageRefresh()
        defer { isMutating = false; refreshWeeklyUsage() }
        do {
            guard await store.activeCredentialExists() else { throw AccountStoreError.activeCredentialMissing }
            try await syncActiveIdentity()
            await refreshSubscriptionSnapshots()
            visibleError = nil
        } catch { showError(error) }
    }

    public func removeAccount(id: UUID) async {
        guard !isMutating, !isAddingAccount else { return }
        isMutating = true
        await cancelUsageRefresh()
        defer { isMutating = false; refreshWeeklyUsage() }
        do {
            try await syncActiveIdentity()
            try await store.removeAccount(id: id)
            let registry = try await store.loadRegistry()
            batch {
                apply(registry)
                usageStates[id] = nil
            }
        } catch {
            showError(error)
        }
    }

    public func setAccountLabel(id: UUID, label: String?) async {
        guard !isMutating, !isAddingAccount else { return }
        do {
            let updated = try await store.updateProfileLabel(id: id, label: label)
            apply(updated)
        } catch {
            showError(error)
        }
    }

    public func setLanguage(_ language: AppLanguage) async {
        settings.language = language
        do {
            try await store.saveSettings(settings)
        } catch {
            showError(error)
        }
    }

    public func setShowsMenuBarPercentage(_ enabled: Bool) async {
        settings.showsMenuBarPercentage = enabled
        do {
            try await store.saveSettings(settings)
        } catch {
            showError(error)
        }
    }

    public func setShowsFiveHourUsage(_ enabled: Bool) async {
        settings.showsFiveHourUsage = enabled
        do {
            try await store.saveSettings(settings)
        } catch {
            showError(error)
        }
    }

    public func setStatusBarUsageWindow(_ window: StatusBarUsageWindow) async {
        settings.statusBarUsageWindow = window
        do {
            try await store.saveSettings(settings)
        } catch {
            showError(error)
        }
    }

    public func dismissError() {
        visibleError = nil
    }

    private func cancelUsageRefresh() async {
        usageRefreshTask?.cancel()
        await usageRefreshTask?.value
    }

    private func apply(_ registry: AccountRegistry) {
        batch {
            accounts = registry.accounts
            activeAccountID = registry.activeAccountID
            let validIDs = Set(registry.accounts.map(\.id))
            let filteredUsage = usageStates.filter { validIDs.contains($0.key) }
            if filteredUsage != usageStates { usageStates = filteredUsage }
            let filteredSubs = subscriptionSnapshots.filter { validIDs.contains($0.key) }
            if filteredSubs != subscriptionSnapshots { subscriptionSnapshots = filteredSubs }
        }
    }

    private func apply(_ cache: UsageCache) {
        let validAccountIDs = Set(accounts.map(\.id))
        var nextStates = usageStates
        for entry in cache.entries where validAccountIDs.contains(entry.profileID) {
            nextStates[entry.profileID] = .loaded(entry.usage)
        }
        if nextStates != usageStates {
            usageStates = nextStates
        }
    }

    private func syncActiveIdentity() async throws {
        do {
            let registry = try await store.syncActiveCredential()
            batch {
                apply(registry)
                activeIdentityConfirmed = activeAccountID != nil || accounts.isEmpty
            }
        } catch {
            batch {
                activeAccountID = nil
                activeIdentityConfirmed = false
            }
            throw error
        }
    }

    private func showError(_ error: any Error) {
        visibleError = OperationError(
            stage: nil,
            titleKey: "operation_failed",
            messageKey: nil,
            message: error.localizedDescription,
            underlyingDescription: String(describing: error)
        )
    }
}
