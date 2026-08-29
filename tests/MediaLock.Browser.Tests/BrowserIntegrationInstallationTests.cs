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
            await WriteValidHostConfigurationAsync(browserRoot);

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
            await WriteValidHostConfigurationAsync(browserRoot);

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

    [Fact]
    public async Task EnsureRepairsAMissingManifestOwnedByTheCurrentPackage()
    {
        var registrySubKey = $"Software\\MediaLock.Tests\\{Guid.NewGuid():N}";
        var installationRoot = Path.Combine(
            Path.GetTempPath(),
            $"MediaLock-BrowserInstallationTests-{Guid.NewGuid():N}");

        try
        {
            var browserRoot = Path.Combine(installationRoot, "BrowserIntegration");
            var manifestPath = Path.Combine(browserRoot, "native-host-manifest.json");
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
            File.Delete(manifestPath);

            var repaired = await installation.ApplyAsync(
                package,
                BrowserIntegrationInstallationIntent.Ensure,
                CancellationToken.None);
            var current = await installation.ApplyAsync(
                package,
                BrowserIntegrationInstallationIntent.Ensure,
                CancellationToken.None);

            Assert.Equal(BrowserIntegrationOwnershipState.OwnedCurrent, repaired.OwnershipState);
            Assert.Equal(BrowserIntegrationInstallationAction.Repaired, repaired.Action);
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
    public async Task EnsurePreservesStateWhenThePackageHostIsMissing()
    {
        var registrySubKey = $"Software\\MediaLock.Tests\\{Guid.NewGuid():N}";
        var installationRoot = Path.Combine(
            Path.GetTempPath(),
            $"MediaLock-BrowserInstallationTests-{Guid.NewGuid():N}");

        try
        {
            Directory.CreateDirectory(installationRoot);
            IBrowserIntegrationInstallation installation = new BrowserIntegrationInstallation(
                Registry.CurrentUser,
                registrySubKey);
            var package = BrowserIntegrationPackageDescriptor.FromInstallationRoot(installationRoot);

            var result = await installation.ApplyAsync(
                package,
                BrowserIntegrationInstallationIntent.Ensure,
                CancellationToken.None);

            Assert.Equal(BrowserIntegrationOwnershipState.OwnedDamaged, result.OwnershipState);
            Assert.Equal(BrowserIntegrationInstallationAction.Preserved, result.Action);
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
    public async Task EnsurePreservesStateWhenThePackageHostConfigurationIsMissing()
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

            var result = await installation.ApplyAsync(
                package,
                BrowserIntegrationInstallationIntent.Ensure,
                CancellationToken.None);

            Assert.Equal(BrowserIntegrationOwnershipState.OwnedDamaged, result.OwnershipState);
            Assert.Equal(BrowserIntegrationInstallationAction.Preserved, result.Action);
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
    public async Task RemoveOwnedPreservesARegistrationWithAdditionalForeignState()
    {
        var registrySubKey = $"Software\\MediaLock.Tests\\{Guid.NewGuid():N}";
        var registrationPath =
            $"{registrySubKey}\\com.command1264.medialock.browser";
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
            await WriteValidHostConfigurationAsync(browserRoot);

            IBrowserIntegrationInstallation installation = new BrowserIntegrationInstallation(
                Registry.CurrentUser,
                registrySubKey);
            var package = BrowserIntegrationPackageDescriptor.FromInstallationRoot(installationRoot);
            await installation.ApplyAsync(
                package,
                BrowserIntegrationInstallationIntent.Ensure,
                CancellationToken.None);
            using (var key = Registry.CurrentUser.OpenSubKey(registrationPath, writable: true))
            {
                key!.SetValue("ForeignMarker", "preserve", RegistryValueKind.String);
            }

            var removed = await installation.ApplyAsync(
                package,
                BrowserIntegrationInstallationIntent.RemoveOwned,
                CancellationToken.None);
            var ensured = await installation.ApplyAsync(
                package,
                BrowserIntegrationInstallationIntent.Ensure,
                CancellationToken.None);

            Assert.Equal(BrowserIntegrationOwnershipState.Foreign, removed.OwnershipState);
            Assert.Equal(BrowserIntegrationInstallationAction.Preserved, removed.Action);
            Assert.Equal(BrowserIntegrationOwnershipState.Foreign, ensured.OwnershipState);
            Assert.Equal(BrowserIntegrationInstallationAction.Preserved, ensured.Action);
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
    public async Task EnsureRollsBackTheManifestWhenRegistrationCreationFails()
    {
        var registrySubKey = $"Software\\MediaLock.Tests\\{Guid.NewGuid():N}";
        var installationRoot = Path.Combine(
            Path.GetTempPath(),
            $"MediaLock-BrowserInstallationTests-{Guid.NewGuid():N}");

        try
        {
            Registry.CurrentUser.CreateSubKey(registrySubKey, writable: true).Dispose();
            using var readOnlyRoot = Registry.CurrentUser.OpenSubKey(registrySubKey, writable: false)!;
            var browserRoot = Path.Combine(installationRoot, "BrowserIntegration");
            var manifestPath = Path.Combine(browserRoot, "native-host-manifest.json");
            Directory.CreateDirectory(browserRoot);
            await File.WriteAllBytesAsync(
                Path.Combine(browserRoot, "MediaLock.BrowserHost.exe"),
                [0x4d, 0x5a]);
            await WriteValidHostConfigurationAsync(browserRoot);

            IBrowserIntegrationInstallation installation = new BrowserIntegrationInstallation(
                readOnlyRoot,
                "NativeMessagingHosts");
            var package = BrowserIntegrationPackageDescriptor.FromInstallationRoot(installationRoot);

            await Assert.ThrowsAnyAsync<Exception>(async () =>
                await installation.ApplyAsync(
                    package,
                    BrowserIntegrationInstallationIntent.Ensure,
                    CancellationToken.None));

            Assert.False(File.Exists(manifestPath));
            Assert.Null(readOnlyRoot.OpenSubKey(
                $"NativeMessagingHosts\\{BrowserIntegrationInstallation.NativeMessagingHostName}"));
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
