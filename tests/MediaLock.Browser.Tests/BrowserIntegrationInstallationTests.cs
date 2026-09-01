using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MediaLock.Browser.Installation;
using Microsoft.Win32;
using Xunit;

namespace MediaLock.Browser.Tests;

public sealed class BrowserIntegrationInstallationTests
{
    [Fact]
    public async Task InspectReportsAnAbsentRegistrationWithoutCreatingIt()
    {
        var registrySubKey = $"Software\\MediaLock.Tests\\{Guid.NewGuid():N}";
        try
        {
            IBrowserIntegrationInstallation installation = new BrowserIntegrationInstallation(
                Registry.CurrentUser,
                registrySubKey);
            var package = BrowserIntegrationPackageDescriptor.FromInstallationRoot(
                Path.GetFullPath(Path.Combine(Path.GetTempPath(), $"MediaLock-{Guid.NewGuid():N}")));

            var state = await installation.InspectAsync(package, CancellationToken.None);

            Assert.Equal(BrowserIntegrationOwnershipState.Absent, state);
            Assert.Null(Registry.CurrentUser.OpenSubKey(registrySubKey));
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(registrySubKey, throwOnMissingSubKey: false);
        }
    }

    [Fact]
    public async Task InspectReportsAForeignRegistrationWithoutChangingIt()
    {
        var registrySubKey = $"Software\\MediaLock.Tests\\{Guid.NewGuid():N}";
        var hostSubKey = $"{registrySubKey}\\{BrowserIntegrationInstallation.NativeMessagingHostName}";
        const string foreignManifest = @"C:\Foreign\native-host-manifest.json";
        try
        {
            using (var key = Registry.CurrentUser.CreateSubKey(hostSubKey, writable: true))
            {
                key.SetValue(string.Empty, foreignManifest, RegistryValueKind.String);
            }

            IBrowserIntegrationInstallation installation = new BrowserIntegrationInstallation(
                Registry.CurrentUser,
                registrySubKey);
            var package = BrowserIntegrationPackageDescriptor.FromInstallationRoot(
                Path.GetFullPath(Path.Combine(Path.GetTempPath(), $"MediaLock-{Guid.NewGuid():N}")));

            var state = await installation.InspectAsync(package, CancellationToken.None);

            Assert.Equal(BrowserIntegrationOwnershipState.Foreign, state);
            using var preserved = Registry.CurrentUser.OpenSubKey(hostSubKey, writable: false);
            Assert.Equal(foreignManifest, preserved?.GetValue(string.Empty));
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(registrySubKey, throwOnMissingSubKey: false);
        }
    }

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
    public async Task EnsurePreservesAValidUnrecognizedPackageRegistration()
    {
        var registrySubKey = $"Software\\MediaLock.Tests\\{Guid.NewGuid():N}";
        var copiedRoot = Path.Combine(
            Path.GetTempPath(),
            $"MediaLock-BrowserInstallationTests-{Guid.NewGuid():N}");
        var installedRoot = Path.Combine(
            Path.GetTempPath(),
            $"MediaLock-BrowserInstallationTests-{Guid.NewGuid():N}");

        try
        {
            await WriteValidPackagePayloadAsync(copiedRoot);
            await WriteValidPackagePayloadAsync(installedRoot);
            IBrowserIntegrationInstallation installation = new BrowserIntegrationInstallation(
                Registry.CurrentUser,
                registrySubKey);
            var copiedPackage = BrowserIntegrationPackageDescriptor.FromInstallationRoot(copiedRoot);
            var installedPackage = BrowserIntegrationPackageDescriptor.FromInstallationRoot(installedRoot);
            await installation.ApplyAsync(
                copiedPackage,
                BrowserIntegrationInstallationIntent.Ensure,
                CancellationToken.None);

            var result = await installation.ApplyAsync(
                installedPackage,
                BrowserIntegrationInstallationIntent.Ensure,
                CancellationToken.None);

            Assert.Equal(BrowserIntegrationOwnershipState.Foreign, result.OwnershipState);
            Assert.Equal(BrowserIntegrationInstallationAction.Preserved, result.Action);
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(registrySubKey, throwOnMissingSubKey: false);
            if (Directory.Exists(copiedRoot))
            {
                Directory.Delete(copiedRoot, recursive: true);
            }

            if (Directory.Exists(installedRoot))
            {
                Directory.Delete(installedRoot, recursive: true);
            }
        }
    }

    [Fact]
    public async Task EnsureRejectsABrowserIntegrationReparsePointWithoutTouchingItsTarget()
    {
        var registrySubKey = $"Software\\MediaLock.Tests\\{Guid.NewGuid():N}";
        var installationRoot = Path.Combine(
            Path.GetTempPath(),
            $"MediaLock-BrowserInstallationTests-{Guid.NewGuid():N}");
        var outsideRoot = Path.Combine(
            Path.GetTempPath(),
            $"MediaLock-BrowserInstallationOutside-{Guid.NewGuid():N}");
        var browserLink = Path.Combine(installationRoot, "BrowserIntegration");

        try
        {
            Directory.CreateDirectory(installationRoot);
            await WriteValidPackagePayloadAsync(outsideRoot);
            var outsideBrowserRoot = Path.Combine(outsideRoot, "BrowserIntegration");
            try
            {
                Directory.CreateSymbolicLink(browserLink, outsideBrowserRoot);
            }
            catch (UnauthorizedAccessException)
            {
                return;
            }

            var markerPath = Path.Combine(outsideBrowserRoot, "outside-marker.txt");
            await File.WriteAllTextAsync(markerPath, "preserve");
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
            Assert.True(File.Exists(markerPath));
            Assert.False(File.Exists(Path.Combine(outsideBrowserRoot, "native-host-manifest.json")));
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(registrySubKey, throwOnMissingSubKey: false);
            if (Directory.Exists(browserLink))
            {
                Directory.Delete(browserLink);
            }

            if (Directory.Exists(installationRoot))
            {
                Directory.Delete(installationRoot, recursive: true);
            }

            if (Directory.Exists(outsideRoot))
            {
                Directory.Delete(outsideRoot, recursive: true);
            }
        }
    }

    [Fact]
    public async Task RemoveOwnedRestoresRegistrationWhenManifestRemovalFails()
    {
        var registrySubKey = $"Software\\MediaLock.Tests\\{Guid.NewGuid():N}";
        var installationRoot = Path.Combine(
            Path.GetTempPath(),
            $"MediaLock-BrowserInstallationTests-{Guid.NewGuid():N}");

        try
        {
            await WriteValidPackagePayloadAsync(installationRoot);
            IBrowserIntegrationInstallation installation = new BrowserIntegrationInstallation(
                Registry.CurrentUser,
                registrySubKey);
            var package = BrowserIntegrationPackageDescriptor.FromInstallationRoot(installationRoot);
            await installation.ApplyAsync(
                package,
                BrowserIntegrationInstallationIntent.Ensure,
                CancellationToken.None);

            await using (var manifestLock = new FileStream(
                package.NativeMessagingManifestPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read))
            {
                await Assert.ThrowsAsync<IOException>(async () =>
                    await installation.ApplyAsync(
                        package,
                        BrowserIntegrationInstallationIntent.RemoveOwned,
                        CancellationToken.None));
            }

            var current = await installation.ApplyAsync(
                package,
                BrowserIntegrationInstallationIntent.Ensure,
                CancellationToken.None);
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
    public async Task EnsurePreservesRegistrationWhenTheOwnedPayloadHashChanges()
    {
        var registrySubKey = $"Software\\MediaLock.Tests\\{Guid.NewGuid():N}";
        var installationRoot = Path.Combine(
            Path.GetTempPath(),
            $"MediaLock-BrowserInstallationTests-{Guid.NewGuid():N}");

        try
        {
            var browserRoot = Path.Combine(installationRoot, "BrowserIntegration");
            var hostPath = Path.Combine(browserRoot, "MediaLock.BrowserHost.exe");
            Directory.CreateDirectory(browserRoot);
            await File.WriteAllBytesAsync(hostPath, [0x4d, 0x5a]);
            await WriteValidHostConfigurationAsync(browserRoot);
            IBrowserIntegrationInstallation installation = new BrowserIntegrationInstallation(
                Registry.CurrentUser,
                registrySubKey);
            var package = BrowserIntegrationPackageDescriptor.FromInstallationRoot(installationRoot);
            await installation.ApplyAsync(
                package,
                BrowserIntegrationInstallationIntent.Ensure,
                CancellationToken.None);
            await File.AppendAllTextAsync(hostPath, "tampered");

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

    [Fact]
    public async Task EnsureReplacesARecognizedStaleInstalledPackageOnce()
    {
        var registrySubKey = $"Software\\MediaLock.Tests\\{Guid.NewGuid():N}";
        var oldInstallationRoot = Path.Combine(
            Path.GetTempPath(),
            $"MediaLock-BrowserInstallationTests-{Guid.NewGuid():N}");
        var newInstallationRoot = Path.Combine(
            Path.GetTempPath(),
            $"MediaLock-BrowserInstallationTests-{Guid.NewGuid():N}");

        try
        {
            await WriteValidPackagePayloadAsync(oldInstallationRoot);
            await WriteValidPackagePayloadAsync(newInstallationRoot);
            IBrowserIntegrationInstallation installation = new BrowserIntegrationInstallation(
                Registry.CurrentUser,
                registrySubKey,
                candidate => string.Equals(
                    candidate.InstallationRoot,
                    Path.GetFullPath(oldInstallationRoot),
                    StringComparison.Ordinal));
            var oldPackage = BrowserIntegrationPackageDescriptor.FromInstallationRoot(oldInstallationRoot);
            var newPackage = BrowserIntegrationPackageDescriptor.FromInstallationRoot(newInstallationRoot);
            await installation.ApplyAsync(
                oldPackage,
                BrowserIntegrationInstallationIntent.Ensure,
                CancellationToken.None);

            var upgraded = await installation.ApplyAsync(
                newPackage,
                BrowserIntegrationInstallationIntent.Ensure,
                CancellationToken.None);
            var current = await installation.ApplyAsync(
                newPackage,
                BrowserIntegrationInstallationIntent.Ensure,
                CancellationToken.None);

            Assert.Equal(BrowserIntegrationOwnershipState.OwnedStale, upgraded.OwnershipState);
            Assert.Equal(BrowserIntegrationInstallationAction.Repaired, upgraded.Action);
            Assert.Equal(BrowserIntegrationOwnershipState.OwnedCurrent, current.OwnershipState);
            Assert.Equal(BrowserIntegrationInstallationAction.NoChange, current.Action);
            Assert.False(File.Exists(oldPackage.NativeMessagingManifestPath));
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(registrySubKey, throwOnMissingSubKey: false);
            if (Directory.Exists(oldInstallationRoot))
            {
                Directory.Delete(oldInstallationRoot, recursive: true);
            }

            if (Directory.Exists(newInstallationRoot))
            {
                Directory.Delete(newInstallationRoot, recursive: true);
            }
        }
    }

    [Fact]
    public async Task EnsurePreservesADevelopmentRegistrationWithoutAnOwnershipReceipt()
    {
        var registrySubKey = $"Software\\MediaLock.Tests\\{Guid.NewGuid():N}";
        var developmentRoot = Path.Combine(
            Path.GetTempPath(),
            $"MediaLock-BrowserInstallationTests-{Guid.NewGuid():N}");
        var installedRoot = Path.Combine(
            Path.GetTempPath(),
            $"MediaLock-BrowserInstallationTests-{Guid.NewGuid():N}");

        try
        {
            await WriteValidPackagePayloadAsync(developmentRoot);
            await WriteValidPackagePayloadAsync(installedRoot);
            IBrowserIntegrationInstallation installation = new BrowserIntegrationInstallation(
                Registry.CurrentUser,
                registrySubKey);
            var developmentPackage = BrowserIntegrationPackageDescriptor.FromInstallationRoot(developmentRoot);
            var installedPackage = BrowserIntegrationPackageDescriptor.FromInstallationRoot(installedRoot);
            await installation.ApplyAsync(
                developmentPackage,
                BrowserIntegrationInstallationIntent.Ensure,
                CancellationToken.None);
            File.Delete(Path.Combine(
                developmentRoot,
                "BrowserIntegration",
                "browser-package.json"));

            var result = await installation.ApplyAsync(
                installedPackage,
                BrowserIntegrationInstallationIntent.Ensure,
                CancellationToken.None);

            Assert.Equal(BrowserIntegrationOwnershipState.Foreign, result.OwnershipState);
            Assert.Equal(BrowserIntegrationInstallationAction.Preserved, result.Action);
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(registrySubKey, throwOnMissingSubKey: false);
            if (Directory.Exists(developmentRoot))
            {
                Directory.Delete(developmentRoot, recursive: true);
            }

            if (Directory.Exists(installedRoot))
            {
                Directory.Delete(installedRoot, recursive: true);
            }
        }
    }

    private static async Task WriteValidPackagePayloadAsync(string installationRoot)
    {
        var browserRoot = Path.Combine(installationRoot, "BrowserIntegration");
        Directory.CreateDirectory(browserRoot);
        await File.WriteAllBytesAsync(
            Path.Combine(browserRoot, "MediaLock.BrowserHost.exe"),
            [0x4d, 0x5a]);
        await WriteValidHostConfigurationAsync(browserRoot);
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
