using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CodexAccountSwitcher;
using CodexAccountSwitcher.Core;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var output = Path.GetFullPath(args.FirstOrDefault() ?? Path.Combine("windows", "artifacts", "ui"));
        try {
            using var releases = System.Text.Json.JsonDocument.Parse("""
                [
                  {"tag_name":"macos-v99.0.0","draft":false,"assets":[{"name":"Codex-Account-Switcher-windows-x64.exe"}]},
                  {"tag_name":"windows-v99.0.0","draft":false,"assets":[{"name":"Codex-Account-Switcher-windows-x64.exe"}]},
                  {"tag_name":"v9.0.0","draft":true,"assets":[{"name":"Codex-Account-Switcher-windows-x64.exe"}]},
                  {"tag_name":"v8.0.0","draft":false,"prerelease":true,"assets":[{"name":"Codex-Account-Switcher-windows-x64.exe"}]},
                  {"tag_name":"v7.0.0","draft":false,"assets":[]},
                  {"tag_name":"v06.0.0","draft":false,"assets":[{"name":"Codex-Account-Switcher-windows-x64.exe"}]},
                  {"tag_name":"v0.1.9","draft":false,"assets":[{"name":"Codex-Account-Switcher-windows-x64.exe"}]},
                  {"tag_name":"v0.1.12","draft":false,"assets":[{"name":"Codex-Account-Switcher-windows-x64.exe"}]}
                ]
                """);
            Assert(NativeSettings.LatestWindowsVersion(releases.RootElement) == new Version(0, 1, 12),
                "Updates must select stable unified releases with a Windows EXE, ordered by version.");
            using var macOnly = System.Text.Json.JsonDocument.Parse("""
                [{"tag_name":"v99.0.0","draft":false,"assets":[{"name":"Codex-Account-Switcher-macos-arm64.dmg"}]}]
                """);
            Assert(NativeSettings.LatestWindowsVersion(macOnly.RootElement) == null, "A release without a Windows EXE must never prompt a Windows update.");
            using var fullRelease = System.Text.Json.JsonDocument.Parse("""
                [{
                  "tag_name":"v0.1.99",
                  "draft":false,
                  "html_url":"https://github.com/ajjs1ajjs/codex-account-switcher/releases/tag/v0.1.99",
                  "assets":[
                    {"name":"Codex-Account-Switcher-windows-x64.exe","browser_download_url":"https://github.com/ajjs1ajjs/codex-account-switcher/releases/download/v0.1.99/Codex-Account-Switcher-windows-x64.exe","digest":"sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef"},
                    {"name":"Codex-Account-Switcher-windows-x64.exe.sha256","browser_download_url":"https://github.com/ajjs1ajjs/codex-account-switcher/releases/download/v0.1.99/Codex-Account-Switcher-windows-x64.exe.sha256"}
                  ]
                }]
                """);
            var releaseInfo = NativeSettings.LatestWindowsRelease(fullRelease.RootElement)!;
            Assert(releaseInfo.Version == new Version(0, 1, 99)
                && releaseInfo.DownloadUri?.ToString().EndsWith("Codex-Account-Switcher-windows-x64.exe") == true
                && releaseInfo.ChecksumUri?.ToString().EndsWith(".exe.sha256") == true
                && releaseInfo.DigestSha256 == "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
                "Release parsing must retain HTTPS asset, checksum URL, and SHA-256 digest.");

            using var malformedRelease = System.Text.Json.JsonDocument.Parse("""
                [
                  {"tag_name":"v0.2.0","draft":false,"assets":[{"name":"Codex-Account-Switcher-windows-x64.exe","browser_download_url":"http://insecure.example/app.exe","digest":null}]},
                  {"tag_name":"v0.1.5","draft":false,"assets":[{"name":"Codex-Account-Switcher-windows-x64.exe","browser_download_url":"https://github.com/ajjs1ajjs/codex-account-switcher/releases/download/v0.1.5/Codex-Account-Switcher-windows-x64.exe","digest":"sha256:bad"}]}
                ]
                """);
            var insecureSkipped = NativeSettings.LatestWindowsRelease(malformedRelease.RootElement)!;
            Assert(insecureSkipped.Version == new Version(0, 2, 0) && insecureSkipped.DownloadUri == null && insecureSkipped.DigestSha256 == null,
                "Release parsing must drop non-HTTPS download URLs and null digests safely.");
            using var nonArray = System.Text.Json.JsonDocument.Parse("{}");
            Assert(NativeSettings.LatestWindowsRelease(nonArray.RootElement) == null,
                "Non-array GitHub release responses must return null cleanly.");
            var sampleHash = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
            Assert(NativeSettings.ParseSha256($"{sampleHash}  Codex-Account-Switcher-windows-x64.exe\n", "Codex-Account-Switcher-windows-x64.exe") == sampleHash,
                "ParseSha256 must accept matching filename.");
            Assert(NativeSettings.ParseSha256($"{sampleHash} *Codex-Account-Switcher-windows-x64.exe", "Codex-Account-Switcher-windows-x64.exe") == sampleHash,
                "ParseSha256 must accept binary '*' prefix with matching filename.");
            Assert(NativeSettings.ParseSha256(sampleHash, "Codex-Account-Switcher-windows-x64.exe") == sampleHash,
                "ParseSha256 must accept bare SHA-256 digest.");
            Assert(NativeSettings.ParseSha256($"{sampleHash}  other.exe", "Codex-Account-Switcher-windows-x64.exe") == null,
                "ParseSha256 must reject checksum files for another filename.");
            var tempUpdateDir = Path.Combine(Path.GetTempPath(), "codex-update-check-" + Guid.NewGuid());
            Directory.CreateDirectory(tempUpdateDir);
            try {
                var current = Path.Combine(tempUpdateDir, "app.exe");
                var staged = Path.Combine(tempUpdateDir, "app.exe.new");
                File.WriteAllText(current, "old-bin");
                File.WriteAllText(staged, "new-bin");
                var newHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(staged))).ToLowerInvariant();
                Assert(NativeSettings.VerifyFileSha256(staged, newHash) && !NativeSettings.VerifyFileSha256(staged, new string('0', 64)),
                    "SHA-256 verification must pass exact hash and reject mismatches.");
                NativeSettings.ReplaceExecutable(current, staged);
                Assert(File.ReadAllText(current) == "new-bin" && File.ReadAllText(current + ".old") == "old-bin" && !File.Exists(staged),
                    "ReplaceExecutable must swap new binary into place and preserve .old backup.");
                NativeSettings.RestoreExecutable(current);
                Assert(File.ReadAllText(current) == "old-bin", "RestoreExecutable must roll back to .old binary.");
                File.WriteAllText(current + ".old", "leftover");
                NativeSettings.CleanupReplacedExecutable(current);
                Assert(!File.Exists(current + ".old"), "CleanupReplacedExecutable must remove leftover .old file.");
                Assert(NativeSettings.IsAllowedUpdateUri(new Uri("https://github.com/ajjs1ajjs/codex-account-switcher/releases/download/v0.1.32/app.exe")),
                    "GitHub HTTPS download URLs must be allowed.");
                Assert(!NativeSettings.IsAllowedUpdateUri(new Uri("https://untrusted.example/app.exe")),
                    "Untrusted download hosts must be rejected.");
                Assert(NativeSettings.IsLaunchCommandCurrent($"\"{current}\" --background", current)
                    && !NativeSettings.IsLaunchCommandCurrent("\"C:\\moved\\app.exe\" --background", current),
                    "LaunchAtLogin must verify that the registry entry matches the current executable path.");
                var runtimeRoot = Path.Combine(tempUpdateDir, "runtime-root");
                Directory.CreateDirectory(Path.Combine(runtimeRoot, "OLDHASH"));
                Directory.CreateDirectory(Path.Combine(runtimeRoot, "CURRENTHASH"));
                HostRuntime.CleanupOldRuntimes(runtimeRoot, "CURRENTHASH");
                Assert(!Directory.Exists(Path.Combine(runtimeRoot, "OLDHASH")) && Directory.Exists(Path.Combine(runtimeRoot, "CURRENTHASH")),
                    "HostRuntime.CleanupOldRuntimes must remove stale extracted runtimes and preserve the active one.");
            } finally {
                if (Directory.Exists(tempUpdateDir)) Directory.Delete(tempUpdateDir, true);
            }
            Directory.CreateDirectory(output);
            var app = new App(false); app.InitializeComponent();
            var client = new FixtureClient();
            var native = new NativeSettings();
            var window = new MainWindow(client, native);
            Assert(window.Icon != null, "The taskbar and title bar must use the packaged application logo.");
            using (var stream = Application.GetResourceStream(App.IconUri).Stream)
            using (var trayIcon = new System.Drawing.Icon(stream, 16, 16))
            using (var pixels = trayIcon.ToBitmap())
                Assert(pixels.Width == 16 && pixels.Height == 16, "The original logo must contain a usable native tray size.");
            foreach (var variant in new[] { "light", "dark" }) {
                foreach (var size in new[] { 16, 20, 24, 32, 40, 48, 64 }) {
                    var uri = new Uri($"pack://application:,,,/Codex-Account-Switcher-windows-x64;component/tray-{variant}.ico");
                    using var stream = Application.GetResourceStream(uri).Stream;
                    using var trayIcon = new System.Drawing.Icon(stream, size, size);
                    using var pixels = trayIcon.ToBitmap();
                    Assert(pixels.Width == size && pixels.Height == size, $"Tray {variant} must include {size}px (loaded {pixels.Width} x {pixels.Height}).");
                    Assert(pixels.GetPixel(0, 0).A == 0 && pixels.GetPixel(size - 1, size - 1).A == 0,
                        "Tray logos must have transparent corners, with no application tile.");
                    var top = size; var bottom = -1;
                    for (var y = 0; y < size; y++) for (var x = 0; x < size; x++) {
                        var pixel = pixels.GetPixel(x, y);
                        if (pixel.A < 128) continue;
                        top = Math.Min(top, y); bottom = Math.Max(bottom, y);
                        Assert(pixel.R == (variant == "light" ? 0 : 255), "Tray foreground must match the taskbar theme.");
                    }
                    Assert(bottom - top + 1 >= size * 0.95, "The visible logo must fill the tray canvas without the old app-icon inset.");
                }
            }
            Render(window, Path.Combine(output, "accounts-zh.png"));
            Assert(All<TextBlock>(window).Any(text => text.Text.Contains("月")),
                "Reset dates must use the selected app language culture (zh-CN) rather than the host OS locale.");
            Assert(!All<TextBlock>(window).Any(text => text.Text is "status_bar_usage_window" or "update_available" or "open_release_page" or "cancel_add_account"),
                "Home page must never render raw localization keys.");
            Assert(Math.Abs(window.ActualWidth - 420) < 2 && window.ActualHeight < 360,
                $"Home must be a compact 420 DIP window (actual {window.ActualWidth} × {window.ActualHeight}).");
            Assert(window.ShowInTaskbar && !window.Topmost && window.WindowStyle == WindowStyle.SingleBorderWindow,
                "Windows must use a normal titled window visible in the taskbar.");
            var other = new Window { Width = 100, Height = 100, ShowInTaskbar = false };
            other.Show(); other.Activate(); other.Close();
            Assert(window.IsVisible, "Losing focus must not dismiss the account window.");
            var active = All<Button>(window).Single(button => System.Windows.Automation.AutomationProperties.GetName(button) == "personal@example.test");
            active.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(window.IsVisible && client.Commands.Count == 0, "Clicking the active account keeps the window open.");
            Assert(All<TextBlock>(window).Count(text => text.Text.Contains("@example.test")) == 2, "Home must use full emails as account titles.");
            Assert(All<TextBlock>(window).Where(text => text.Text.Contains("@example.test")).All(text =>
                text.TextWrapping == TextWrapping.NoWrap && text.TextTrimming == TextTrimming.CharacterEllipsis && Equals(text.ToolTip, text.Text)),
                "Account emails must stay on one line and expose the full address in a tooltip.");
            Assert(!All<TextBlock>(window).Any(text => text.Text == "当前"), "Home uses selection color, not active labels.");
            Assert(!All<TextBlock>(window).Any(text => text.Text.Contains("重置次数")), "Minimal home omits experimental reset credits.");
            Assert(!All<TextBlock>(window).Any(text => text.Text.Contains("有效期")), "Minimal home omits subscription line.");
            var target = All<Button>(window).Single(button => button.Content is Grid && System.Windows.Automation.AutomationProperties.GetName(button) == "studio@example.test");
            target.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(window.CurrentPage == "switch", "Selecting a row must open an in-place confirmation.");
            Assert(client.Commands.Count == 0, "Selection must not switch before confirmation.");
            Render(window, Path.Combine(output, "switch-zh.png"));
            Assert(All<TextBlock>(window).Any(text => text.Text.Contains("强制结束") && text.Text.Contains("未保存的状态可能丢失")),
                "Windows confirmation must explain forced termination before switching.");
            window.Navigate("manage"); Render(window, Path.Combine(output, "manage-zh.png"));
            Assert(All<TextBlock>(window).Count(text => text.Text.Contains("@example.test")) == 2, "Manage must show account email addresses.");
            Assert(!All<TextBlock>(window).Any(text => text.Text is "Personal" or "Studio"), "Manage must not duplicate the email with a display-name row.");
            var addHint = All<TextBlock>(window).Single(text => text.Text == client.State.Text("sign_in_hint"));
            var addButton = All<Button>(window).Single(button => System.Windows.Automation.AutomationProperties.GetName(button) == client.State.Text("add_account"));
            var hintPosition = addHint.TranslatePoint(new Point(), window);
            var addPosition = addButton.TranslatePoint(new Point(), window);
            Assert(hintPosition.X >= addPosition.X + addButton.ActualWidth &&
                hintPosition.Y >= addPosition.Y && hintPosition.Y + addHint.ActualHeight <= addPosition.Y + addButton.ActualHeight + 1,
                "The sign-in hint must sit to the right of Add Account within the same row.");
            Assert(All<TextBlock>(window).Count(text => text.Text == "当前") == 1, "Manage identifies the active account.");
            window.Navigate("settings"); Render(window, Path.Combine(output, "settings-zh.png"));
            Assert(!All<TextBlock>(window).Any(text => text.Text is "status_bar_usage_window" or "update_available" or "open_release_page" or "cancel_add_account"),
                "Settings page must never render raw localization keys.");
            var fiveHour = All<CheckBox>(window).Single(toggle => System.Windows.Automation.AutomationProperties.GetName(toggle) == "显示 5 小时用量");
            fiveHour.IsChecked = true; fiveHour.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            Assert(client.Commands.Single() == "fiveHour:True", "Settings must save immediately.");
            Assert(!All<CheckBox>(window).Any(toggle => System.Windows.Automation.AutomationProperties.GetName(toggle) == client.State.Text("auto_reset")),
                "Minimal settings omit experimental auto-reset.");
            Assert(!All<TextBlock>(window).Any(text => text.Text is "保存" or "Save"), "Settings must not have a Save flow.");
            client.State = client.State with { Settings = client.State.Settings with { ShowsMenuBarPercentage = false } };
            window.Navigate("settings");
            window.UpdateLayout();
            var windowPicker = All<ComboBox>(window).Single(box => System.Windows.Automation.AutomationProperties.GetName(box) == client.State.Text("status_bar_usage_window"));
            Assert(!windowPicker.IsEnabled, "Status bar usage window picker must be disabled when tray percentage is off.");
            client.State = client.State with { Settings = client.State.Settings with { ShowsMenuBarPercentage = true, ShowsFiveHourUsage = true } };
            window.Navigate("accounts"); Render(window, Path.Combine(output, "accounts-five-hour-zh.png"));
            Assert(All<TextBlock>(window).Count(text => text.Text == "5 小时") == 2, "Five-hour view must be per account.");
            var closed = false; window.Closed += (_, _) => closed = true;
            var beforeClose = client.Commands.Count;
            window.Close();
            Assert(!window.IsVisible && !closed, "Title-bar close must hide the window without disposing the running app.");
            Assert(client.Commands.Count == beforeClose, "Hiding must not send account commands.");
            window.OpenWindow();
            Assert(window.IsVisible && !closed, "The tray must be able to reopen the same window.");
            client.State = client.State with { IsAddingAccount = true };
            window.Navigate("accounts");
            window.Hide();
            window.OpenWindow();
            Assert(window.CurrentPage == "manage", "Reopening a pending login must restore its cancellation page.");
            Render(window, Path.Combine(output, "pending-sign-in-reopened-zh.png"));
            Assert(All<Button>(window).Any(button => System.Windows.Automation.AutomationProperties.GetName(button) == client.State.Text("cancel_add_account") && button.IsEnabled),
                "The pending login must remain cancellable after reopening.");
            client.State = client.State with { IsAddingAccount = false };
            window.Navigate("accounts");
            native.SetReleaseStateForTesting(releaseInfo);
            Render(window, Path.Combine(output, "accounts-update-zh.png"));
            Assert(All<TextBlock>(window).Any(text => text.Text == "发现新版本 0.1.99"),
                "Home page must show the update banner when a release is available.");
            Assert(All<Button>(window).Any(button => System.Windows.Automation.AutomationProperties.GetName(button) == "更新…" && button.IsEnabled),
                "Home page update button must be enabled when idle.");

            native.SetReleaseStateForTesting(releaseInfo, isUpdating: true);
            window.UpdateLayout();
            Assert(window.IsBusy, "Window must report busy while an in-app update is installing.");
            Assert(All<TextBlock>(window).Any(text => text.Text.Contains("0.1.99") && text.Text.Contains("正在下载并校验")),
                "Home page must show downloading and verifying status during update.");
            Assert(All<Button>(window).Any(button => System.Windows.Automation.AutomationProperties.GetName(button) == "更新…" && !button.IsEnabled),
                "Update button must be disabled while update is in progress.");

            native.SetReleaseStateForTesting(releaseInfo, error: "update_install_failed");
            window.UpdateLayout();
            Assert(!window.IsBusy, "Window busy state must clear after update error.");
            Assert(All<TextBlock>(window).Any(text => text.Text == client.State.Text("update_install_failed")),
                "Home page must show the update error message on failure.");
            Assert(All<Button>(window).Any(button => System.Windows.Automation.AutomationProperties.GetName(button) == client.State.Text("open_release_page") && button.IsEnabled),
                "Home page must offer the release-page fallback button after update failure.");

            window.Navigate("settings");
            window.UpdateLayout();
            Assert(All<TextBlock>(window).Any(text => text.Text == client.State.Text("update_install_failed")),
                "Settings page must show the update error message on failure.");
            Assert(All<Button>(window).Any(button => System.Windows.Automation.AutomationProperties.GetName(button) == client.State.Text("open_release_page") && button.IsEnabled),
                "Settings page must offer the release-page fallback button after update failure.");
            native.SetReleaseStateForTesting(null);
            window.Navigate("accounts");

            client.State = client.State with { IsMutating = true };
            window.Close();
            Assert(!window.IsVisible && !closed, "An active operation can continue while the window is hidden.");
            client.State = client.State with { IsMutating = false };
            window.CloseForExit();
            Assert(closed, "Explicit application exit must release the window.");
            Console.WriteLine("PASS: native taskbar window, focus persistence, compact home, full-row confirmation, management, immediate settings and optional five-hour usage.");
            Console.WriteLine(output);
            return 0;
        } catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
    private static void Assert(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static IEnumerable<T> All<T>(DependencyObject parent) where T : DependencyObject {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++) {
            var child = VisualTreeHelper.GetChild(parent, i); if (child is T match) yield return match;
            foreach (var descendant in All<T>(child)) yield return descendant;
        }
    }
    private static void Render(Window window, string path) {
        window.Show(); window.UpdateLayout();
        var frame = new DispatcherFrame(); window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false)); Dispatcher.PushFrame(frame);
        window.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth * 2), (int)Math.Ceiling(window.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32);
        var visual = new DrawingVisual(); using (var drawing = visual.RenderOpen()) drawing.DrawRectangle(new VisualBrush(window), null, new Rect(0, 0, window.ActualWidth, window.ActualHeight));
        bitmap.Render(visual); var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path); encoder.Save(stream);
    }
    private sealed class FixtureClient : IAccountClient {
        public event Action? Changed { add {} remove {} }
        public List<string> Commands { get; } = [];
        public AccountSnapshot State { get; set; }
        public FixtureClient() {
            var id = Guid.Parse("11111111-1111-1111-1111-111111111111");
            var time = new DateTimeOffset(2026, 9, 15, 9, 25, 0, TimeSpan.FromHours(8));
            State = new([
                new(new(id, "Personal", "personal@example.test"), "P", new(83, time, 91, time.AddHours(-2), 2), null,
                    "loaded", new(new DateTimeOffset(2099, 10, 17, 12, 0, 0, TimeSpan.Zero), time)),
                new(new(Guid.Parse("22222222-2222-2222-2222-222222222222"), "Studio", "studio@example.test"), "S", new(56, time.AddHours(1), 68, time.AddHours(-1)), null)
            ], id, new("simplifiedChinese"), false, false, true, null, new() {
                ["usage"] = "用量", ["resets"] = "重置于", ["reset_credits"] = "重置次数", ["unknown"] = "未知", ["left"] = "% 剩余", ["manage"] = "管理账号", ["settings"] = "设置", ["quit"] = "退出应用",
                ["subscription_until"] = "有效期：%@", ["subscription_snapshot"] = "登录快照", ["subscription_old_snapshot"] = "旧登录快照",
                ["subscription_unknown"] = "有效期：未知", ["subscription_detail"] = "最近核验于 %@。",
                ["accounts"] = "账号", ["back"] = "返回", ["active"] = "当前", ["remove"] = "移除", ["add_account"] = "添加账号",
                ["cancel_add_account"] = "取消添加账号",
                ["sign_in_hint"] = "将打开浏览器进行 Codex 登录。",
                ["sign_in_pending_hint"] = "请在浏览器完成登录；如果已关闭页面，可在此取消。",
                ["register_current_account"] = "登记当前登录账号",
                ["settings_general"] = "通用", ["settings_updates"] = "软件更新", ["launch_at_login"] = "登录时自动启动",
                ["settings_automation"] = "自动化", ["auto_reset"] = "到期前自动使用 reset",
                ["auto_reset_hint"] = "到期前 10 分钟自动使用所有已保存账号的 reset；应用须运行且电脑保持唤醒。", ["open_reset_log"] = "打开日志文件夹",
                ["show_menu_bar_percentage"] = "在菜单栏显示百分比", ["status_bar_usage_window"] = "状态栏显示额度",
                ["show_five_hour_usage"] = "显示 5 小时用量", ["language"] = "语言",
                ["system_default"] = "跟随系统", ["english"] = "English", ["simplified_chinese"] = "简体中文", ["ukrainian"] = "Українська", ["five_hour"] = "5 小时", ["weekly"] = "7 天",
                ["refresh"] = "刷新", ["relogin"] = "重新登录", ["edit_label"] = "编辑标签", ["label_placeholder"] = "标签（可选）", ["save"] = "保存",
                ["automatically_check_updates"] = "自动检查更新", ["update_check_hint"] = "每小时检查一次，有新版本时显示蓝点。",
                ["update_available"] = "发现新版本 %@", ["update_action"] = "更新…",
                ["update_downloading"] = "正在下载并校验 v%@…", ["update_checking"] = "正在检查更新…",
                ["update_up_to_date"] = "当前已是最新版本。",
                ["update_install_failed"] = "更新下载或安装失败，可打开发布页手动下载。",
                ["update_install_permission_denied"] = "当前目录无写入权限，无法应用内更新。请将应用移至可写目录或打开发布页手动下载。",
                ["open_release_page"] = "打开发布页",
                ["current_version"] = "当前版本 %@", ["check_for_updates"] = "检查更新", ["cancel"] = "取消", ["switch"] = "切换账号",
                ["switch_title"] = "切换到 %@？", ["switch_body_windows"] = "将强制结束 Codex Desktop 及其子进程，然后重新打开 Desktop。正在运行的任务会被中断，未保存的状态可能丢失。请先完成或停止 Desktop 任务再切换。独立启动的 CLI 会话保持运行，新 CLI 会话将使用所选账号。"
            });
        }
        public Task CommandAsync(string command, Guid? accountID = null, bool? value = null, string? language = null, string? label = null) {
            Commands.Add(command + ":" + value); return Task.CompletedTask;
        }
    }
}
