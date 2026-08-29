using MediaLock.Browser;
using MediaLock.Browser.Installation;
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

            var exitCode = await App.RunBrowserIntegrationInstallCommandAsync(
                [argument],
                installation,
                installationRoot,
                CancellationToken.None);
            var current = await installation.ApplyAsync(
                BrowserIntegrationPackageDescriptor.FromInstallationRoot(installationRoot),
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

            await App.RunBrowserIntegrationUninstallCleanupAsync(
                installation,
                installationRoot,
                CancellationToken.None);
            var removed = await installation.ApplyAsync(
                package,
                BrowserIntegrationInstallationIntent.RemoveOwned,
                CancellationToken.None);

            Assert.Equal(BrowserIntegrationOwnershipState.Absent, removed.OwnershipState);
            Assert.Equal(BrowserIntegrationInstallationAction.NoChange, removed.Action);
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
    public async Task InputHookStartedDiagnosticFailureIsContained()
    {
        var exception = await Record.ExceptionAsync(async () =>
            await App.TryWriteInputHookStartedDiagnosticAsync(
                new ThrowingDiagnosticLog(),
                enabled: true));

        Assert.Null(exception);
    }

    private sealed class ThrowingDiagnosticLog : IDiagnosticLog
    {
        public ValueTask WriteAsync(
            DiagnosticEvent diagnosticEvent,
            CancellationToken cancellationToken) =>
            ValueTask.FromException(new IOException("diagnostic unavailable"));
    }

    private static Task WriteValidHostConfigurationAsync(string browserRoot) =>
        File.WriteAllTextAsync(
            Path.Combine(browserRoot, "browser-host.json"),
            $$"""
              {
                "extensionId": "{{BrowserMediaAdapterOptions.ProductionExtensionId}}",
                "pipeName": "{{BrowserMediaBridgeServer.DefaultPipeName}}"
              }
              """);
}
