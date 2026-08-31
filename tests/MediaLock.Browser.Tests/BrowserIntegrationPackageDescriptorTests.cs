using MediaLock.Browser.Installation;
using Microsoft.Win32;
using Xunit;

namespace MediaLock.Browser.Tests;

public sealed class BrowserIntegrationPackageDescriptorTests
{
    [Fact]
    public void MissingInstalledOwnerDoesNotQualifyAPackageRoot()
    {
        var uninstallSubKey = $"Software\\MediaLock.Tests\\{Guid.NewGuid():N}";
        var installationRoot = CreateInstallationRoot();

        try
        {
            var descriptor = BrowserIntegrationPackageDescriptor.TryFromInstalledApplicationRoot(
                installationRoot,
                Registry.CurrentUser,
                uninstallSubKey);

            Assert.Null(descriptor);
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(uninstallSubKey, throwOnMissingSubKey: false);
            Directory.Delete(installationRoot, recursive: true);
        }
    }

    [Fact]
    public void ExactCurrentUserInstallLocationQualifiesAPackageRoot()
    {
        var uninstallSubKey = $"Software\\MediaLock.Tests\\{Guid.NewGuid():N}";
        var installationRoot = CreateInstallationRoot();

        try
        {
            using (var key = Registry.CurrentUser.CreateSubKey(uninstallSubKey, writable: true))
            {
                key.SetValue(
                    "InstallLocation",
                    installationRoot + Path.DirectorySeparatorChar,
                    RegistryValueKind.String);
            }

            var descriptor = BrowserIntegrationPackageDescriptor.TryFromInstalledApplicationRoot(
                installationRoot,
                Registry.CurrentUser,
                uninstallSubKey);

            Assert.NotNull(descriptor);
            Assert.Equal(
                Path.TrimEndingDirectorySeparator(Path.GetFullPath(installationRoot)),
                descriptor.InstallationRoot);
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(uninstallSubKey, throwOnMissingSubKey: false);
            Directory.Delete(installationRoot, recursive: true);
        }
    }

    [Fact]
    public void APortableCopyAtAnotherRootDoesNotQualify()
    {
        var uninstallSubKey = $"Software\\MediaLock.Tests\\{Guid.NewGuid():N}";
        var installedRoot = CreateInstallationRoot();
        var portableRoot = CreateInstallationRoot();

        try
        {
            using (var key = Registry.CurrentUser.CreateSubKey(uninstallSubKey, writable: true))
            {
                key.SetValue("InstallLocation", installedRoot, RegistryValueKind.String);
            }

            var descriptor = BrowserIntegrationPackageDescriptor.TryFromInstalledApplicationRoot(
                portableRoot,
                Registry.CurrentUser,
                uninstallSubKey);

            Assert.Null(descriptor);
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(uninstallSubKey, throwOnMissingSubKey: false);
            Directory.Delete(installedRoot, recursive: true);
            Directory.Delete(portableRoot, recursive: true);
        }
    }

    [Theory]
    [InlineData("relative-install-root")]
    [InlineData(".\\escaped-install-root")]
    public void RelativeOrEscapedRelativeApplicationRootIsRejected(string applicationRoot)
    {
        Assert.Throws<ArgumentException>(() =>
            BrowserIntegrationPackageDescriptor.TryFromInstalledApplicationRoot(
                applicationRoot,
                Registry.CurrentUser,
                $"Software\\MediaLock.Tests\\{Guid.NewGuid():N}"));
    }

    [Fact]
    public void MalformedInstalledOwnerPathDoesNotQualify()
    {
        var uninstallSubKey = $"Software\\MediaLock.Tests\\{Guid.NewGuid():N}";
        var installationRoot = CreateInstallationRoot();
        try
        {
            using (var key = Registry.CurrentUser.CreateSubKey(uninstallSubKey, writable: true))
            {
                key.SetValue("InstallLocation", "not-a-fully-qualified-path", RegistryValueKind.String);
            }

            var descriptor = BrowserIntegrationPackageDescriptor.TryFromInstalledApplicationRoot(
                installationRoot,
                Registry.CurrentUser,
                uninstallSubKey);

            Assert.Null(descriptor);
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(uninstallSubKey, throwOnMissingSubKey: false);
            Directory.Delete(installationRoot, recursive: true);
        }
    }

    [Fact]
    public void CanonicalEscapedOwnerPathQualifiesTheExactRoot()
    {
        var uninstallSubKey = $"Software\\MediaLock.Tests\\{Guid.NewGuid():N}";
        var installationRoot = CreateInstallationRoot();
        try
        {
            var escapedRoot = Path.Combine(installationRoot, "unused", "..");
            using (var key = Registry.CurrentUser.CreateSubKey(uninstallSubKey, writable: true))
            {
                key.SetValue("InstallLocation", escapedRoot, RegistryValueKind.String);
            }

            var descriptor = BrowserIntegrationPackageDescriptor.TryFromInstalledApplicationRoot(
                installationRoot.ToUpperInvariant(),
                Registry.CurrentUser,
                uninstallSubKey);

            Assert.NotNull(descriptor);
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(uninstallSubKey, throwOnMissingSubKey: false);
            Directory.Delete(installationRoot, recursive: true);
        }
    }

    private static string CreateInstallationRoot()
    {
        var installationRoot = Path.Combine(
            Path.GetTempPath(),
            $"MediaLock-InstalledDescriptorTests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(installationRoot);
        File.WriteAllBytes(Path.Combine(installationRoot, "MediaLock.exe"), [0x4d, 0x5a]);
        return installationRoot;
    }
}
