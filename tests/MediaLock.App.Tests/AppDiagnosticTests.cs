using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MediaLock.Browser;
using MediaLock.Browser.Installation;
using MediaLock.Application;
using MediaLock.Core.Diagnostics;
using Microsoft.Win32;
using Xunit;

namespace MediaLock.App.Tests;

public sealed class AppDiagnosticTests
{
    [Theory]
    [InlineData("--uninstall-cleanup")]
    [InlineData("--UNINSTALL-CLEANUP")]
    public void UninstallCleanupCommandIsHandledBeforeDesktopStartup(string argument)
    {
        Assert.True(App.IsUninstallCleanupCommand([argument]));
        Assert.False(App.IsUninstallCleanupCommand(["--startup"]));
    }

    [Theory]
    [InlineData("--install-browser-integration")]
    [InlineData("--INSTALL-BROWSER-INTEGRATION")]
    public async Task BrowserIntegrationInstallCommandRunsBeforeDesktopStartup(string argument)
    {
        var registrySubKey = $"Software\\MediaLock.Tests\\{Guid.NewGuid():N}";
        var installationRoot = Path.Combine(
            Path.GetTempPath(),
            $"MediaLock-AppBrowserInstallationTests-{Guid.NewGuid():N}");

        try
        {
            var browserRoot = Path.Combine(installationRoot, "BrowserIntegration");
            Directory.CreateDirectory(browserRoot);
            await File.WriteAllBytesAsync(
                Path.Combine(browserRoot, "MediaLock.BrowserHost.exe"),
                [0x4d, 0x5a]);
            await WriteValidHostConfigurationAsync(browserRoot);
            IBrowserIntegrationInstallation installation = new BrowserIntegrationInstallation(
                Registry.CurrentUser,
                registrySubKey);
            var package = BrowserIntegrationPackageDescriptor.FromInstallationRoot(installationRoot);

            var exitCode = await App.RunBrowserIntegrationInstallCommandAsync(
                [argument],
                installation,
                package,
                CancellationToken.None);
            var current = await installation.ApplyAsync(
                package,
                BrowserIntegrationInstallationIntent.Ensure,
                CancellationToken.None);

            Assert.Equal(0, exitCode);
            Assert.Equal(BrowserIntegrationOwnershipState.OwnedCurrent, current.OwnershipState);
            Assert.Equal(BrowserIntegrationInstallationAction.NoChange, current.Action);
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(registrySubKey, throwOnMissingSubKey: false);
            if (Directory.Exists(installationRoot))
            {
                Directory.Delete(installationRoot, recursive: true);
            }
        }
    }

    [Fact]
    public async Task BrowserIntegrationInstallCommandAcceptsARepairedStaleOwner()
    {
        var package = BrowserIntegrationPackageDescriptor.FromInstallationRoot(
            Path.GetFullPath(Path.Combine(Path.GetTempPath(), $"MediaLock-{Guid.NewGuid():N}")));
        IBrowserIntegrationInstallation installation = new ResultBrowserIntegrationInstallation(
            BrowserIntegrationOwnershipState.OwnedStale,
            BrowserIntegrationInstallationAction.Repaired);

        var exitCode = await App.RunBrowserIntegrationInstallCommandAsync(
            ["--install-browser-integration"],
            installation,
            package,
            CancellationToken.None);

        Assert.Equal(0, exitCode);
    }

    [Theory]
    [InlineData("--check-browser-integration")]
    [InlineData("--CHECK-BROWSER-INTEGRATION")]
    public void BrowserIntegrationPreflightCommandIsHandledBeforeDesktopStartup(string argument)
    {
        Assert.True(App.IsBrowserIntegrationPreflightCommand([argument]));
        Assert.False(App.IsBrowserIntegrationPreflightCommand(["--startup"]));
    }

    [Fact]
    public void BrowserIntegrationPreflightRootFollowsTheCommand()
    {
        var expectedRoot = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "Media Lock"));

        var found = App.TryGetBrowserIntegrationPreflightRoot(
            ["--check-browser-integration", expectedRoot],
            out var actualRoot);

        Assert.True(found);
        Assert.Equal(expectedRoot, actualRoot);
    }

    [Fact]
    public void BrowserIntegrationPreflightRootRejectsAMissingValue()
    {
        var found = App.TryGetBrowserIntegrationPreflightRoot(
            ["--check-browser-integration"],
            out var actualRoot);

        Assert.False(found);
        Assert.Empty(actualRoot);
    }

    [Theory]
    [InlineData(BrowserIntegrationOwnershipState.Absent, 0)]
    [InlineData(BrowserIntegrationOwnershipState.OwnedCurrent, 0)]
    [InlineData(BrowserIntegrationOwnershipState.OwnedStale, 0)]
    [InlineData(BrowserIntegrationOwnershipState.Foreign, App.BrowserIntegrationConflictExitCode)]
    [InlineData(BrowserIntegrationOwnershipState.OwnedDamaged, App.BrowserIntegrationDamagedExitCode)]
    public async Task BrowserIntegrationPreflightReturnsStableNonMutatingResult(
        BrowserIntegrationOwnershipState state,
        int expectedExitCode)
    {
        var package = BrowserIntegrationPackageDescriptor.FromInstallationRoot(
            Path.GetFullPath(Path.Combine(Path.GetTempPath(), $"MediaLock-{Guid.NewGuid():N}")));
        var installation = new ResultBrowserIntegrationInstallation(state);

        var exitCode = await App.RunBrowserIntegrationPreflightCommandAsync(
            ["--check-browser-integration"],
            installation,
            package,
            CancellationToken.None);

        Assert.Equal(expectedExitCode, exitCode);
        Assert.Equal(1, installation.InspectCallCount);
        Assert.Equal(0, installation.ApplyCallCount);
    }

    [Theory]
    [InlineData(BrowserIntegrationOwnershipState.Foreign, App.BrowserIntegrationConflictExitCode)]
    [InlineData(BrowserIntegrationOwnershipState.OwnedDamaged, App.BrowserIntegrationDamagedExitCode)]
    [InlineData(BrowserIntegrationOwnershipState.Absent, App.BrowserIntegrationFailedExitCode)]
    public async Task BrowserIntegrationInstallCommandReturnsStableFailureCode(
        BrowserIntegrationOwnershipState state,
        int expectedExitCode)
    {
        var package = BrowserIntegrationPackageDescriptor.FromInstallationRoot(
            Path.GetFullPath(Path.Combine(Path.GetTempPath(), $"MediaLock-{Guid.NewGuid():N}")));

        var exitCode = await App.RunBrowserIntegrationInstallCommandAsync(
            ["--install-browser-integration"],
            new ResultBrowserIntegrationInstallation(state),
            package,
            CancellationToken.None);

        Assert.Equal(expectedExitCode, exitCode);
    }

    [Fact]
    public async Task UninstallCleanupRemovesTheOwnedBrowserIntegrationRegistration()
    {
        var registrySubKey = $"Software\\MediaLock.Tests\\{Guid.NewGuid():N}";
        var installationRoot = Path.Combine(
            Path.GetTempPath(),
            $"MediaLock-AppBrowserInstallationTests-{Guid.NewGuid():N}");

        try
        {
            var browserRoot = Path.Combine(installationRoot, "BrowserIntegration");
            Directory.CreateDirectory(browserRoot);
            await File.WriteAllBytesAsync(
                Path.Combine(browserRoot, "MediaLock.BrowserHost.exe"),
                [0x4d, 0x5a]);
            await WriteValidHostConfigurationAsync(browserRoot);
            IBrowserIntegrationInstallation installation = new BrowserIntegrationInstallation(
                Registry.CurrentUser,
                registrySubKey);
            var package = BrowserIntegrationPackageDescriptor.FromInstallationRoot(installationRoot);
            await installation.ApplyAsync(
                package,
                BrowserIntegrationInstallationIntent.Ensure,
                CancellationToken.None);

            var exitCode = await App.RunBrowserIntegrationUninstallCleanupAsync(
                installation,
                package,
                CancellationToken.None);
            var removed = await installation.ApplyAsync(
                package,
                BrowserIntegrationInstallationIntent.RemoveOwned,
                CancellationToken.None);

            Assert.Equal(BrowserIntegrationOwnershipState.Absent, removed.OwnershipState);
            Assert.Equal(BrowserIntegrationInstallationAction.NoChange, removed.Action);
            Assert.Equal(0, exitCode);
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(registrySubKey, throwOnMissingSubKey: false);
            if (Directory.Exists(installationRoot))
            {
                Directory.Delete(installationRoot, recursive: true);
            }
        }
    }

    [Theory]
    [InlineData(BrowserIntegrationOwnershipState.Foreign, App.BrowserIntegrationConflictExitCode)]
    [InlineData(BrowserIntegrationOwnershipState.OwnedDamaged, App.BrowserIntegrationDamagedExitCode)]
    public async Task BrowserIntegrationUninstallCleanupReturnsStablePreservationCode(
        BrowserIntegrationOwnershipState state,
        int expectedExitCode)
    {
        var package = BrowserIntegrationPackageDescriptor.FromInstallationRoot(
            Path.GetFullPath(Path.Combine(Path.GetTempPath(), $"MediaLock-{Guid.NewGuid():N}")));

        var exitCode = await App.RunBrowserIntegrationUninstallCleanupAsync(
            new ResultBrowserIntegrationInstallation(state),
            package,
            CancellationToken.None);

        Assert.Equal(expectedExitCode, exitCode);
    }

    [Fact]
    public async Task InputHookStartedDiagnosticFailureIsContained()
    {
        var exception = await Record.ExceptionAsync(async () =>
            await App.TryWriteInputHookStartedDiagnosticAsync(
                new ThrowingDiagnosticLog(),
                enabled: true));

        Assert.Null(exception);
    }

    [Fact]
    public async Task InstalledBrowserIntegrationStartupRepairIsContained()
    {
        var package = BrowserIntegrationPackageDescriptor.FromInstallationRoot(
            Path.GetFullPath(Path.Combine(Path.GetTempPath(), $"MediaLock-{Guid.NewGuid():N}")));
        var installation = new ThrowingBrowserIntegrationInstallation();

        MediaLockProblem? problem = null;
        var exception = await Record.ExceptionAsync(async () =>
            problem = await App.TryRepairInstalledBrowserIntegrationAsync(
                installation,
                package,
                CancellationToken.None));

        Assert.Null(exception);
        Assert.Equal(1, installation.CallCount);
        Assert.Equal(MediaLockProblemId.BrowserIntegrationRegistrationFailed, problem?.Id);
    }

    [Fact]
    public async Task InstalledBrowserIntegrationStartupRepairCancellationIsContained()
    {
        var package = BrowserIntegrationPackageDescriptor.FromInstallationRoot(
            Path.GetFullPath(Path.Combine(Path.GetTempPath(), $"MediaLock-{Guid.NewGuid():N}")));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var problem = await App.TryRepairInstalledBrowserIntegrationAsync(
            new CancelingBrowserIntegrationInstallation(),
            package,
            cancellation.Token);

        Assert.Equal(MediaLockProblemId.BrowserIntegrationRegistrationFailed, problem?.Id);
    }

    [Fact]
    public async Task PortableStartupDoesNotAttemptBrowserIntegrationRepair()
    {
        var installation = new ThrowingBrowserIntegrationInstallation();

        var problem = await App.TryRepairInstalledBrowserIntegrationAsync(
            installation,
            package: null,
            CancellationToken.None);

        Assert.Equal(0, installation.CallCount);
        Assert.Null(problem);
    }

    [Theory]
    [InlineData(
        BrowserIntegrationOwnershipState.Foreign,
        MediaLockProblemId.BrowserIntegrationRegistrationConflict)]
    [InlineData(
        BrowserIntegrationOwnershipState.OwnedDamaged,
        MediaLockProblemId.BrowserIntegrationPayloadDamaged)]
    public async Task InstalledBrowserIntegrationStartupRepairMapsOwnershipProblems(
        BrowserIntegrationOwnershipState ownershipState,
        MediaLockProblemId expectedProblemId)
    {
        var package = BrowserIntegrationPackageDescriptor.FromInstallationRoot(
            Path.GetFullPath(Path.Combine(Path.GetTempPath(), $"MediaLock-{Guid.NewGuid():N}")));
        var installation = new ResultBrowserIntegrationInstallation(ownershipState);

        var problem = await App.TryRepairInstalledBrowserIntegrationAsync(
            installation,
            package,
            CancellationToken.None);

        Assert.Equal(expectedProblemId, problem?.Id);
    }

    private sealed class ThrowingDiagnosticLog : IDiagnosticLog
    {
        public ValueTask WriteAsync(
            DiagnosticEvent diagnosticEvent,
            CancellationToken cancellationToken) =>
            ValueTask.FromException(new IOException("diagnostic unavailable"));
    }

    private sealed class ThrowingBrowserIntegrationInstallation : IBrowserIntegrationInstallation
    {
        public int CallCount { get; private set; }

        public Task<BrowserIntegrationInstallationResult> ApplyAsync(
            BrowserIntegrationPackageDescriptor package,
            BrowserIntegrationInstallationIntent intent,
            CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.FromException<BrowserIntegrationInstallationResult>(
                new IOException("Browser Integration registration is unavailable."));
        }

        public Task<BrowserIntegrationOwnershipState> InspectAsync(
            BrowserIntegrationPackageDescriptor package,
            CancellationToken cancellationToken) =>
            Task.FromException<BrowserIntegrationOwnershipState>(
                new IOException("Browser Integration inspection is unavailable."));
    }

    private sealed class ResultBrowserIntegrationInstallation(
        BrowserIntegrationOwnershipState ownershipState,
        BrowserIntegrationInstallationAction action = BrowserIntegrationInstallationAction.Preserved) :
        IBrowserIntegrationInstallation
    {
        public int ApplyCallCount { get; private set; }

        public int InspectCallCount { get; private set; }

        public Task<BrowserIntegrationInstallationResult> ApplyAsync(
            BrowserIntegrationPackageDescriptor package,
            BrowserIntegrationInstallationIntent intent,
            CancellationToken cancellationToken)
        {
            ApplyCallCount++;
            return Task.FromResult(new BrowserIntegrationInstallationResult(
                ownershipState,
                action));
        }

        public Task<BrowserIntegrationOwnershipState> InspectAsync(
            BrowserIntegrationPackageDescriptor package,
            CancellationToken cancellationToken)
        {
            InspectCallCount++;
            return Task.FromResult(ownershipState);
        }
    }

    private sealed class CancelingBrowserIntegrationInstallation : IBrowserIntegrationInstallation
    {
        public Task<BrowserIntegrationInstallationResult> ApplyAsync(
            BrowserIntegrationPackageDescriptor package,
            BrowserIntegrationInstallationIntent intent,
            CancellationToken cancellationToken) =>
            Task.FromCanceled<BrowserIntegrationInstallationResult>(cancellationToken);

        public Task<BrowserIntegrationOwnershipState> InspectAsync(
            BrowserIntegrationPackageDescriptor package,
            CancellationToken cancellationToken) =>
            Task.FromCanceled<BrowserIntegrationOwnershipState>(cancellationToken);
    }

    private static async Task WriteValidHostConfigurationAsync(string browserRoot)
    {
        var configurationPath = Path.Combine(browserRoot, "browser-host.json");
        await File.WriteAllTextAsync(
            configurationPath,
            $$"""
              {
                "extensionId": "{{BrowserMediaAdapterOptions.ProductionExtensionId}}",
                "pipeName": "{{BrowserMediaBridgeServer.DefaultPipeName}}"
              }
              """);
        var extensionRoot = Path.Combine(browserRoot, "Extension");
        Directory.CreateDirectory(extensionRoot);
        var extensionPath = Path.Combine(extensionRoot, "manifest.json");
        await File.WriteAllTextAsync(extensionPath, "{}");
        var extensionFileHash = HashFile(extensionPath);
        var extensionHash = Convert.ToHexString(SHA256.HashData(
            Encoding.UTF8.GetBytes($"manifest.json:{extensionFileHash}"))).ToLowerInvariant();
        await File.WriteAllTextAsync(
            Path.Combine(browserRoot, "browser-package.json"),
            JsonSerializer.Serialize(new
            {
                schemaVersion = 1,
                product = "Media Lock Browser Integration",
                appId = "f52fcb56-6161-4695-89e7-00ee59069827",
                version = "0.4.0-rc.1",
                sourceCommit = new string('a', 40),
                extensionId = BrowserMediaAdapterOptions.ProductionExtensionId,
                hostSha256 = HashFile(Path.Combine(browserRoot, "MediaLock.BrowserHost.exe")),
                configurationSha256 = HashFile(configurationPath),
                extensionFileCount = 1,
                extensionSha256 = extensionHash,
            }));
    }

    private static string HashFile(string path) =>
        Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
}
