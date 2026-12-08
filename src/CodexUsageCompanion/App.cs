using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using CodexUsageCompanion.Configuration;
using CodexUsageCompanion.Diagnostics;
using CodexUsageCompanion.Lifecycle;
using CodexUsageCompanion.Localization;
using CodexUsageCompanion.Platform;
using CodexUsageCompanion.RateLimits;
using CodexUsageCompanion.Ui;

namespace CodexUsageCompanion;

public sealed class App : Application
{
    private IClassicDesktopStyleApplicationLifetime? _desktop;
    private CompanionRuntime? _runtime;
    private UsageOverlayWindow? _window;
    private SettingsWindow? _settingsWindow;
    private ShortcutsWindow? _shortcutsWindow;
    private TrayIcon? _trayIcon;
    private DispatcherTimer? _trayTooltipBridgeTimer;
    private readonly LinuxTrayTooltipBridge _trayTooltipBridge = new();
    private readonly LinuxDesktopNotificationService _notificationService = new();
    private readonly UsageNotificationTracker _codexNotificationTracker = new();
    private readonly UsageNotificationTracker _claudeNotificationTracker = new();
    private readonly UsageUpdateLog _usageUpdateLog = new();
    private CompanionSettings _settings = new();
    private UiText _text = UiText.For(UiLanguage.English);
    private RateLimitState? _lastCodexUsage;
    private DateTimeOffset? _lastCodexUpdatedAt;
    private RateLimitState? _lastClaudeUsage;
    private DateTimeOffset? _lastClaudeUpdatedAt;
    private string? _renderedTrayIconStyle;
    private TrayIconReading? _renderedTrayReading;
    private string? _renderedTrayIconShape;
    private bool _shutdownRequested;
    private Task? _shutdownTask;
    private readonly AppUpdateChecker _updateChecker = new();
    private readonly AppUpdateInstaller _updateInstaller = new();
    private bool _installingUpdate;
    private readonly CancellationTokenSource _updateCancellation = new();
    private DispatcherTimer? _updateCheckTimer;
    private bool _checkingUpdate;
    private string? _notifiedUpdateVersion;

    public override void Initialize()
    {
        Dispatcher.UIThread.UnhandledException += HandleDispatcherUnhandledException;
        RequestedThemeVariant = ThemeVariant.Default;
        Styles.Add(new FluentTheme());
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _desktop = desktop;
            _settings = CompanionSettingsStore.Load();
            ApplyTheme(_settings.Theme);
            _text = ResolveText(_settings);
            _window = new UsageOverlayWindow(_settings, _text);
            var lease = GuiLaunchContext.ResidentLease
                ?? throw new InvalidOperationException("The GUI instance lease is unavailable.");
            _runtime = new CompanionRuntime(lease, _window, _settings);
            _runtime.UsageUpdated += HandleUsageUpdated;
            _runtime.UsageUpdateFailed += HandleUsageUpdateFailed;

            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            _window.SettingsRequested += async (_, _) => await ShowSettingsAsync();
            _window.ShortcutsRequested += (_, _) => ShowShortcuts();
            _window.AlwaysOnTopRequested += HandleAlwaysOnTopRequested;
            _window.CardHeightChanged += HandleCardHeightChanged;
            _window.CustomPositionChanged += HandleCustomPositionChanged;
            _window.HeaderBadgeRequested += HandleHeaderBadgeRequested;
            _window.BadgeAverageRequested += HandleBadgeAverageRequested;
            _window.Closing += async (_, eventArgs) =>
            {
                if (_shutdownRequested)
                {
                    return;
                }

                if (eventArgs.CloseReason == WindowCloseReason.OSShutdown)
                {
                    await ShutdownAsync();
                    return;
                }

                eventArgs.Cancel = true;
                if (_settings.EnableSystemTray)
                {
                    _window.HideToTray();
                    return;
                }

                await ShutdownAsync();
            };

            // Start independently of the window's Opened event so the first
            // refresh cannot be missed during framework initialization.
            _runtime.Start();
            ConfigureUpdateChecks();
            var startHidden = _settings.StartOnBoot &&
                _settings.MinimizeOnStart &&
                GuiLaunchContext.LaunchedInBackground;
            if (!startHidden)
            {
                _ = ShowAfterInitialRefreshAsync();
            }

            if (_settings.StartOnBoot)
            {
                try
                {
                    SetAutostart(enabled: true);
                }
                catch (Exception exception) when (
                    exception is IOException or
                    UnauthorizedAccessException or
                    ArgumentException or
                    InvalidOperationException)
                {
                    CompanionLog.Shared.Write("autostart", exception);
                }
            }

            UpdateTrayIcon();
        }

        base.OnFrameworkInitializationCompleted();
    }

    private async Task ShowAfterInitialRefreshAsync(bool activate = false)
    {
        try
        {
            await _runtime!.InitialRefresh;
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (_shutdownRequested || _window is null)
                    return;
                _window.PrepareForFirstShow();
                _desktop!.MainWindow = _window;
                if (activate)
                    _window.RestoreAndActivate();
                else
                    _window.Show();
            }, DispatcherPriority.Loaded);
        }
        catch (Exception exception)
        {
            CompanionLog.Shared.Write("initial-display", exception);
            if (!_shutdownRequested && _window is not null)
            {
                _window.SetStatus(null, $"Unable to initialize usage: {exception.Message}");
                _window.PrepareForFirstShow();
                _desktop!.MainWindow = _window;
                _window.Show();
            }
        }
    }

    private void UpdateTrayIcon()
    {
        if (!_settings.EnableSystemTray || _window is null)
        {
            DisposeTrayIcon();
            return;
        }

        var menu = CreateTrayMenu();
        var tooltipText = FormatTrayTooltip();
        _trayTooltipBridge.UpdateText(tooltipText);
        if (_trayIcon is not null)
        {
            _trayIcon.ToolTipText = tooltipText;
            _trayIcon.Menu = menu;
            UpdateTrayIconImage();
            _trayIcon.IsVisible = true;
            StartTrayTooltipBridge();
            _trayTooltipBridge.Invalidate();
            return;
        }

        _trayIcon = new TrayIcon
        {
            ToolTipText = tooltipText,
            Menu = menu,
            IsVisible = false
        };
        UpdateTrayIconImage();
        _trayIcon.IsVisible = true;
        _trayIcon.Clicked += (_, _) => ShowWindow();
        TrayIcon.SetIcons(this, new TrayIcons { _trayIcon });
        StartTrayTooltipBridge();
    }

    private NativeMenu CreateTrayMenu()
    {
        var show = new NativeMenuItem(_text.TrayShowAction);
        show.Click += (_, _) => ShowWindow();

        var refresh = new NativeMenuItem(_text.RefreshAction);
        refresh.Click += (_, _) => _runtime?.RefreshUsage();

        var settings = new NativeMenuItem(_text.SettingsAction);
        settings.Click += async (_, _) =>
        {
            ShowWindow();
            await ShowSettingsAsync();
        };

        var alwaysOnTop = new NativeMenuItem(_text.AlwaysOnTopOption)
        {
            ToggleType = MenuItemToggleType.CheckBox,
            IsChecked = _settings.AlwaysOnTop
        };
        alwaysOnTop.Click += (_, _) =>
        {
            var enabled = !_settings.AlwaysOnTop;
            try
            {
                _settings = CompanionSettingsStore.Save(
                    _settings with { AlwaysOnTop = enabled });
                _window!.ApplyAlwaysOnTop(_settings.AlwaysOnTop);
                alwaysOnTop.IsChecked = _settings.AlwaysOnTop;
            }
            catch (Exception exception) when (
                exception is IOException or
                UnauthorizedAccessException or
                ArgumentException or
                InvalidOperationException)
            {
                alwaysOnTop.IsChecked = _settings.AlwaysOnTop;
                CompanionLog.Shared.Write("tray-always-on-top", exception);
            }
        };

        var startOnBoot = new NativeMenuItem(_text.StartOnBootOption)
        {
            ToggleType = MenuItemToggleType.CheckBox,
            IsChecked = _settings.StartOnBoot
        };
        startOnBoot.Click += (_, _) =>
        {
            var enabled = !_settings.StartOnBoot;
            try
            {
                SetAutostart(enabled);
                _settings = CompanionSettingsStore.Save(
                    _settings with { StartOnBoot = enabled });
                startOnBoot.IsChecked = _settings.StartOnBoot;
            }
            catch (Exception exception) when (
                exception is IOException or
                UnauthorizedAccessException or
                ArgumentException or
                InvalidOperationException)
            {
                startOnBoot.IsChecked = _settings.StartOnBoot;
                CompanionLog.Shared.Write("tray-start-on-boot", exception);
            }
        };

        var autoUpdateCheck = new NativeMenuItem(_text.TrayAutoUpdateCheckOption)
        {
            ToggleType = MenuItemToggleType.CheckBox,
            IsChecked = _settings.EnableAutoUpdateCheck
        };
        autoUpdateCheck.Click += (_, _) =>
        {
            var enabled = !_settings.EnableAutoUpdateCheck;
            try
            {
                _settings = CompanionSettingsStore.Save(
                    _settings with { EnableAutoUpdateCheck = enabled });
                autoUpdateCheck.IsChecked = _settings.EnableAutoUpdateCheck;
                ConfigureUpdateChecks();
            }
            catch (Exception exception) when (
                exception is IOException or
                UnauthorizedAccessException or
                ArgumentException or
                InvalidOperationException)
            {
                autoUpdateCheck.IsChecked = _settings.EnableAutoUpdateCheck;
                CompanionLog.Shared.Write("tray-auto-update-check", exception);
            }
        };

        var checkUpdates = new NativeMenuItem(_text.CheckForUpdatesAction);
        checkUpdates.Click += async (_, _) => await CheckForAppUpdatesManuallyAsync();

        var shortcuts = new NativeMenuItem(_text.ShortcutsAction);
        shortcuts.Click += (_, _) =>
        {
            ShowWindow();
            ShowShortcuts();
        };

        var quit = new NativeMenuItem(_text.TrayQuitAction);
        quit.Click += async (_, _) => await ShutdownAsync();

        var menu = new NativeMenu();
        menu.Items.Add(show);
        menu.Items.Add(refresh);
        menu.Items.Add(new NativeMenuItemSeparator());
        menu.Items.Add(alwaysOnTop);
        menu.Items.Add(startOnBoot);
        menu.Items.Add(new NativeMenuItemSeparator());
        menu.Items.Add(checkUpdates);
        menu.Items.Add(autoUpdateCheck);
        menu.Items.Add(new NativeMenuItemSeparator());
        menu.Items.Add(settings);
        menu.Items.Add(shortcuts);
        menu.Items.Add(quit);
        return menu;
    }

    private WindowIcon CreateTrayWindowIcon(TrayIconReading? reading)
    {
        if (_settings.TrayIconStyle == TrayIconStyleOptions.Original)
        {
            using var iconStream = AssetLoader.Open(
                new Uri("avares://CodexUsageCompanion/Assets/claude-codex-usage-companion.png"));
            return new WindowIcon(iconStream);
        }

        using var generatedIcon = new MemoryStream(
            TrayIconRenderer.CreateUsageIcon(reading, _settings.TrayIconShape),
            writable: false);
        return new WindowIcon(generatedIcon);
    }

    private void UpdateTrayIconImage()
    {
        if (_trayIcon is null)
        {
            return;
        }

        var style = TrayIconStyleOptions.Normalize(_settings.TrayIconStyle);
        var reading = TrayIconRenderer.Resolve(
            style,
            _lastClaudeUsage,
            _lastCodexUsage,
            _settings);
        var shape = TrayIconShapeOptions.Normalize(_settings.TrayIconShape);
        if (style == _renderedTrayIconStyle &&
            (style == TrayIconStyleOptions.Original ||
             (reading == _renderedTrayReading &&
              shape == _renderedTrayIconShape)))
        {
            return;
        }

        _trayIcon.Icon = CreateTrayWindowIcon(reading);
        _renderedTrayIconStyle = style;
        _renderedTrayReading = reading;
        _renderedTrayIconShape = shape;
    }

    private void DisposeTrayIcon()
    {
        _trayTooltipBridgeTimer?.Stop();
        _trayTooltipBridgeTimer = null;
        if (_trayIcon is null)
        {
            return;
        }

        _trayIcon.IsVisible = false;
        _trayIcon = null;
        _renderedTrayIconStyle = null;
        _renderedTrayReading = null;
        _renderedTrayIconShape = null;
        TrayIcon.SetIcons(this, new TrayIcons());
    }

    private void StartTrayTooltipBridge()
    {
        if (!OperatingSystem.IsLinux() || _trayIcon is null)
        {
            return;
        }

        _trayTooltipBridge.TryInstall(_trayIcon);
        if (_trayTooltipBridgeTimer is not null)
        {
            _trayTooltipBridgeTimer.Interval = TimeSpan.FromSeconds(1);
            return;
        }

        _trayTooltipBridgeTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _trayTooltipBridgeTimer.Tick += (_, _) =>
        {
            if (_trayIcon is null)
            {
                _trayTooltipBridgeTimer?.Stop();
                return;
            }

            _trayTooltipBridgeTimer!.Interval =
                _trayTooltipBridge.TryInstall(_trayIcon)
                    ? TimeSpan.FromSeconds(30)
                    : TimeSpan.FromSeconds(1);
        };
        _trayTooltipBridgeTimer.Start();
    }

    private static void HandleDispatcherUnhandledException(
        object? sender,
        DispatcherUnhandledExceptionEventArgs eventArgs)
    {
        if (!TrayIconExceptionPolicy.ShouldHandle(eventArgs.Exception))
        {
            return;
        }

        eventArgs.Handled = true;
        CompanionLog.Shared.Write(
            "tray",
            "Ignored Avalonia D-Bus tray watcher cancellation during disposal.");
    }

    private void ShowWindow()
    {
        if (_window is null)
        {
            return;
        }

        if (_runtime is not null && !_runtime.InitialRefresh.IsCompleted)
            _ = ShowAfterInitialRefreshAsync(activate: true);
        else
            _window.RestoreAndActivate();
    }

    private void ShowShortcuts()
    {
        if (_window is null)
        {
            return;
        }

        if (_shortcutsWindow is not null)
        {
            _shortcutsWindow.Activate();
            return;
        }

        var dialog = new ShortcutsWindow(_settings, _text);
        dialog.Closed += (_, _) => _shortcutsWindow = null;
        _shortcutsWindow = dialog;
        dialog.Show(_window);
    }

    private async Task ShowSettingsAsync()
    {
        if (_window is null)
        {
            return;
        }

        if (_settingsWindow is not null)
        {
            _settingsWindow.Activate();
            return;
        }

        var dialog = new SettingsWindow(_settings, _text);
        dialog.PositionPreviewRequested += _window.ApplyPosition;
        dialog.AppearancePreviewRequested += _window.ApplyAppearance;
        dialog.ApplyRequested += TryApplySettings;
        dialog.InstallUpdateRequested += (result, progress) => InstallUpdateAsync(result, progress);
        _settingsWindow = dialog;
        try
        {
            var updated = await dialog.ShowDialog<CompanionSettings?>(_window);
            if (updated is null)
            {
                _window.ApplyPosition(_settings.Position);
                _window.ApplyAppearance(_settings.BackgroundColor, _settings.PercentageTimeSpacing, _settings.LabelPercentageSpacing);
                return;
            }

            ApplySettings(updated);
        }
        catch (Exception exception) when (
            exception is IOException or
            UnauthorizedAccessException or
            ArgumentException or
            InvalidOperationException)
        {
            CompanionLog.Shared.Write("settings", exception);
            _window.ApplyPosition(_settings.Position);
            _window.ApplyAppearance(_settings.BackgroundColor, _settings.PercentageTimeSpacing, _settings.LabelPercentageSpacing);
            _window.SetStatus(null, $"Unable to save settings: {exception.Message}");
        }
        finally
        {
            SaveSettingsPage(dialog.SelectedPage);
            dialog.PositionPreviewRequested -= _window.ApplyPosition;
            dialog.AppearancePreviewRequested -= _window.ApplyAppearance;
            dialog.ApplyRequested -= TryApplySettings;
            _settingsWindow = null;
        }
    }

    private void SaveSettingsPage(string page)
    {
        if (_settings.SettingsPage == page)
            return;
        try
        {
            // Save only view state, including after Cancel; unapplied form edits
            // remain discarded. Use the latest settings in case Apply was used.
            _settings = CompanionSettingsStore.Save(_settings with { SettingsPage = page });
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            CompanionLog.Shared.Write("settings-page", exception);
            _window?.SetStatus(null, $"Unable to save the settings page: {exception.Message}");
        }
    }

    private bool TryApplySettings(CompanionSettings settings)
    {
        if (_window is null)
        {
            return false;
        }

        try
        {
            ApplySettings(settings);
            return true;
        }
        catch (Exception exception) when (
            exception is IOException or
            UnauthorizedAccessException or
            ArgumentException or
            InvalidOperationException)
        {
            CompanionLog.Shared.Write("settings-apply", exception);
            _window.SetStatus(null, $"Unable to apply settings: {exception.Message}");
            return false;
        }
    }

    private void ApplySettings(CompanionSettings settings)
    {
        if (WindowPosition.Normalize(settings.Position) == WindowPosition.Custom &&
            (settings.CustomPositionX is null || settings.CustomPositionY is null))
        {
            settings = settings with
            {
                CustomPositionX = _window!.Position.X,
                CustomPositionY = _window.Position.Y
            };
        }

        var normalized = CompanionSettingsStore.Save(settings);
        SetAutostart(normalized.StartOnBoot);
        var autoCheckChanged = _settings.EnableAutoUpdateCheck != normalized.EnableAutoUpdateCheck;
        _settings = normalized;
        if (autoCheckChanged) ConfigureUpdateChecks();
        ApplyTheme(_settings.Theme);
        _text = ResolveText(_settings);
        _window!.ApplySettings(_settings, _text);
        // The shortcuts window renders localized text captured when it opened.
        _shortcutsWindow?.Close();
        _runtime?.UpdateProviders(_settings);
        _runtime?.UpdateRefreshInterval(_settings.RefreshIntervalSeconds);
        UpdateTrayIcon();
    }

    private void HandleCustomPositionChanged(PixelPoint position)
    {
        try
        {
            _settings = CompanionSettingsStore.Save(_settings with
            {
                Position = WindowPosition.Custom,
                CustomPositionX = position.X,
                CustomPositionY = position.Y
            });
        }
        catch (Exception exception) when (
            exception is IOException or
            UnauthorizedAccessException or
            ArgumentException)
        {
            CompanionLog.Shared.Write("window-position", exception);
            _window?.SetStatus(null, $"Unable to save window position: {exception.Message}");
        }
    }

    private void HandleHeaderBadgeRequested(string mode, bool confirmHideBadge)
    {
        _settingsWindow?.SelectHeaderBadge(mode, confirmHideBadge);
        try
        {
            _settings = CompanionSettingsStore.Save(_settings with
            {
                HeaderBadge = mode,
                ConfirmHideBadge = confirmHideBadge
            });
        }
        catch (Exception exception) when (
            exception is IOException or
            UnauthorizedAccessException or
            ArgumentException)
        {
            CompanionLog.Shared.Write("header-badge", exception);
            _window?.SetStatus(null, $"Unable to save header badge: {exception.Message}");
        }
    }

    private void HandleBadgeAverageRequested(string method)
    {
        _settingsWindow?.SelectBadgeAverage(method);
        try
        {
            _settings = CompanionSettingsStore.Save(_settings with { BadgeAverage = method });
            // Tray styles that average limits use the same method.
            UpdateTrayIconImage();
        }
        catch (Exception exception) when (
            exception is IOException or
            UnauthorizedAccessException or
            ArgumentException)
        {
            CompanionLog.Shared.Write("badge-average", exception);
            _window?.SetStatus(null, $"Unable to save badge average: {exception.Message}");
        }
    }

    private void HandleAlwaysOnTopRequested(bool enabled)
    {
        if (_window is null)
        {
            return;
        }

        try
        {
            _settings = CompanionSettingsStore.Save(
                _settings with { AlwaysOnTop = enabled });
            _window.ApplyAlwaysOnTop(_settings.AlwaysOnTop);
            UpdateTrayIcon();
        }
        catch (Exception exception) when (
            exception is IOException or
            UnauthorizedAccessException or
            ArgumentException or
            InvalidOperationException)
        {
            _window.ApplyAlwaysOnTop(_settings.AlwaysOnTop);
            CompanionLog.Shared.Write("window-always-on-top", exception);
            _window.SetStatus(
                null,
                $"Unable to save always-on-top setting: {exception.Message}");
        }
    }

    private void HandleCardHeightChanged(UsageCardKind kind, double height)
    {
        if (_window is null)
        {
            return;
        }

        var updated = kind switch
        {
            UsageCardKind.ClaudeSession => _settings with { ClaudeSessionCardHeight = height },
            UsageCardKind.ClaudeWeekly => _settings with { ClaudeWeeklyCardHeight = height },
            UsageCardKind.CodexFiveHour => _settings with { CodexFiveHourCardHeight = height },
            _ => _settings with { CodexWeeklyCardHeight = height }
        };
        try
        {
            _settings = CompanionSettingsStore.Save(updated);
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            CompanionLog.Shared.Write("card-height", exception);
            _window.SetStatus(null, $"Unable to save card height: {exception.Message}");
        }
    }

    private static void SetAutostart(bool enabled)
    {
        var executablePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(executablePath))
        {
            throw new InvalidOperationException("The application executable path is unavailable.");
        }

        var launchPath = LinuxAutostartManager.ResolveLaunchPath(
            executablePath,
            Environment.GetEnvironmentVariable("SNAP"),
            Environment.GetEnvironmentVariable("SNAP_INSTANCE_NAME"));
        LinuxAutostartManager.SetEnabled(enabled, launchPath);
    }

    private void HandleUsageUpdated(UsageProvider provider, RateLimitState state, DateTimeOffset updatedAt)
    {
        var tracker = provider == UsageProvider.Claude ? _claudeNotificationTracker : _codexNotificationTracker;
        var notifications = tracker.Evaluate(state, updatedAt, _settings);
        if (provider == UsageProvider.Claude)
        {
            _lastClaudeUsage = state;
            _lastClaudeUpdatedAt = updatedAt;
        }
        else
        {
            _lastCodexUsage = state;
            _lastCodexUpdatedAt = updatedAt;
        }

        if (_trayIcon is not null)
        {
            var tooltipText = FormatTrayTooltip();
            _trayTooltipBridge.UpdateText(tooltipText);
            _trayIcon.ToolTipText = tooltipText;
            UpdateTrayIconImage();
            _trayTooltipBridge.Invalidate();
        }

        if (_settings.EnableUsageLogging)
        {
            TryWriteUsageLog(() => _usageUpdateLog.WriteSuccess(
                _settings.UsageLogFilePath,
                _settings.UsageLogFormat,
                provider,
                state,
                updatedAt));
        }

        foreach (var notification in notifications)
        {
            ShowUsageNotification(provider, notification);
        }
    }

    private string FormatTrayTooltip() =>
        _text.FormatTrayTooltip(_lastCodexUsage, _lastCodexUpdatedAt, _lastClaudeUsage, _lastClaudeUpdatedAt);

    private void ShowUsageNotification(UsageProvider provider, UsageNotification notification)
    {
        var weekly = notification.Kind is
            UsageNotificationKind.LowWeeklyUsage or
            UsageNotificationKind.WeeklyUsageReset;
        var reset = notification.Kind is
            UsageNotificationKind.FiveHourUsageReset or
            UsageNotificationKind.WeeklyUsageReset;
        var claude = provider == UsageProvider.Claude;
        _notificationService.Show(
            reset
                ? (claude ? _text.ClaudeUsageResetTitle : _text.UsageResetTitle)
                : (claude ? _text.ClaudeLowUsageAlertTitle : _text.LowUsageAlertTitle),
            reset
                ? _text.FormatResetNotification(
                    weekly,
                    notification.RemainingPercent)
                : _text.FormatLowUsageAlert(
                    weekly,
                    notification.RemainingPercent),
            critical: !reset);
    }

    private void HandleUsageUpdateFailed(UsageProvider provider, string error, DateTimeOffset updatedAt)
    {
        if (_settings.EnableUsageLogging)
        {
            TryWriteUsageLog(() => _usageUpdateLog.WriteFailure(
                _settings.UsageLogFilePath,
                _settings.UsageLogFormat,
                provider,
                error,
                updatedAt));
        }
    }

    private static void TryWriteUsageLog(Action write)
    {
        try
        {
            write();
        }
        catch (Exception exception) when (
            exception is IOException or
            UnauthorizedAccessException or
            ArgumentException or
            InvalidOperationException or
            NotSupportedException)
        {
            CompanionLog.Shared.Write("usage-log", exception);
        }
    }

    private async Task ShutdownAsync()
    {
        if (_shutdownTask is not null)
        {
            await _shutdownTask;
            return;
        }

        if (_desktop is null)
        {
            return;
        }

        _shutdownRequested = true;
        _updateCheckTimer?.Stop();
        _updateCancellation.Cancel();
        _shutdownTask = ShutdownCoreAsync(_desktop);
        await _shutdownTask;
    }

    private async Task ShutdownCoreAsync(IClassicDesktopStyleApplicationLifetime desktop)
    {
        using var watchdog = new ShutdownWatchdog(ForceExitAfterStalledShutdown);
        try
        {
            await ShutdownSequence.RunAsync(
                () =>
                {
                    DisposeTrayIcon();
                    _shortcutsWindow?.Hide();
                    _settingsWindow?.Hide();
                    _window?.Hide();
                },
                async () =>
                {
                    var runtime = _runtime;
                    _runtime = null;
                    if (runtime is null)
                    {
                        return;
                    }

                    runtime.UsageUpdated -= HandleUsageUpdated;
                    runtime.UsageUpdateFailed -= HandleUsageUpdateFailed;
                    await runtime.DisposeAsync();
                },
                () =>
                {
                    Dispatcher.UIThread.UnhandledException -=
                        HandleDispatcherUnhandledException;
                    desktop.Shutdown();
                    return ValueTask.CompletedTask;
                });
        }
        catch (Exception exception)
        {
            CompanionLog.Shared.Write("shutdown", exception);
        }
    }

    private static void ForceExitAfterStalledShutdown()
    {
        CompanionLog.Shared.Write(
            "shutdown",
            "Shutdown did not complete in time; exiting the process.");
        Environment.Exit(0);
    }

    private void ConfigureUpdateChecks()
    {
        _updateCheckTimer?.Stop();
        if (!_settings.EnableAutoUpdateCheck || _shutdownRequested) return;
        if (_updateCheckTimer is null)
        {
            _updateCheckTimer = new DispatcherTimer { Interval = TimeSpan.FromDays(1) };
            _updateCheckTimer.Tick += async (_, _) => await CheckForAppUpdatesAsync();
        }
        _updateCheckTimer.Start();
        _ = CheckForAppUpdatesAsync();
    }

    private async Task CheckForAppUpdatesAsync()
    {
        if (_checkingUpdate || _shutdownRequested || !_settings.EnableAutoUpdateCheck) return;
        _checkingUpdate = true;
        try
        {
            var result = await _updateChecker.CheckAsync(_updateCancellation.Token);
            if (!_shutdownRequested && _settings.EnableAutoUpdateCheck && result.UpdateAvailable &&
                _notifiedUpdateVersion != result.Version)
            {
                _notifiedUpdateVersion = result.Version;
                if (!_settings.EnableAutoInstallUpdates || !await TryAutoInstallUpdateAsync(result))
                {
                    _notificationService.Show("Claude Codex Usage Companion",
                        _text.FormatAppUpdate(result.Version) + "\n" + result.ReleaseUrl, critical: false);
                }
            }
        }
        catch (OperationCanceledException) when (_updateCancellation.IsCancellationRequested) { }
        catch (Exception exception) { CompanionLog.Shared.Write("update-check", exception); }
        finally { _checkingUpdate = false; }
    }

    // Called from the tray menu. Runs even when automatic checks are off, and always reports the result.
    private async Task CheckForAppUpdatesManuallyAsync()
    {
        if (_checkingUpdate || _installingUpdate || _shutdownRequested) return;
        const string title = "Claude Codex Usage Companion";
        AppUpdateResult result;
        _checkingUpdate = true;
        try
        {
            result = await _updateChecker.CheckAsync(_updateCancellation.Token);
        }
        catch (OperationCanceledException) when (_updateCancellation.IsCancellationRequested) { return; }
        catch (Exception exception)
        {
            CompanionLog.Shared.Write("update-check", exception);
            _notificationService.Show(title, _text.UpdateCheckFailed, critical: false);
            return;
        }
        finally { _checkingUpdate = false; }

        if (_shutdownRequested) return;
        if (!result.UpdateAvailable)
        {
            _notificationService.Show(title, _text.AppUpToDate, critical: false);
            return;
        }

        _notifiedUpdateVersion = result.Version;
        if (_updateInstaller.CanInstall(result))
        {
            var accepted = await _notificationService.ShowWithActionAsync(title,
                _text.FormatAppUpdate(result.Version), _text.InstallNowAction, _updateCancellation.Token);
            if (accepted == true && !_shutdownRequested)
                await InstallWithProgressNotificationAsync(result);
            // null means the notification cannot show an action, so fall back to the release link.
            if (accepted is not null) return;
        }
        _notificationService.Show(title,
            _text.FormatAppUpdate(result.Version) + "\n" + result.ReleaseUrl, critical: false);
    }

    // One notification follows the download and install, and then shows the result.
    private async Task InstallWithProgressNotificationAsync(AppUpdateResult result)
    {
        var notification = new UpdateProgressNotification(
            (body, percent, replaceId, final) => _notificationService.ShowProgressAsync(
                "Claude Codex Usage Companion", body, percent, replaceId, final),
            _text.FormatUpdateProgress);
        var error = await InstallUpdateAsync(result, notification, notification);
        if (error is not null)
            await notification.FinishAsync(error + "\n" + result.ReleaseUrl);
    }

    // Returns true when the update was handled, so the plain "update available" notification is not needed.
    private async Task<bool> TryAutoInstallUpdateAsync(AppUpdateResult result)
    {
        if (!_updateInstaller.CanInstall(result)) return false;
        PreparedUpdate prepared;
        try
        {
            prepared = await _updateInstaller.DownloadAsync(result, cancellationToken: _updateCancellation.Token);
        }
        catch (OperationCanceledException) when (_updateCancellation.IsCancellationRequested) { return true; }
        catch (Exception exception)
        {
            CompanionLog.Shared.Write("update-install", exception);
            return false;
        }

        if (_shutdownRequested) return true;
        if (prepared.Kind == InstallKind.Debian)
        {
            // Installing a .deb needs the administrator password, so ask before showing the prompt.
            var accepted = await _notificationService.ShowWithActionAsync("Claude Codex Usage Companion",
                _text.FormatUpdateReadyToInstall(prepared.Version), _text.InstallNowAction, _updateCancellation.Token);
            if (accepted is null) return false;
            if (accepted == false || _shutdownRequested) return true;
        }

        var error = await InstallPreparedUpdateAsync(prepared);
        if (error is not null)
            _notificationService.Show("Claude Codex Usage Companion",
                error + "\n" + result.ReleaseUrl, critical: false);
        return true;
    }

    // Called by Settings. Returns an error message, or null when the update installed and the app is restarting.
    // A notification, when given, shows the "installed" result in place of a separate notification.
    private async Task<string?> InstallUpdateAsync(
        AppUpdateResult result, IProgress<UpdateProgress>? progress, UpdateProgressNotification? notification = null)
    {
        try
        {
            var prepared = await _updateInstaller.DownloadAsync(result, progress, _updateCancellation.Token);
            progress?.Report(new(UpdateStage.Installing));
            return await InstallPreparedUpdateAsync(prepared, notification);
        }
        catch (OperationCanceledException) when (_updateCancellation.IsCancellationRequested) { return null; }
        catch (Exception exception)
        {
            CompanionLog.Shared.Write("update-install", exception);
            return _text.UpdateInstallFailed;
        }
    }

    private async Task<string?> InstallPreparedUpdateAsync(
        PreparedUpdate prepared, UpdateProgressNotification? notification = null)
    {
        if (_shutdownRequested) return null;
        if (_installingUpdate) return _text.InstallingUpdate;
        _installingUpdate = true;
        try
        {
            await _updateInstaller.InstallAsync(prepared, _updateCancellation.Token);
        }
        catch (OperationCanceledException) when (_updateCancellation.IsCancellationRequested) { return null; }
        catch (UpdateInstallException exception) when (exception.Cancelled)
        {
            return _text.UpdateInstallCancelled;
        }
        catch (Exception exception)
        {
            CompanionLog.Shared.Write("update-install", exception);
            return _text.UpdateInstallFailed;
        }
        finally { _installingUpdate = false; }

        CompanionLog.Shared.Write("update-install", $"Installed version {prepared.Version}; restarting.");
        var installed = _text.FormatUpdateInstalled(prepared.Version);
        if (notification is not null) await notification.FinishAsync(installed);
        else _notificationService.Show("Claude Codex Usage Companion", installed, critical: false);
        if (_updateInstaller.TargetPath is { } path) DetachedLauncher.StartAfterExit(path);
        await ShutdownAsync();
        return null;
    }

    private static UiText ResolveText(CompanionSettings settings)
    {
        var language = UiLanguageResolver.Resolve(
            settings.Language,
            System.Globalization.CultureInfo.CurrentUICulture);
        return UiText.For(
            language,
            settings.ResetDateTimeFormat,
            settings.LastUpdatedDateTimeFormat);
    }

    private void ApplyTheme(string theme)
    {
        RequestedThemeVariant = UiThemeOptions.Normalize(theme) switch
        {
            UiThemeOptions.Light => ThemeVariant.Light,
            UiThemeOptions.System => ThemeVariant.Default,
            _ => ThemeVariant.Dark
        };
    }
}
