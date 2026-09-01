using System.Windows;
using System.ComponentModel;
using MediaLock.App.Tray;
using MediaLock.App.ViewModels;
using MediaLock.Core.Lifecycle;
using MediaLock.Core.Routing;
using MediaLock.Windows.Lifecycle;
using MediaLock.Windows.Persistence;
using MediaLock.Windows.Startup;
using MediaLock.Windows.Gsmtc;
using MediaLock.Windows.Diagnostics;
using MediaLock.App.Localization;
using MediaLock.App.Presentation;
using MediaLock.App.Theming;
using MediaLock.Application;
using MediaLock.Core.Configuration;
using MediaLock.Core.Diagnostics;
using MediaLock.Core.Input;
using MediaLock.Core.Media;
using MediaLock.Windows.Input;
using MediaLock.Windows;
using MediaLock.Browser;
using MediaLock.Browser.Installation;
using Microsoft.Win32;

namespace MediaLock.App;

public partial class App : System.Windows.Application
{
    internal const int BrowserIntegrationConflictExitCode = 13;
    internal const int BrowserIntegrationDamagedExitCode = 14;
    internal const int BrowserIntegrationFailedExitCode = 15;

    private MediaLock.Application.MediaLockApplication? mediaApplication;
    private MainWindowViewModel? mainWindowViewModel;
    private TrayViewModel? trayViewModel;
    private TrayIconHost? trayIconHost;
    private NamedPipeInstanceCoordinator? instanceCoordinator;
    private Window? mainWindow;
    private SettingsWindow? settingsWindow;
    private bool explicitExit;
    private bool shutdownStarted;
    private bool hideAnimationRunning;
    private JsonLinesDiagnosticLog? diagnosticLog;
    private SystemLifecycle? systemLifecycle;
    private MediaInputCoordinator? mediaInputCoordinator;
    private string activeThemePreference = UiThemePreference.System;
    private bool systemThemeSubscribed;
    private bool mediaInputFaultReported;
    private readonly object sourceMetadataDiagnosticGate = new();
    private readonly HashSet<Task> sourceMetadataDiagnosticTasks = [];
    private BrowserMediaBridgeServer? browserMediaBridgeServer;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (IsBrowserIntegrationPreflightCommand(e.Args))
        {
            try
            {
                if (!TryGetBrowserIntegrationPreflightRoot(e.Args, out var preflightRoot))
                {
                    Shutdown(BrowserIntegrationFailedExitCode);
                    return;
                }

                var package = BrowserIntegrationPackageDescriptor.FromPackageRoot(preflightRoot);
                var exitCode = await RunBrowserIntegrationPreflightCommandAsync(
                    e.Args,
                    new BrowserIntegrationInstallation(),
                    package,
                    CancellationToken.None);
                Shutdown(exitCode);
            }
            catch (Exception exception)
            {
                BoundedDiagnosticTrace.WriteFailure(
                    "app.browser_integration_preflight",
                    exception);
                Shutdown(BrowserIntegrationFailedExitCode);
            }

            return;
        }

        if (IsBrowserIntegrationInstallCommand(e.Args))
        {
            try
            {
                var package = BrowserIntegrationPackageDescriptor.FromPackageRoot(
                    AppContext.BaseDirectory);
                var exitCode = await RunBrowserIntegrationInstallCommandAsync(
                    e.Args,
                    new BrowserIntegrationInstallation(),
                    package,
                    CancellationToken.None);
                Shutdown(exitCode);
            }
            catch (Exception exception)
            {
                BoundedDiagnosticTrace.WriteFailure(
                    "app.browser_integration_install",
                    exception);
                Shutdown(BrowserIntegrationFailedExitCode);
            }

            return;
        }

        if (IsUninstallCleanupCommand(e.Args))
        {
            try
            {
                await new RegistryLoginStartupManager().RemoveIfOwnedAsync(
                    CancellationToken.None);
                var package = BrowserIntegrationPackageDescriptor.TryFromInstalledApplicationRoot(
                    AppContext.BaseDirectory);
                if (package is not null)
                {
                    var browserCleanupExitCode = await RunBrowserIntegrationUninstallCleanupAsync(
                        new BrowserIntegrationInstallation(),
                        package,
                        CancellationToken.None);
                    if (browserCleanupExitCode != 0)
                    {
                        Shutdown(browserCleanupExitCode);
                        return;
                    }
                }
                Shutdown();
            }
            catch (Exception exception)
            {
                BoundedDiagnosticTrace.WriteFailure("app.uninstall_cleanup", exception);
                Shutdown(1);
            }

            return;
        }

        UiText.Apply(UiLanguagePreference.System);
        ApplyTheme(UiThemePreference.System);

        try
        {
            instanceCoordinator = new NamedPipeInstanceCoordinator();
            instanceCoordinator.ActivationRequested += OnActivationRequested;
            var instance = await instanceCoordinator.StartAsync(CancellationToken.None);
            if (instance != InstanceStartResult.Primary)
            {
                await instanceCoordinator.DisposeAsync();
                instanceCoordinator = null;
                Shutdown();
                return;
            }

            using var browserIntegrationRepairCancellation =
                new CancellationTokenSource(TimeSpan.FromSeconds(2));
            var browserIntegrationStartupRepair = Task.Run(
                () => TryRepairInstalledBrowserIntegrationAsync(
                    new BrowserIntegrationInstallation(),
                    BrowserIntegrationPackageDescriptor.TryFromInstalledApplicationRoot(
                        AppContext.BaseDirectory),
                    browserIntegrationRepairCancellation.Token));

            systemLifecycle = new SystemLifecycle();
            var gsmtcAdapter = new GsmtcMediaAdapter(systemLifecycle);
            var browserAdapter = new BrowserMediaAdapter(
                new BrowserMediaAdapterOptions(
                    BrowserMediaAdapterOptions.ProductionExtensionId));
            browserMediaBridgeServer = new BrowserMediaBridgeServer(browserAdapter);
            browserMediaBridgeServer.Start();
            var adapter = new CompositeMediaTargetAdapter(
                new MediaTargetAdapterRegistration(
                    MediaTargetProviderId.Gsmtc,
                    gsmtcAdapter,
                    gsmtcAdapter),
                new MediaTargetAdapterRegistration(
                    MediaTargetProviderId.Browser,
                    browserAdapter,
                    browserAdapter));
            var router = new MediaRouter(adapter);
            diagnosticLog = new JsonLinesDiagnosticLog();
            mediaApplication = new MediaLock.Application.MediaLockApplication(
                adapter,
                router,
                new JsonSettingsRepository(),
                new RegistryLoginStartupManager(),
                new JsonRuntimeStateRepository(),
                diagnosticLog,
                systemLifecycle,
                mediaTargetAuthorizationController: adapter);
            await mediaApplication.StartAsync(CancellationToken.None);
            var browserIntegrationStartupProblem =
                await browserIntegrationStartupRepair;
            if (browserIntegrationStartupProblem is not null)
            {
                await mediaApplication.ReportProblemAsync(
                    browserIntegrationStartupProblem,
                    CancellationToken.None);
            }
            UiText.Apply(mediaApplication.State.Settings.Desktop!.Language);
            ApplyTheme(mediaApplication.State.Settings.Desktop.Theme);
            MediaLockProblem? mediaInputStartupProblem = null;
            mediaInputCoordinator = new MediaInputCoordinator(
                mediaApplication,
                new LowLevelMediaKeyInputSource(),
                diagnosticLog);
            mediaInputCoordinator.Faulted += OnMediaInputFaulted;
            try
            {
                await mediaInputCoordinator.StartAsync(CancellationToken.None);
            }
            catch (Exception exception)
            {
                mediaInputStartupProblem = AppProblemFactory.Create(
                    AppFailureKind.MediaInputStartup,
                    exception);
                await RecordProblemAsync(
                    "input.hook.start_failed",
                    mediaInputStartupProblem);
                mediaInputCoordinator.Faulted -= OnMediaInputFaulted;
                await mediaInputCoordinator.DisposeAsync();
                mediaInputCoordinator = null;
            }
            if (mediaInputCoordinator is not null)
            {
                await TryWriteInputHookStartedDiagnosticAsync(
                    diagnosticLog,
                    mediaApplication.State.Settings.Desktop.InterceptMediaKeys);
            }
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
            systemThemeSubscribed = true;
            mainWindowViewModel = new MainWindowViewModel(
                mediaApplication,
                SynchronizationContext.Current,
                ShowSettingsWindow,
                CloseSettingsWindow,
                UiText.Apply,
                ApplyTheme,
                environmentInfoProvider: new WindowsAppEnvironmentInfoProvider(),
                desktopSupportActions: new DesktopSupportActions(),
                isMediaInputRunning: () => mediaInputCoordinator?.IsRunning == true,
                playbackStateLockFeedback: new SystemPlaybackStateLockFeedback(),
                sourceApplicationMetadataResolver:
                    new WindowsSourceApplicationMetadataResolver(
                        QueueSourceMetadataDiagnostic));
            var window = new MainWindow(mainWindowViewModel);
            mainWindow = window;
            MainWindow = window;
            window.Closing += OnMainWindowClosing;
            window.Closed += OnMainWindowClosed;
            trayViewModel = new TrayViewModel(
                mediaApplication,
                ShowMainWindow,
                ExitApplication,
                SynchronizationContext.Current,
                ShowSettingsWindow);
            trayIconHost = new TrayIconHost(trayViewModel);
            if (!e.Args.Contains("--startup", StringComparer.OrdinalIgnoreCase))
            {
                ShowMainWindow();
            }

            if (mediaInputStartupProblem is not null)
            {
                System.Windows.MessageBox.Show(
                    window,
                    ProblemPresentation.Describe(mediaInputStartupProblem),
                    UiText.Get("App_MediaInputErrorTitle"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }
        catch (Exception exception)
        {
            var problem = AppProblemFactory.Create(AppFailureKind.Startup, exception);
            await RecordProblemAsync("app.startup.failed", problem);
            try
            {
                await ShutdownAsync();
            }
            catch (Exception cleanupException)
            {
                await RecordProblemAsync(
                    "app.startup.cleanup_failed",
                    AppProblemFactory.Create(AppFailureKind.Shutdown, cleanupException));
            }

            System.Windows.MessageBox.Show(
                ProblemPresentation.Describe(problem),
                UiText.Get("App_StartupErrorTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    internal static bool IsUninstallCleanupCommand(IReadOnlyList<string> arguments) =>
        arguments.Contains("--uninstall-cleanup", StringComparer.OrdinalIgnoreCase);

    internal static bool IsBrowserIntegrationInstallCommand(IReadOnlyList<string> arguments) =>
        arguments.Contains("--install-browser-integration", StringComparer.OrdinalIgnoreCase);

    internal static bool IsBrowserIntegrationPreflightCommand(IReadOnlyList<string> arguments) =>
        arguments.Contains("--check-browser-integration", StringComparer.OrdinalIgnoreCase);

    internal static bool TryGetBrowserIntegrationPreflightRoot(
        IReadOnlyList<string> arguments,
        out string installationRoot)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        for (var index = 0; index < arguments.Count; index++)
        {
            if (!string.Equals(
                    arguments[index],
                    "--check-browser-integration",
                    StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (index + 1 < arguments.Count &&
                !string.IsNullOrWhiteSpace(arguments[index + 1]))
            {
                installationRoot = arguments[index + 1];
                return true;
            }

            break;
        }

        installationRoot = string.Empty;
        return false;
    }

    internal static async Task<int> RunBrowserIntegrationPreflightCommandAsync(
        IReadOnlyList<string> arguments,
        IBrowserIntegrationInstallation installation,
        BrowserIntegrationPackageDescriptor package,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(installation);
        ArgumentNullException.ThrowIfNull(package);
        if (!IsBrowserIntegrationPreflightCommand(arguments))
        {
            throw new ArgumentException(
                "The Browser Integration preflight command was not supplied.",
                nameof(arguments));
        }

        var ownershipState = await installation.InspectAsync(package, cancellationToken);
        return ownershipState switch
        {
            BrowserIntegrationOwnershipState.Foreign => BrowserIntegrationConflictExitCode,
            BrowserIntegrationOwnershipState.OwnedDamaged => BrowserIntegrationDamagedExitCode,
            _ => 0,
        };
    }

    internal static async Task<int> RunBrowserIntegrationInstallCommandAsync(
        IReadOnlyList<string> arguments,
        IBrowserIntegrationInstallation installation,
        BrowserIntegrationPackageDescriptor package,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(installation);
        ArgumentNullException.ThrowIfNull(package);
        if (!IsBrowserIntegrationInstallCommand(arguments))
        {
            throw new ArgumentException(
                "The Browser Integration install command was not supplied.",
                nameof(arguments));
        }

        var result = await installation.ApplyAsync(
            package,
            BrowserIntegrationInstallationIntent.Ensure,
            cancellationToken);
        return (result.OwnershipState, result.Action) switch
        {
            (BrowserIntegrationOwnershipState.OwnedCurrent,
                BrowserIntegrationInstallationAction.NoChange or
                BrowserIntegrationInstallationAction.Installed or
                BrowserIntegrationInstallationAction.Repaired) => 0,
            (BrowserIntegrationOwnershipState.OwnedStale,
                BrowserIntegrationInstallationAction.Repaired) => 0,
            (BrowserIntegrationOwnershipState.Foreign, _) =>
                BrowserIntegrationConflictExitCode,
            (BrowserIntegrationOwnershipState.OwnedDamaged, _) =>
                BrowserIntegrationDamagedExitCode,
            _ => BrowserIntegrationFailedExitCode,
        };
    }

    internal static async Task<int> RunBrowserIntegrationUninstallCleanupAsync(
        IBrowserIntegrationInstallation installation,
        BrowserIntegrationPackageDescriptor package,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(installation);
        ArgumentNullException.ThrowIfNull(package);
        var result = await installation.ApplyAsync(
            package,
            BrowserIntegrationInstallationIntent.RemoveOwned,
            cancellationToken);
        return (result.OwnershipState, result.Action) switch
        {
            (BrowserIntegrationOwnershipState.Absent,
                BrowserIntegrationInstallationAction.NoChange or
                BrowserIntegrationInstallationAction.Removed) => 0,
            (BrowserIntegrationOwnershipState.Foreign, _) =>
                BrowserIntegrationConflictExitCode,
            (BrowserIntegrationOwnershipState.OwnedDamaged, _) =>
                BrowserIntegrationDamagedExitCode,
            _ => BrowserIntegrationFailedExitCode,
        };
    }

    internal static async Task<MediaLockProblem?> TryRepairInstalledBrowserIntegrationAsync(
        IBrowserIntegrationInstallation installation,
        BrowserIntegrationPackageDescriptor? package,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(installation);
        if (package is null)
        {
            return null;
        }

        try
        {
            var result = await installation.ApplyAsync(
                package,
                BrowserIntegrationInstallationIntent.Ensure,
                cancellationToken);
            return result.OwnershipState switch
            {
                BrowserIntegrationOwnershipState.Foreign => MediaLockProblem.Warning(
                    MediaLockProblemId.BrowserIntegrationRegistrationConflict),
                BrowserIntegrationOwnershipState.OwnedDamaged => MediaLockProblem.Error(
                    MediaLockProblemId.BrowserIntegrationPayloadDamaged),
                _ => null,
            };
        }
        catch (Exception exception)
        {
            BoundedDiagnosticTrace.WriteFailure(
                "app.browser_integration_startup_repair",
                exception);
            return MediaLockProblem.Error(
                MediaLockProblemId.BrowserIntegrationRegistrationFailed,
                exception);
        }
    }

    private void OnMainWindowClosing(object? sender, CancelEventArgs e)
    {
        if (!explicitExit &&
            mediaApplication?.State.Settings.Desktop?.CloseToTray == true)
        {
            e.Cancel = true;
            settingsWindow?.Hide();
            if (mainWindow is not null && !hideAnimationRunning)
            {
                hideAnimationRunning = true;
                WindowAnimations.HideWithFade(
                    mainWindow,
                    () => hideAnimationRunning = false);
            }
        }
    }

    private async void OnMainWindowClosed(object? sender, EventArgs e)
    {
        if (sender is Window window)
        {
            window.Closing -= OnMainWindowClosing;
            window.Closed -= OnMainWindowClosed;
        }

        try
        {
            await ShutdownAsync();
        }
        catch (Exception exception)
        {
            var problem = AppProblemFactory.Create(AppFailureKind.Shutdown, exception);
            await RecordProblemAsync("app.shutdown.failed", problem);
            System.Windows.MessageBox.Show(
                ProblemPresentation.Describe(problem),
                UiText.Get("App_ShutdownErrorTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            Shutdown();
        }
    }

    private void ShowMainWindow()
    {
        if (mainWindow is null)
        {
            return;
        }

        if (hideAnimationRunning)
        {
            hideAnimationRunning = false;
            WindowAnimations.ShowWithFade(mainWindow);
        }
        else if (!mainWindow.IsVisible)
        {
            WindowAnimations.ShowWithFade(mainWindow);
        }

        if (mainWindow.WindowState == WindowState.Minimized)
        {
            mainWindow.WindowState = WindowState.Normal;
        }

        mainWindow.Activate();
    }

    private void ShowSettingsWindow()
    {
        if (mainWindowViewModel is null)
        {
            return;
        }

        ShowMainWindow();

        if (settingsWindow is not null)
        {
            settingsWindow.Activate();
            return;
        }

        var window = new SettingsWindow(mainWindowViewModel.Settings)
        {
            Owner = mainWindow,
        };
        settingsWindow = window;
        window.Closed += OnSettingsWindowClosed;
        try
        {
            WindowAnimations.ShowDialogWithFade(window);
        }
        finally
        {
            if (ReferenceEquals(settingsWindow, window))
            {
                window.Closed -= OnSettingsWindowClosed;
                settingsWindow = null;
            }

            if (!shutdownStarted)
            {
                ShowMainWindow();
            }
        }
    }

    private void OnSettingsWindowClosed(object? sender, EventArgs e)
    {
        if (sender is SettingsWindow window)
        {
            window.Closed -= OnSettingsWindowClosed;
        }

        settingsWindow = null;
    }

    private void CloseSettingsWindow() => settingsWindow?.Close();

    private void ExitApplication()
    {
        explicitExit = true;
        mainWindow?.Close();
    }

    private void OnActivationRequested(object? sender, EventArgs e) =>
        Dispatcher.InvokeAsync(ShowMainWindow);

    private void ApplyTheme(string preference)
    {
        activeThemePreference = preference;
        UiTheme.Apply(this, preference);
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs args)
    {
        if (activeThemePreference != UiThemePreference.System)
        {
            return;
        }

        Dispatcher.InvokeAsync(() => UiTheme.Apply(this, activeThemePreference));
    }

    private async void OnMediaInputFaulted(
        object? sender,
        MediaInputSourceFaultedEventArgs args)
    {
        if (shutdownStarted)
        {
            return;
        }

        try
        {
            var problem = AppProblemFactory.Create(
                AppFailureKind.MediaInputStopped,
                args.Exception);
            await RecordProblemAsync(
                "input.hook.faulted",
                problem);
            await Dispatcher.InvokeAsync(() =>
            {
                if (mediaInputFaultReported || shutdownStarted)
                {
                    return;
                }

                mediaInputFaultReported = true;
                System.Windows.MessageBox.Show(
                    mainWindow,
                    ProblemPresentation.Describe(problem),
                    UiText.Get("App_MediaInputErrorTitle"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            });
        }
        catch (Exception exception)
        {
            BoundedDiagnosticTrace.WriteFailure("input.hook.fault_handler", exception);
        }
    }

    private async ValueTask RecordProblemAsync(
        string name,
        MediaLockProblem problem)
    {
        if (mediaApplication is not null)
        {
            await mediaApplication.ReportProblemAsync(problem, CancellationToken.None);
            return;
        }

        if (diagnosticLog is null)
        {
            return;
        }

        try
        {
            await diagnosticLog.WriteAsync(
                new DiagnosticEvent(
                    name,
                    new Dictionary<string, string>
                    {
                        ["exceptionType"] = problem.ExceptionType ?? "Unknown",
                    },
                    problem.Code),
                CancellationToken.None);
        }
        catch (Exception diagnosticException)
        {
            BoundedDiagnosticTrace.WriteFailure(
                "problem.diagnostic_write",
                diagnosticException,
                problem.Code);
        }
    }

    private void QueueSourceMetadataDiagnostic(DiagnosticEvent diagnosticEvent)
    {
        ArgumentNullException.ThrowIfNull(diagnosticEvent);
        Task diagnosticTask;
        lock (sourceMetadataDiagnosticGate)
        {
            if (shutdownStarted)
            {
                return;
            }

            diagnosticTask = Task.Run(async () =>
            {
                try
                {
                    if (diagnosticLog is not null)
                    {
                        await diagnosticLog.WriteAsync(
                            diagnosticEvent,
                            CancellationToken.None).ConfigureAwait(false);
                    }
                }
                catch (Exception exception) when (exception is not OutOfMemoryException)
                {
                    var exceptionType = exception.GetType().FullName ?? exception.GetType().Name;
                    System.Diagnostics.Trace.TraceError(
                        $"Source metadata diagnostic write failed: {exceptionType}.");
                }
            });
            sourceMetadataDiagnosticTasks.Add(diagnosticTask);
        }

        _ = diagnosticTask.ContinueWith(
            completedTask =>
            {
                lock (sourceMetadataDiagnosticGate)
                {
                    sourceMetadataDiagnosticTasks.Remove(completedTask);
                }
            },
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    internal static async ValueTask TryWriteInputHookStartedDiagnosticAsync(
        IDiagnosticLog diagnosticLog,
        bool enabled)
    {
        ArgumentNullException.ThrowIfNull(diagnosticLog);
        try
        {
            await diagnosticLog.WriteAsync(
                new DiagnosticEvent(
                    "input.hook.started",
                    new Dictionary<string, string>
                    {
                        ["enabled"] = enabled.ToString(),
                    }),
                CancellationToken.None);
        }
        catch (Exception exception)
        {
            BoundedDiagnosticTrace.WriteFailure("settings.startup_sync_diagnostic", exception);
        }
    }

    private async ValueTask ShutdownAsync()
    {
        lock (sourceMetadataDiagnosticGate)
        {
            if (shutdownStarted)
            {
                return;
            }

            shutdownStarted = true;
        }
        if (systemThemeSubscribed)
        {
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            systemThemeSubscribed = false;
        }
        var failures = new List<Exception>();
        if (mediaInputCoordinator is not null)
        {
            mediaInputCoordinator.Faulted -= OnMediaInputFaulted;
            try
            {
                await mediaInputCoordinator.DisposeAsync();
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }

            mediaInputCoordinator = null;
        }

        try
        {
            trayIconHost?.Dispose();
        }
        catch (Exception exception)
        {
            failures.Add(exception);
        }

        trayIconHost = null;
        try
        {
            trayViewModel?.Dispose();
        }
        catch (Exception exception)
        {
            failures.Add(exception);
        }

        trayViewModel = null;
        if (settingsWindow is not null)
        {
            try
            {
                settingsWindow.Closed -= OnSettingsWindowClosed;
                settingsWindow.Close();
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }

            settingsWindow = null;
        }

        try
        {
            mainWindowViewModel?.Dispose();
        }
        catch (Exception exception)
        {
            failures.Add(exception);
        }

        mainWindowViewModel = null;
        mainWindow = null;

        if (browserMediaBridgeServer is not null)
        {
            try
            {
                await browserMediaBridgeServer.DisposeAsync();
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }

            browserMediaBridgeServer = null;
        }

        if (mediaApplication is not null)
        {
            try
            {
                await mediaApplication.DisposeAsync();
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }

            mediaApplication = null;
        }

        if (diagnosticLog is not null)
        {
            try
            {
                Task[] pendingSourceMetadataDiagnostics;
                lock (sourceMetadataDiagnosticGate)
                {
                    pendingSourceMetadataDiagnostics =
                        sourceMetadataDiagnosticTasks.ToArray();
                }

                await Task.WhenAll(pendingSourceMetadataDiagnostics);
                await diagnosticLog.DisposeAsync();
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }

            diagnosticLog = null;
        }

        try
        {
            systemLifecycle?.Dispose();
        }
        catch (Exception exception)
        {
            failures.Add(exception);
        }

        systemLifecycle = null;

        if (instanceCoordinator is not null)
        {
            instanceCoordinator.ActivationRequested -= OnActivationRequested;
            try
            {
                await instanceCoordinator.DisposeAsync();
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }

            instanceCoordinator = null;
        }

        if (failures.Count > 0)
        {
            throw new AggregateException(UiText.Get("App_ShutdownAggregate"), failures);
        }
    }
}
