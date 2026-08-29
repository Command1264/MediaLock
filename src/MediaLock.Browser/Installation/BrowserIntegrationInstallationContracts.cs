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
    private const string BrowserIntegrationDirectoryName = "BrowserIntegration";
    private const string HostFileName = "MediaLock.BrowserHost.exe";
    private const string HostConfigurationFileName = "browser-host.json";
    private const string ManifestFileName = "native-host-manifest.json";

    private BrowserIntegrationPackageDescriptor(string installationRoot)
    {
        InstallationRoot = installationRoot;
        BrowserIntegrationRoot = Path.Combine(installationRoot, BrowserIntegrationDirectoryName);
        HostExecutablePath = Path.Combine(BrowserIntegrationRoot, HostFileName);
        HostConfigurationPath = Path.Combine(BrowserIntegrationRoot, HostConfigurationFileName);
        NativeMessagingManifestPath = Path.Combine(BrowserIntegrationRoot, ManifestFileName);
    }

    public string InstallationRoot { get; }

    internal string BrowserIntegrationRoot { get; }

    internal string HostExecutablePath { get; }

    internal string HostConfigurationPath { get; }

    internal string NativeMessagingManifestPath { get; }

    public static BrowserIntegrationPackageDescriptor FromInstallationRoot(string installationRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(installationRoot);
        if (!Path.IsPathFullyQualified(installationRoot))
        {
            throw new ArgumentException(
                "The Browser Integration installation root must be fully qualified.",
                nameof(installationRoot));
        }

        var canonicalRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(installationRoot));
        return new BrowserIntegrationPackageDescriptor(canonicalRoot);
    }
}

public interface IBrowserIntegrationInstallation
{
    Task<BrowserIntegrationInstallationResult> ApplyAsync(
        BrowserIntegrationPackageDescriptor package,
        BrowserIntegrationInstallationIntent intent,
        CancellationToken cancellationToken);
}
