using MediaLock.Browser.Installation;
using Microsoft.Win32;
using Xunit;

namespace MediaLock.Browser.Tests;

public sealed class BrowserIntegrationInstallationTests
{
    [Fact]
    public async Task EnsureCreatesOneCurrentRegistrationWhenPackageIsAbsent()
    {
        var registrySubKey = $"Software\\MediaLock.Tests\\{Guid.NewGuid():N}";
        var installationRoot = Path.Combine(
            Path.GetTempPath(),
            $"MediaLock-BrowserInstallationTests-{Guid.NewGuid():N}");

        try
        {
            var browserRoot = Path.Combine(installationRoot, "BrowserIntegration");
            Directory.CreateDirectory(browserRoot);
            await File.WriteAllBytesAsync(
                Path.Combine(browserRoot, "MediaLock.BrowserHost.exe"),
                [0x4d, 0x5a]);

            IBrowserIntegrationInstallation installation = new BrowserIntegrationInstallation(
                Registry.CurrentUser,
                registrySubKey);
            var package = BrowserIntegrationPackageDescriptor.FromInstallationRoot(installationRoot);

            var first = await installation.ApplyAsync(
                package,
                BrowserIntegrationInstallationIntent.Ensure,
                CancellationToken.None);
            var second = await installation.ApplyAsync(
                package,
                BrowserIntegrationInstallationIntent.Ensure,
                CancellationToken.None);

            Assert.Equal(BrowserIntegrationOwnershipState.OwnedCurrent, first.OwnershipState);
            Assert.Equal(BrowserIntegrationInstallationAction.Installed, first.Action);
            Assert.Equal(BrowserIntegrationOwnershipState.OwnedCurrent, second.OwnershipState);
            Assert.Equal(BrowserIntegrationInstallationAction.NoChange, second.Action);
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
    public async Task RemoveOwnedDeletesOnlyTheCurrentPackageRegistration()
    {
        var registrySubKey = $"Software\\MediaLock.Tests\\{Guid.NewGuid():N}";
        var installationRoot = Path.Combine(
            Path.GetTempPath(),
            $"MediaLock-BrowserInstallationTests-{Guid.NewGuid():N}");

        try
        {
            var browserRoot = Path.Combine(installationRoot, "BrowserIntegration");
            Directory.CreateDirectory(browserRoot);
            await File.WriteAllBytesAsync(
                Path.Combine(browserRoot, "MediaLock.BrowserHost.exe"),
                [0x4d, 0x5a]);

            IBrowserIntegrationInstallation installation = new BrowserIntegrationInstallation(
                Registry.CurrentUser,
                registrySubKey);
            var package = BrowserIntegrationPackageDescriptor.FromInstallationRoot(installationRoot);
            await installation.ApplyAsync(
                package,
                BrowserIntegrationInstallationIntent.Ensure,
                CancellationToken.None);

            var first = await installation.ApplyAsync(
                package,
                BrowserIntegrationInstallationIntent.RemoveOwned,
                CancellationToken.None);
            var second = await installation.ApplyAsync(
                package,
                BrowserIntegrationInstallationIntent.RemoveOwned,
                CancellationToken.None);

            Assert.Equal(BrowserIntegrationOwnershipState.Absent, first.OwnershipState);
            Assert.Equal(BrowserIntegrationInstallationAction.Removed, first.Action);
            Assert.Equal(BrowserIntegrationOwnershipState.Absent, second.OwnershipState);
            Assert.Equal(BrowserIntegrationInstallationAction.NoChange, second.Action);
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
}
