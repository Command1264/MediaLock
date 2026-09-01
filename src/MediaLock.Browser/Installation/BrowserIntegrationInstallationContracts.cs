using Microsoft.Win32;

namespace MediaLock.Browser.Installation;

public enum BrowserIntegrationInstallationIntent
{
    Ensure,
    RemoveOwned,
}

public enum BrowserIntegrationOwnershipState
{
    Absent,
    OwnedCurrent,
    OwnedStale,
    OwnedDamaged,
    Foreign,
}

public enum BrowserIntegrationInstallationAction
{
    NoChange,
    Installed,
    Repaired,
    Removed,
    Preserved,
}

public sealed record BrowserIntegrationInstallationResult(
    BrowserIntegrationOwnershipState OwnershipState,
    BrowserIntegrationInstallationAction Action);

public sealed record BrowserIntegrationPackageDescriptor
{
    private const string DefaultUninstallRegistryPath =
        @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{f52fcb56-6161-4695-89e7-00ee59069827}_is1";
    private const string ApplicationFileName = "MediaLock.exe";
    private const string BrowserIntegrationDirectoryName = "BrowserIntegration";
    private const string HostFileName = "MediaLock.BrowserHost.exe";
    private const string HostConfigurationFileName = "browser-host.json";
    private const string PackageReceiptFileName = "browser-package.json";
    private const string ManifestFileName = "native-host-manifest.json";

    private BrowserIntegrationPackageDescriptor(string installationRoot)
    {
        InstallationRoot = installationRoot;
        BrowserIntegrationRoot = Path.Combine(installationRoot, BrowserIntegrationDirectoryName);
        ExtensionRoot = Path.Combine(BrowserIntegrationRoot, "Extension");
        HostExecutablePath = Path.Combine(BrowserIntegrationRoot, HostFileName);
        HostConfigurationPath = Path.Combine(BrowserIntegrationRoot, HostConfigurationFileName);
        PackageReceiptPath = Path.Combine(BrowserIntegrationRoot, PackageReceiptFileName);
        NativeMessagingManifestPath = Path.Combine(BrowserIntegrationRoot, ManifestFileName);
    }

    public string InstallationRoot { get; }

    internal string BrowserIntegrationRoot { get; }

    internal string ExtensionRoot { get; }

    internal string HostExecutablePath { get; }

    internal string HostConfigurationPath { get; }

    internal string PackageReceiptPath { get; }

    internal string NativeMessagingManifestPath { get; }

    internal static BrowserIntegrationPackageDescriptor FromInstallationRoot(string installationRoot)
    {
        var canonicalRoot = CanonicalizeInstallationRoot(installationRoot);
        return new BrowserIntegrationPackageDescriptor(canonicalRoot);
    }

    public static BrowserIntegrationPackageDescriptor FromPackageRoot(string packageRoot) =>
        FromInstallationRoot(packageRoot);

    public static BrowserIntegrationPackageDescriptor? TryFromInstalledApplicationRoot(
        string installationRoot) =>
        TryFromInstalledApplicationRoot(
            installationRoot,
            Registry.CurrentUser,
            DefaultUninstallRegistryPath);

    internal static BrowserIntegrationPackageDescriptor? TryFromInstalledApplicationRoot(
        string installationRoot,
        RegistryKey registryHive,
        string uninstallRegistryPath)
    {
        ArgumentNullException.ThrowIfNull(registryHive);
        ArgumentException.ThrowIfNullOrWhiteSpace(uninstallRegistryPath);
        var canonicalRoot = CanonicalizeInstallationRoot(installationRoot);
        if (!File.Exists(Path.Combine(canonicalRoot, ApplicationFileName)))
        {
            return null;
        }

        using var uninstallKey = registryHive.OpenSubKey(uninstallRegistryPath, writable: false);
        if (uninstallKey?.GetValue("InstallLocation") is not string installedLocation ||
            string.IsNullOrWhiteSpace(installedLocation))
        {
            return null;
        }

        string canonicalInstalledLocation;
        try
        {
            canonicalInstalledLocation = CanonicalizeInstallationRoot(installedLocation);
        }
        catch (ArgumentException)
        {
            return null;
        }
        catch (NotSupportedException)
        {
            return null;
        }

        return string.Equals(
                canonicalRoot,
                canonicalInstalledLocation,
                StringComparison.OrdinalIgnoreCase)
            ? new BrowserIntegrationPackageDescriptor(canonicalRoot)
            : null;
    }

    private static string CanonicalizeInstallationRoot(string installationRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(installationRoot);
        if (!Path.IsPathFullyQualified(installationRoot))
        {
            throw new ArgumentException(
                "The Browser Integration installation root must be fully qualified.",
                nameof(installationRoot));
        }

        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(installationRoot));
    }
}

public interface IBrowserIntegrationInstallation
{
    Task<BrowserIntegrationOwnershipState> InspectAsync(
        BrowserIntegrationPackageDescriptor package,
        CancellationToken cancellationToken);

    Task<BrowserIntegrationInstallationResult> ApplyAsync(
        BrowserIntegrationPackageDescriptor package,
        BrowserIntegrationInstallationIntent intent,
        CancellationToken cancellationToken);
}
