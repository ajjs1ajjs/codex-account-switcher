using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using CodexAccountSwitcher.Core;

namespace CodexAccountSwitcher;

public sealed class MainWindow : Window
{
    private readonly IAccountClient client;
    private readonly NativeSettings native;
    private string page = "accounts";
    private AccountRow? target;
    private string labelDraft = "";
    private string? localError;
    private bool closingForExit;
    private Preferences? lastRenderedSettings;
    private string? lastRenderedError;
    private bool lastRenderedBusy;
    private bool lastRenderedAdding;
    public bool IsBusy => client.State.IsMutating || native.IsUpdating;
    public string CurrentPage => page;
    private AccountSnapshot State => client.State;
    private string T(string key) => State.Text(key);
    private bool IsSimplifiedChinese() => State.Settings.Language == "simplifiedChinese"
        || (State.Settings.Language == "system" && CultureInfo.CurrentUICulture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase));
    private CultureInfo DateCulture() => State.Settings.Language switch {
        "simplifiedChinese" => CultureInfo.GetCultureInfo("zh-CN"),
        "ukrainian" => CultureInfo.GetCultureInfo("uk-UA"),
        "english" => CultureInfo.GetCultureInfo("en-US"),
        _ => CultureInfo.CurrentCulture
    };
    private string TOr(string key, string en, string zh)
    {
        var value = T(key);
        return value == key ? (IsSimplifiedChinese() ? zh : en) : value;
    }
    private async Task InstallOrOpenUpdateAsync()
    {
        try {
            if (native.CanInstallInApp) { await native.InstallUpdateAsync(); return; }
            native.OpenUpdate();
        } catch (Exception ex) { localError = ex.Message; Render(); }
    }
    private async Task HandleSettingsUpdateActionAsync()
    {
        try {
            if (native.UpdatePage != null) await InstallOrOpenUpdateAsync();
            else await native.CheckUpdatesAsync();
        } catch (Exception ex) { localError = ex.Message; Render(); }
    }
    private Brush B(string key) => (Brush)FindResource(key);
    private Brush UsageBrush(int percent)
    {
        if (percent <= 5) return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#D13438"));
        if (percent <= 20) return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#CA5010"));
        return B("Accent");
    }

    public MainWindow(IAccountClient client, NativeSettings? native = null)
    {
        this.client = client; this.native = native ?? new NativeSettings();
        Icon = System.Windows.Media.Imaging.BitmapFrame.Create(App.IconUri);
        Title = "Codex Switch"; Width = 420; SizeToContent = SizeToContent.Height;
        WindowStyle = WindowStyle.SingleBorderWindow; ResizeMode = ResizeMode.CanMinimize;
        Background = B("Surface"); ShowInTaskbar = true;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        MaxHeight = SystemParameters.WorkArea.Height - 24;
        client.Changed += OnClientChanged; this.native.Changed += Render;
        PreviewKeyDown += (_, e) => {
            if (e.Key == Key.Escape && !IsBusy && page != "accounts") {
                Navigate(page is "remove" or "editLabel" ? "manage" : "accounts");
                e.Handled = true;
            }
        };
        Closing += (_, e) => {
            if (closingForExit) return;
            e.Cancel = true;
            Hide();
        };
        Closed += (_, _) => { client.Changed -= OnClientChanged; this.native.Changed -= Render; };
        Render();
    }

    private void OnClientChanged()
    {
        // Background usage ticks must not destroy open ComboBoxes in Settings or an active TextBox in EditLabel.
        if (page is "settings" or "editLabel"
            && Equals(State.Settings, lastRenderedSettings)
            && State.Error == lastRenderedError
            && IsBusy == lastRenderedBusy
            && State.IsAddingAccount == lastRenderedAdding) {
            return;
        }
        Render();
    }

    public void CloseForExit() { closingForExit = true; Close(); }

    public void OpenWindow()
    {
        if (State.IsAddingAccount) Navigate("manage");
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        _ = Run("refresh");
    }
    public void Navigate(string destination) { page = destination; target = null; localError = null; Render(); }
    private async Task Run(string command, Guid? id = null, bool? value = null, string? language = null, string? label = null)
    {
        try { await client.CommandAsync(command, id, value, language, label); }
        catch (Exception ex) { localError = ex.Message; Render(); }
    }
    private TextBlock Text(string text, double size = 13, bool muted = false, bool bold = false) => new() {
        Text = text, FontSize = size, Foreground = B(muted ? "Muted" : "Ink"),
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
        VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis
    };
    private Button Button(string label, Action action, string? glyph = null, bool left = false)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = left ? HorizontalAlignment.Left : HorizontalAlignment.Center };
        if (glyph != null) content.Children.Add(new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), Margin = new Thickness(0, 0, label.Length > 0 ? 7 : 0, 0), VerticalAlignment = VerticalAlignment.Center });
        if (label.Length > 0) content.Children.Add(new TextBlock { Text = label, FontSize = 13, VerticalAlignment = VerticalAlignment.Center });
        var button = new Button { Content = content, IsEnabled = !IsBusy, Padding = new Thickness(12, 6, 12, 6), MinHeight = 32, MinWidth = 32 };
        AutomationProperties.SetName(button, label); button.Click += (_, _) => action(); return button;
    }
    private Border Rule() => new() { Height = 1, Background = B("Line") };
    private Grid Pair(UIElement left, UIElement right)
    {
        var grid = new Grid(); grid.ColumnDefinitions.Add(new ColumnDefinition()); grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(right, 1); grid.Children.Add(left); grid.Children.Add(right); return grid;
    }

    private void Render()
    {
        var previousOffset = (Content as Border)?.Child is ScrollViewer previousScroll ? previousScroll.VerticalOffset : 0;
        lastRenderedSettings = State.Settings;
        lastRenderedError = State.Error;
        lastRenderedBusy = IsBusy;
        lastRenderedAdding = State.IsAddingAccount;

        var body = new StackPanel();
        if (State.Error != null || localError != null) {
            var message = Text(localError ?? State.Error!, 11, muted: true); message.TextWrapping = TextWrapping.Wrap;
            var box = Pair(message, Button("×", () => { localError = null; _ = Run("dismissError"); Render(); }));
            box.Margin = new Thickness(12, 8, 12, 10); body.Children.Add(box); body.Children.Add(Rule());
        }
        if (page == "accounts") {
            var commands = new StackPanel { Orientation = Orientation.Horizontal };
            var refresh = Button("", () => _ = Run("refresh"), "\uE72C");
            refresh.ToolTip = TOr("refresh", "Refresh", "刷新");
            AutomationProperties.SetName(refresh, TOr("refresh", "Refresh", "刷新"));
            refresh.IsEnabled = !IsBusy && !State.IsRefreshingUsage;
            commands.Children.Add(refresh);
            var manageButton = Button(T("manage"), () => Navigate("manage"), "\uE716");
            manageButton.Margin = new Thickness(8, 0, 0, 0);
            commands.Children.Add(manageButton);
            var settings = Button("", () => Navigate("settings"), "\uE713");
            settings.Margin = new Thickness(8, 0, 0, 0); settings.ToolTip = T("settings");
            AutomationProperties.SetName(settings, T("settings"));
            if (native.UpdatePage != null) {
                var glyph = (UIElement)settings.Content; settings.Content = null;
                var indicator = new Grid(); indicator.Children.Add(glyph);
                indicator.Children.Add(new System.Windows.Shapes.Ellipse { Width = 5, Height = 5, Fill = B("Accent"),
                    HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -3, -4, 0) });
                settings.Content = indicator;
            }
            commands.Children.Add(settings);
            var heading = Pair(Text(T("accounts"), 20, bold: true), commands);
            heading.Margin = new Thickness(20, 16, 20, 16); body.Children.Add(heading);
        } else {
            var header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(20, 16, 20, 16) };
            header.Children.Add(Button("", () => Navigate(page is "remove" or "editLabel" ? "manage" : "accounts"), "\uE72B"));
            AutomationProperties.SetName(header.Children[0], T("back"));
            var title = target != null && page is "switch" or "remove"
                ? T(page + "_title").Replace("%@", target.Profile.DisplayName)
                : page == "editLabel"
                    ? TOr("edit_label", "Edit Label", "编辑标签")
                    : T(page == "settings" ? "settings" : "accounts");
            var heading = Text(title, 20, bold: true); heading.Margin = new Thickness(12, 0, 0, 0); header.Children.Add(heading);
            body.Children.Add(header);
        }
        if (page is "switch" or "remove") Confirmation(body);
        else if (page == "editLabel") EditLabel(body);
        else if (page == "settings") Settings(body);
        else Accounts(body, page == "manage");
        var scroll = new ScrollViewer {
            Content = body,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        if (previousOffset > 0) scroll.ScrollToVerticalOffset(previousOffset);
        Content = new Border { Background = B("Surface"), Child = scroll };
    }

    private UIElement TitleWithOptionalLabel(string title, string? label, double fontSize)
    {
        var name = Text(title, fontSize, bold: true);
        name.ToolTip = title;
        if (string.IsNullOrWhiteSpace(label)) return name;
        var pill = new Border {
            Background = B("Hover"),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(6, 1, 6, 1),
            Margin = new Thickness(6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = Text(label, 10, muted: true)
        };
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(name);
        Grid.SetColumn(pill, 1);
        row.Children.Add(pill);
        return row;
    }

    private void Accounts(StackPanel body, bool manage)
    {
        if (!manage && !State.ActiveIdentityConfirmed) {
            var warning = new StackPanel { Margin = new Thickness(12, 8, 12, 4) };
            warning.Children.Add(Text(T("active_unconfirmed"), 11, muted: true));
            warning.Children.Add(Button(T("manage"), () => Navigate("manage"), left: true)); body.Children.Add(warning);
        }
        if (!manage && (native.AvailableVersion != null || native.IsUpdating)) {
            var ver = native.AvailableVersion?.ToString(3) ?? native.Version;
            var labelText = native.IsUpdating
                ? TOr("update_downloading", "Downloading & verifying v%@…", "正在下载并校验 v%@…").Replace("%@", ver)
                : TOr("update_available", "Version %@ available", "发现新版本 %@").Replace("%@", ver);
            var updateButton = Button(
                TOr("update_action", "Update…", "立即更新"),
                () => _ = InstallOrOpenUpdateAsync());
            updateButton.IsEnabled = !IsBusy && !State.IsAddingAccount && !native.IsChecking;
            var banner = Pair(Text(labelText, 12, bold: true), updateButton);
            banner.Margin = new Thickness(16, 0, 16, 10);
            body.Children.Add(banner);
            if (!native.IsUpdating && native.UpdateError != null && native.UpdatePage != null) {
                var errorCopy = TOr(native.UpdateError, "Update download or install failed. You can open the release page.", "更新下载或安装失败，可打开发布页手动下载。");
                var errorLabel = Text(errorCopy, 10.5, muted: true);
                errorLabel.TextWrapping = TextWrapping.Wrap;
                var fallback = Button(TOr("open_release_page", "Open Release Page", "打开发布页"), () => native.OpenUpdate());
                fallback.Margin = new Thickness(8, 0, 0, 0);
                var errorRow = Pair(errorLabel, fallback);
                errorRow.Margin = new Thickness(16, 0, 16, 10);
                body.Children.Add(errorRow);
            }
        }
        var list = new StackPanel();
        foreach (var row in State.Accounts) {
            var avatar = new Border { Width = 32, Height = 32, CornerRadius = new CornerRadius(4), Background = B("Hover"),
                Child = Text(row.Initials, 11, bold: true) };
            ((TextBlock)avatar.Child).HorizontalAlignment = HorizontalAlignment.Center;
            var details = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var active = row.Profile.Id == State.ActiveAccountID;
            var title = string.IsNullOrEmpty(row.Profile.Email) ? row.Profile.DisplayName : row.Profile.Email;
            var titleElement = TitleWithOptionalLabel(title, row.Profile.Label, 14);
            if (manage) {
                details.Children.Add(titleElement);
            } else {
                var reset = Text(row.Usage != null && !State.Settings.ShowsFiveHourUsage ? Reset(row.Usage.ResetsAt) : "", 10.5, muted: true);
                reset.Margin = new Thickness(7, 0, 0, 0); details.Children.Add(Pair(titleElement, reset));
                if (row.Usage is { } usage) {
                    if (State.Settings.ShowsFiveHourUsage && usage.FiveHourRemainingPercent is { } five && usage.FiveHourResetsAt is { } time)
                        details.Children.Add(UsageLine(T("five_hour"), five, Reset(time, false)));
                    details.Children.Add(UsageLine(T(State.Settings.ShowsFiveHourUsage ? "weekly" : "usage"), usage.RemainingPercent,
                        State.Settings.ShowsFiveHourUsage ? Reset(usage.ResetsAt) : null));
                    details.ToolTip = row.UsageError;
                } else { var missing = Text(row.UsageStatus == "idle" ? T("usage") + " —" : T("usage_unavailable"), 10.5, muted: true); missing.ToolTip = row.UsageError; details.Children.Add(missing); }
            }
            var grid = new Grid { MinHeight = manage ? 32 : 50 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) }); grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.Children.Add(avatar); Grid.SetColumn(details, 1); grid.Children.Add(details);
            if (manage) {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var actionsPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                var editLabelBtn = Button("", () => { target = row; labelDraft = row.Profile.Label ?? ""; page = "editLabel"; Render(); }, "\uE8EC");
                editLabelBtn.ToolTip = TOr("edit_label", "Edit Label", "编辑标签");
                AutomationProperties.SetName(editLabelBtn, TOr("edit_label", "Edit Label", "编辑标签"));
                editLabelBtn.IsEnabled = !IsBusy && !State.IsAddingAccount;
                actionsPanel.Children.Add(editLabelBtn);

                var reloginBtn = Button("", () => _ = Run("relogin", row.Profile.Id), "\uE72C");
                reloginBtn.Margin = new Thickness(4, 0, 0, 0);
                reloginBtn.ToolTip = TOr("relogin", "Re-sign in", "重新登录");
                AutomationProperties.SetName(reloginBtn, TOr("relogin", "Re-sign in", "重新登录"));
                reloginBtn.IsEnabled = !IsBusy && !State.IsAddingAccount;
                actionsPanel.Children.Add(reloginBtn);

                if (active) {
                    var activeLabel = Text(T("active"), 11, muted: true);
                    activeLabel.Margin = new Thickness(8, 0, 0, 0);
                    AutomationProperties.SetName(activeLabel, T("active"));
                    actionsPanel.Children.Add(activeLabel);
                } else {
                    var removeBtn = Button("", () => { target = row; page = "remove"; Render(); }, "\uE74D");
                    removeBtn.Margin = new Thickness(4, 0, 0, 0);
                    removeBtn.IsEnabled = !IsBusy && !State.IsAddingAccount;
                    AutomationProperties.SetName(removeBtn, T("remove"));
                    actionsPanel.Children.Add(removeBtn);
                }
                Grid.SetColumn(actionsPanel, 2); grid.Children.Add(actionsPanel);
                list.Children.Add(new Border { Padding = new Thickness(16, 12, 16, 12), Child = grid });
            } else {
                var button = new Button { Content = grid, Style = (Style)FindResource("AccountRow"), Background = active ? B("Selected") : Brushes.Transparent, IsEnabled = !IsBusy };
                AutomationProperties.SetName(button, title);
                button.Click += (_, _) => { if (!active) { target = row; page = "switch"; Render(); } };
                var selection = new Border { Width = 3, Height = 24, Background = active ? B("Accent") : Brushes.Transparent,
                    HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
                var rowContainer = new Grid(); rowContainer.Children.Add(button); rowContainer.Children.Add(selection);
                list.Children.Add(rowContainer);
            }
        }
        if (State.Accounts.Length == 0) { var empty = Text(T("no_accounts"), 12, muted: true); empty.Margin = new Thickness(12, 24, 12, 24); list.Children.Add(empty); }
        body.Children.Add(new Border { Margin = new Thickness(20, 0, 20, 20), BorderBrush = B("Line"), BorderThickness = new Thickness(1),
            Background = B("ListSurface"), CornerRadius = new CornerRadius(4), Child = list });
        if (manage) {
            var actions = new StackPanel { Margin = new Thickness(20, 0, 20, 20) };
            var add = Button(T(State.IsAddingAccount ? "cancel_add_account" : "add_account"), () => _ = Run(State.IsAddingAccount ? "cancelAdd" : "add"), State.IsAddingAccount ? "\uE711" : "\uE710");
            var hint = Text(T(State.IsAddingAccount ? "sign_in_pending_hint" : "sign_in_hint"), 12, muted: true);
            hint.ToolTip = hint.Text;
            hint.Margin = new Thickness(8, 0, 0, 0);
            var addRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            addRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            addRow.ColumnDefinitions.Add(new ColumnDefinition());
            addRow.Children.Add(add); Grid.SetColumn(hint, 1); addRow.Children.Add(hint);
            actions.Children.Add(addRow);
            var register = Button(T("register_current_account"), () => _ = Run("register"));
            register.IsEnabled &= !State.IsAddingAccount; register.HorizontalAlignment = HorizontalAlignment.Left;
            actions.Children.Add(register); body.Children.Add(actions);
        }
    }

    private void EditLabel(StackPanel body)
    {
        if (target == null) return;
        var content = new StackPanel { Margin = new Thickness(20, 0, 20, 20) };
        var title = string.IsNullOrEmpty(target.Profile.Email) ? target.Profile.DisplayName : target.Profile.Email;
        var subtitle = Text(title, 12, muted: true);
        subtitle.Margin = new Thickness(0, 0, 0, 10);
        content.Children.Add(subtitle);

        var input = new TextBox { Text = labelDraft, FontSize = 13, Padding = new Thickness(6, 5, 6, 5), Margin = new Thickness(0, 0, 0, 14) };
        AutomationProperties.SetName(input, TOr("label_placeholder", "Label (optional)", "标签（可选）"));
        input.TextChanged += (_, _) => labelDraft = input.Text;
        content.Children.Add(input);

        var id = target.Profile.Id;
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(Button(T("cancel"), () => Navigate("manage")));
        var save = Button(TOr("save", "Save", "保存"), () => {
            var value = labelDraft;
            Navigate("manage");
            _ = Run("setLabel", id: id, label: value);
        });
        save.Margin = new Thickness(8, 0, 0, 0); save.BorderBrush = B("Accent"); save.IsDefault = true;
        buttons.Children.Add(save);
        content.Children.Add(buttons);
        body.Children.Add(content);
    }

    private string Reset(DateTimeOffset date, bool includeDate = true) => T("resets") + " " + date.ToLocalTime().ToString(includeDate ? "MMM d HH:mm" : "HH:mm", DateCulture());
    private Grid UsageLine(string title, int percent, string? reset)
    {
        var grid = new Grid { Margin = new Thickness(0, 5, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); grid.ColumnDefinitions.Add(new ColumnDefinition()); grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(Text(title, 10.5, muted: true));
        var track = new Grid { Height = 4, Margin = new Thickness(7, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
        track.Children.Add(new Border { Background = B("Line"), CornerRadius = new CornerRadius(1) });
        var fill = new Border { Background = UsageBrush(percent), CornerRadius = new CornerRadius(1), HorizontalAlignment = HorizontalAlignment.Left };
        track.SizeChanged += (_, _) => fill.Width = track.ActualWidth * Math.Clamp(percent, 0, 100) / 100.0; track.Children.Add(fill);
        AutomationProperties.SetName(track, title + " " + percent + "%"); Grid.SetColumn(track, 1); grid.Children.Add(track);
        var remaining = Text(reset == null ? percent + T("left") : percent + "%  " + reset, reset == null ? 10.5 : 9.5, muted: true);
        Grid.SetColumn(remaining, 2); grid.Children.Add(remaining); return grid;
    }
    private void Confirmation(StackPanel body)
    {
        if (target == null) return;
        var content = new StackPanel { Margin = new Thickness(20, 0, 20, 20) };
        var copy = T(page == "switch" ? "switch_body_windows" : "remove_body")
            .Replace("这台 Mac", "这台电脑")
            .Replace("this Mac", "this PC")
            .Replace("цього Mac", "цього ПК");
        var text = Text(copy, 13, muted: true); text.TextWrapping = TextWrapping.Wrap; text.Margin = new Thickness(0, 0, 0, 14); content.Children.Add(text);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(Button(T("cancel"), () => Navigate(page == "remove" ? "manage" : "accounts")));
        var command = page; var id = target.Profile.Id;
        var confirm = Button(T(command), () => { Navigate(command == "remove" ? "manage" : "accounts"); _ = Run(command, id); });
        confirm.Margin = new Thickness(8, 0, 0, 0); confirm.BorderBrush = B("Accent"); confirm.IsDefault = true; buttons.Children.Add(confirm); content.Children.Add(buttons); body.Children.Add(content);
    }
    private void Settings(StackPanel body)
    {
        var settings = new StackPanel { Margin = new Thickness(20, 0, 20, 20) };
        settings.Children.Add(Text(T("settings_general"), 14, bold: true));
        void Toggle(string title, bool current, Action<bool> action) {
            var toggle = new CheckBox { IsChecked = current, Content = title, FontSize = 13, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 9, 0, 9) };
            AutomationProperties.SetName(toggle, title); toggle.Click += (_, _) => { try { action(toggle.IsChecked == true); } catch (Exception ex) { localError = ex.Message; Render(); } };
            settings.Children.Add(toggle);
        }
        Toggle(T("launch_at_login"), native.LaunchAtLogin, value => native.LaunchAtLogin = value);
        Toggle(T("show_menu_bar_percentage")
            .Replace("菜单栏", "托盘")
            .Replace("Menu Bar", "System Tray")
            .Replace("рядку меню", "системному треї"),
            State.Settings.ShowsMenuBarPercentage, value => _ = Run("percentage", value: value));
        var usageWindows = new[] { "fiveHour", "weekly" };
        var usageWindow = new ComboBox { Width = 160, VerticalAlignment = VerticalAlignment.Center,
            ItemsSource = new[] { T("five_hour"), T("weekly") },
            SelectedIndex = State.Settings.StatusBarUsageWindow == "fiveHour" ? 0 : 1,
            IsEnabled = State.Settings.ShowsMenuBarPercentage };
        AutomationProperties.SetName(usageWindow, T("status_bar_usage_window"));
        usageWindow.SelectionChanged += (_, _) => { if (usageWindow.SelectedIndex >= 0) _ = Run("statusBarUsageWindow", language: usageWindows[usageWindow.SelectedIndex]); };
        var usageWindowRow = Pair(Text(T("status_bar_usage_window")), usageWindow);
        usageWindowRow.Height = 48;
        usageWindowRow.Opacity = State.Settings.ShowsMenuBarPercentage ? 1.0 : 0.45;
        settings.Children.Add(usageWindowRow);
        Toggle(T("show_five_hour_usage"), State.Settings.ShowsFiveHourUsage, value => _ = Run("fiveHour", value: value));
        var languages = new[] { "system", "english", "simplifiedChinese", "ukrainian" };
        var language = new ComboBox { Width = 160, VerticalAlignment = VerticalAlignment.Center,
            ItemsSource = new[] { T("system_default"), T("english"), T("simplified_chinese"), TOr("ukrainian", "Українська", "Українська") },
            SelectedIndex = Math.Max(0, Array.IndexOf(languages, State.Settings.Language)) };
        language.SelectionChanged += (_, _) => { if (language.SelectedIndex >= 0) _ = Run("language", language: languages[language.SelectedIndex]); };
        var languageRow = Pair(Text(T("language")), language); languageRow.Height = 48; settings.Children.Add(languageRow);
        var heading = Text(T("settings_updates"), 14, bold: true); heading.Margin = new Thickness(0, 20, 0, 0); settings.Children.Add(heading);
        Toggle(T("automatically_check_updates"), native.AutomaticallyCheckUpdates, value => native.AutomaticallyCheckUpdates = value);
        string hintText;
        if (native.IsUpdating) {
            var ver = native.AvailableVersion?.ToString(3) ?? native.Version;
            hintText = TOr("update_downloading", "Downloading & verifying v%@…", "正在下载并校验 v%@…").Replace("%@", ver);
        } else if (native.IsChecking) {
            hintText = TOr("update_checking", "Checking for updates…", "正在检查更新…");
        } else if (native.UpdateError != null) {
            hintText = TOr(native.UpdateError, "Update download or install failed. You can open the release page.", "更新下载或安装失败，可打开发布页手动下载。");
        } else if (native.AvailableVersion != null) {
            hintText = TOr("update_available", "Version %@ available", "发现新版本 %@").Replace("%@", native.AvailableVersion.ToString(3));
        } else if (native.HasChecked) {
            hintText = TOr("update_up_to_date", "You are on the latest version.", "当前已是最新版本。");
        } else {
            hintText = T("update_check_hint");
        }
        var hint = Text(hintText, 10.5, muted: true); hint.Margin = new Thickness(0, 0, 0, 12); hint.TextWrapping = TextWrapping.Wrap; settings.Children.Add(hint); settings.Children.Add(Rule());
        var buttonLabel = native.AvailableVersion != null
            ? TOr("update_action", "Update…", "立即更新")
            : T("check_for_updates");
        var check = Button(buttonLabel, () => _ = HandleSettingsUpdateActionAsync());
        check.IsEnabled = !IsBusy && !State.IsAddingAccount && !native.IsChecking;
        var version = Pair(Text(T("current_version").Replace("%@", native.Version), 12), check); version.Margin = new Thickness(0, 12, 0, 0); settings.Children.Add(version);
        if (native.UpdateError != null && native.UpdatePage != null) {
            var fallback = Button(TOr("open_release_page", "Open Release Page", "打开发布页"), () => native.OpenUpdate(), left: true);
            fallback.Margin = new Thickness(0, 8, 0, 0);
            settings.Children.Add(fallback);
        }
        body.Children.Add(settings);
    }
}
