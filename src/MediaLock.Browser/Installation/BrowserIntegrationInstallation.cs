using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace MediaLock.Browser.Installation;

public sealed class BrowserIntegrationInstallation : IBrowserIntegrationInstallation
{
    internal const string NativeMessagingHostName = "com.command1264.medialock.browser";

    private const string DefaultRegistryRoot = @"Software\Google\Chrome\NativeMessagingHosts";
    private static readonly JsonSerializerOptions ManifestSerializerOptions = new()
    {
        WriteIndented = true,
    };

    private readonly RegistryKey registryHive;
    private readonly string registryRoot;
    private readonly Func<BrowserIntegrationPackageDescriptor, bool> recognizesPredecessor;

    public BrowserIntegrationInstallation()
        : this(Registry.CurrentUser, DefaultRegistryRoot)
    {
    }

    internal BrowserIntegrationInstallation(RegistryKey registryHive, string registryRoot)
        : this(registryHive, registryRoot, static _ => false)
    {
    }

    internal BrowserIntegrationInstallation(
        RegistryKey registryHive,
        string registryRoot,
        Func<BrowserIntegrationPackageDescriptor, bool> recognizesPredecessor)
    {
        this.registryHive = registryHive ?? throw new ArgumentNullException(nameof(registryHive));
        ArgumentException.ThrowIfNullOrWhiteSpace(registryRoot);
        this.registryRoot = registryRoot;
        this.recognizesPredecessor = recognizesPredecessor ??
            throw new ArgumentNullException(nameof(recognizesPredecessor));
    }

    public Task<BrowserIntegrationOwnershipState> InspectAsync(
        BrowserIntegrationPackageDescriptor package,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(package);
        cancellationToken.ThrowIfCancellationRequested();

        if (!IsPackagePathSafe(package))
        {
            return Task.FromResult(BrowserIntegrationOwnershipState.OwnedDamaged);
        }

        var registryPath = $@"{registryRoot}\{NativeMessagingHostName}";
        var registration = ReadRegistration(registryPath);
        if (!registration.Exists)
        {
            return Task.FromResult(BrowserIntegrationOwnershipState.Absent);
        }

        if (!registration.HasExactValueShape)
        {
            return Task.FromResult(BrowserIntegrationOwnershipState.Foreign);
        }

        if (string.Equals(
                registration.ManifestPath,
                package.NativeMessagingManifestPath,
                StringComparison.Ordinal))
        {
            return Task.FromResult(BrowserIntegrationOwnershipState.OwnedCurrent);
        }

        return Task.FromResult(TryResolveOwnedPackage(
            registration.ManifestPath,
            recognizesPredecessor,
            cancellationToken,
            out _)
                ? BrowserIntegrationOwnershipState.OwnedStale
                : BrowserIntegrationOwnershipState.Foreign);
    }

    public Task<BrowserIntegrationInstallationResult> ApplyAsync(
        BrowserIntegrationPackageDescriptor package,
        BrowserIntegrationInstallationIntent intent,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(package);
        cancellationToken.ThrowIfCancellationRequested();

        if (!IsPackagePathSafe(package))
        {
            return Task.FromResult(new BrowserIntegrationInstallationResult(
                BrowserIntegrationOwnershipState.OwnedDamaged,
                BrowserIntegrationInstallationAction.Preserved));
        }

        var expectedManifest = CreateManifest(package.HostExecutablePath);
        var registryPath = $@"{registryRoot}\{NativeMessagingHostName}";
        var registration = ReadRegistration(registryPath);

        return intent switch
        {
            BrowserIntegrationInstallationIntent.Ensure => Task.FromResult(Ensure(
                package,
                registryPath,
                registration,
                expectedManifest,
                cancellationToken)),
            BrowserIntegrationInstallationIntent.RemoveOwned => Task.FromResult(RemoveOwned(
                package,
                registryPath,
                registration,
                expectedManifest)),
            _ => throw new ArgumentOutOfRangeException(nameof(intent), intent, null),
        };
    }

    private static bool IsPackagePathSafe(BrowserIntegrationPackageDescriptor package)
    {
        try
        {
            if (IsReparsePoint(package.InstallationRoot))
            {
                return false;
            }

            if (!Directory.Exists(package.BrowserIntegrationRoot))
            {
                return true;
            }

            var pending = new Stack<DirectoryInfo>();
            pending.Push(new DirectoryInfo(package.BrowserIntegrationRoot));
            while (pending.Count > 0)
            {
                var directory = pending.Pop();
                if (IsReparsePoint(directory.FullName))
                {
                    return false;
                }

                foreach (var entry in directory.EnumerateFileSystemInfos())
                {
                    if ((entry.Attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        return false;
                    }

                    if (entry is DirectoryInfo childDirectory)
                    {
                        pending.Push(childDirectory);
                    }
                }
            }

            return true;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static bool IsReparsePoint(string path) =>
        File.Exists(path) || Directory.Exists(path)
            ? (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0
            : false;

    private BrowserIntegrationInstallationResult Ensure(
        BrowserIntegrationPackageDescriptor package,
        string registryPath,
        RegistrationSnapshot registration,
        string expectedManifest,
        CancellationToken cancellationToken)
    {
        if (registration.Exists && !registration.HasExactValueShape)
        {
            return new BrowserIntegrationInstallationResult(
                BrowserIntegrationOwnershipState.Foreign,
                BrowserIntegrationInstallationAction.Preserved);
        }

        if (string.Equals(
                registration.ManifestPath,
                package.NativeMessagingManifestPath,
                StringComparison.Ordinal) &&
            IsPackagePayloadValid(package, cancellationToken) &&
            File.Exists(package.NativeMessagingManifestPath) &&
            string.Equals(
                File.ReadAllText(package.NativeMessagingManifestPath),
                expectedManifest,
                StringComparison.Ordinal))
        {
            return new BrowserIntegrationInstallationResult(
                BrowserIntegrationOwnershipState.OwnedCurrent,
                BrowserIntegrationInstallationAction.NoChange);
        }

        if (string.Equals(
                registration.ManifestPath,
                package.NativeMessagingManifestPath,
                StringComparison.Ordinal))
        {
            if (!IsPackagePayloadValid(package, cancellationToken))
            {
                return new BrowserIntegrationInstallationResult(
                    BrowserIntegrationOwnershipState.OwnedDamaged,
                    BrowserIntegrationInstallationAction.Preserved);
            }

            WriteManifestAtomically(package.NativeMessagingManifestPath, expectedManifest);
            return new BrowserIntegrationInstallationResult(
                BrowserIntegrationOwnershipState.OwnedCurrent,
                BrowserIntegrationInstallationAction.Repaired);
        }

        if (registration.Exists)
        {
            if (TryResolveOwnedPackage(
                    registration.ManifestPath,
                    recognizesPredecessor,
                    cancellationToken,
                    out _) &&
                IsPackagePayloadValid(package, cancellationToken))
            {
                return ReplaceStaleRegistration(
                    package,
                    registryPath,
                    registration.ManifestPath!,
                    expectedManifest);
            }

            return new BrowserIntegrationInstallationResult(
                BrowserIntegrationOwnershipState.Foreign,
                BrowserIntegrationInstallationAction.Preserved);
        }

        if (!IsPackagePayloadValid(package, cancellationToken))
        {
            return new BrowserIntegrationInstallationResult(
                BrowserIntegrationOwnershipState.OwnedDamaged,
                BrowserIntegrationInstallationAction.Preserved);
        }

        var previousManifest = File.Exists(package.NativeMessagingManifestPath)
            ? File.ReadAllBytes(package.NativeMessagingManifestPath)
            : null;
        WriteManifestAtomically(package.NativeMessagingManifestPath, expectedManifest);
        try
        {
            using var createdKey = registryHive.CreateSubKey(registryPath, writable: true)
                ?? throw new InvalidOperationException(
                    $"Could not create the current-user Native Messaging key '{registryPath}'.");
            createdKey.SetValue(
                string.Empty,
                package.NativeMessagingManifestPath,
                RegistryValueKind.String);
        }
        catch
        {
            RestoreManifest(package.NativeMessagingManifestPath, previousManifest);
            throw;
        }

        return new BrowserIntegrationInstallationResult(
            BrowserIntegrationOwnershipState.OwnedCurrent,
            BrowserIntegrationInstallationAction.Installed);
    }

    private BrowserIntegrationInstallationResult RemoveOwned(
        BrowserIntegrationPackageDescriptor package,
        string registryPath,
        RegistrationSnapshot registration,
        string expectedManifest)
    {
        if (!registration.Exists)
        {
            return new BrowserIntegrationInstallationResult(
                BrowserIntegrationOwnershipState.Absent,
                BrowserIntegrationInstallationAction.NoChange);
        }

        if (!registration.HasExactValueShape)
        {
            return new BrowserIntegrationInstallationResult(
                BrowserIntegrationOwnershipState.Foreign,
                BrowserIntegrationInstallationAction.Preserved);
        }

        if (!string.Equals(
                registration.ManifestPath,
                package.NativeMessagingManifestPath,
                StringComparison.Ordinal))
        {
            return new BrowserIntegrationInstallationResult(
                BrowserIntegrationOwnershipState.Foreign,
                BrowserIntegrationInstallationAction.Preserved);
        }

        if (!File.Exists(package.NativeMessagingManifestPath) ||
            !string.Equals(
                File.ReadAllText(package.NativeMessagingManifestPath),
                expectedManifest,
                StringComparison.Ordinal))
        {
            return new BrowserIntegrationInstallationResult(
                BrowserIntegrationOwnershipState.OwnedDamaged,
                BrowserIntegrationInstallationAction.Preserved);
        }

        registryHive.DeleteSubKeyTree(registryPath, throwOnMissingSubKey: false);
        try
        {
            File.Delete(package.NativeMessagingManifestPath);
        }
        catch
        {
            RestoreRegistrationIfStillAbsent(registryPath, package.NativeMessagingManifestPath);
            throw;
        }
        return new BrowserIntegrationInstallationResult(
            BrowserIntegrationOwnershipState.Absent,
            BrowserIntegrationInstallationAction.Removed);
    }

    private void RestoreRegistrationIfStillAbsent(
        string registryPath,
        string manifestPath)
    {
        using var existingKey = registryHive.OpenSubKey(registryPath, writable: false);
        if (existingKey is not null)
        {
            return;
        }

        using var restoredKey = registryHive.CreateSubKey(registryPath, writable: true)
            ?? throw new InvalidOperationException(
                $"Could not restore the current-user Native Messaging key '{registryPath}'.");
        restoredKey.SetValue(string.Empty, manifestPath, RegistryValueKind.String);
    }

    private BrowserIntegrationInstallationResult ReplaceStaleRegistration(
        BrowserIntegrationPackageDescriptor package,
        string registryPath,
        string staleManifestPath,
        string expectedManifest)
    {
        var previousManifest = File.Exists(package.NativeMessagingManifestPath)
            ? File.ReadAllBytes(package.NativeMessagingManifestPath)
            : null;
        WriteManifestAtomically(package.NativeMessagingManifestPath, expectedManifest);
        try
        {
            using var key = registryHive.OpenSubKey(registryPath, writable: true);
            if (key is null || !HasExactRegistrationValue(key, staleManifestPath))
            {
                RestoreManifest(package.NativeMessagingManifestPath, previousManifest);
                return new BrowserIntegrationInstallationResult(
                    BrowserIntegrationOwnershipState.Foreign,
                    BrowserIntegrationInstallationAction.Preserved);
            }

            key.SetValue(
                string.Empty,
                package.NativeMessagingManifestPath,
                RegistryValueKind.String);
        }
        catch
        {
            RestoreManifest(package.NativeMessagingManifestPath, previousManifest);
            throw;
        }

        TryDeleteReplacedManifest(staleManifestPath);

        return new BrowserIntegrationInstallationResult(
            BrowserIntegrationOwnershipState.OwnedStale,
            BrowserIntegrationInstallationAction.Repaired);
    }

    private static void TryDeleteReplacedManifest(string staleManifestPath)
    {
        try
        {
            File.Delete(staleManifestPath);
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Trace.TraceWarning(
                "Replaced Browser Integration manifest cleanup failed: {0}.",
                exception.GetType().Name);
        }
    }

    private RegistrationSnapshot ReadRegistration(string registryPath)
    {
        using var key = registryHive.OpenSubKey(registryPath, writable: false);
        if (key is null)
        {
            return new RegistrationSnapshot(false, null, false);
        }

        var valueNames = key.GetValueNames();
        var hasExactValueShape =
            valueNames.Length == 1 &&
            valueNames[0].Length == 0 &&
            key.GetSubKeyNames().Length == 0;
        return new RegistrationSnapshot(
            true,
            key.GetValue(string.Empty) as string,
            hasExactValueShape);
    }

    private static bool HasExactRegistrationValue(RegistryKey key, string expectedManifestPath)
    {
        var valueNames = key.GetValueNames();
        return valueNames.Length == 1 &&
            valueNames[0].Length == 0 &&
            key.GetSubKeyNames().Length == 0 &&
            string.Equals(
                key.GetValue(string.Empty) as string,
                expectedManifestPath,
                StringComparison.Ordinal);
    }

    private static bool TryResolveOwnedPackage(
        string? manifestPath,
        Func<BrowserIntegrationPackageDescriptor, bool> recognizesPredecessor,
        CancellationToken cancellationToken,
        out BrowserIntegrationPackageDescriptor? package)
    {
        package = null;
        if (string.IsNullOrWhiteSpace(manifestPath) ||
            !Path.IsPathFullyQualified(manifestPath))
        {
            return false;
        }

        try
        {
            var canonicalManifestPath = Path.GetFullPath(manifestPath);
            if (!string.Equals(
                    Path.GetFileName(canonicalManifestPath),
                    "native-host-manifest.json",
                    StringComparison.Ordinal))
            {
                return false;
            }

            var browserRoot = Directory.GetParent(canonicalManifestPath);
            var installationRoot = browserRoot?.Parent;
            if (browserRoot is null ||
                installationRoot is null ||
                !string.Equals(browserRoot.Name, "BrowserIntegration", StringComparison.Ordinal))
            {
                return false;
            }

            var candidate = BrowserIntegrationPackageDescriptor.FromInstallationRoot(
                installationRoot.FullName);
            if (!string.Equals(
                    candidate.NativeMessagingManifestPath,
                    canonicalManifestPath,
                    StringComparison.Ordinal) ||
                !recognizesPredecessor(candidate) ||
                !IsPackagePayloadValid(candidate, cancellationToken) ||
                !File.Exists(candidate.NativeMessagingManifestPath) ||
                !string.Equals(
                    File.ReadAllText(candidate.NativeMessagingManifestPath),
                    CreateManifest(candidate.HostExecutablePath),
                    StringComparison.Ordinal))
            {
                return false;
            }

            package = candidate;
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (NotSupportedException)
        {
            return false;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string CreateManifest(string hostExecutablePath)
    {
        var manifest = new NativeMessagingManifest(
            NativeMessagingHostName,
            "Media Lock page-level browser media bridge",
            hostExecutablePath,
            "stdio",
            [$"chrome-extension://{BrowserMediaAdapterOptions.ProductionExtensionId}/"]);
        return JsonSerializer.Serialize(manifest, ManifestSerializerOptions) + Environment.NewLine;
    }

    private static bool IsPackagePayloadValid(
        BrowserIntegrationPackageDescriptor package,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(package.HostExecutablePath))
        {
            return false;
        }

        try
        {
            BrowserHostPackageConfiguration.Load(package.HostConfigurationPath);
            var receipt = BrowserIntegrationPackageReceipt.Load(package.PackageReceiptPath);
            return receipt.MatchesPayload(package, cancellationToken);
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static void WriteManifestAtomically(string manifestPath, string manifest)
    {
        WriteFileAtomically(
            manifestPath,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(manifest));
    }

    private static void RestoreManifest(string manifestPath, byte[]? previousManifest)
    {
        if (previousManifest is null)
        {
            File.Delete(manifestPath);
            return;
        }

        WriteFileAtomically(manifestPath, previousManifest);
    }

    private static void WriteFileAtomically(string path, byte[] contents)
    {
        var manifestDirectory = Path.GetDirectoryName(path)
            ?? throw new InvalidOperationException("The Native Messaging manifest path has no parent directory.");
        Directory.CreateDirectory(manifestDirectory);
        var temporaryPath = Path.Combine(
            manifestDirectory,
            $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");

        try
        {
            File.WriteAllBytes(temporaryPath, contents);
            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }

    private sealed record NativeMessagingManifest(
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("description")] string Description,
        [property: JsonPropertyName("path")] string Path,
        [property: JsonPropertyName("type")] string Type,
        [property: JsonPropertyName("allowed_origins")] IReadOnlyList<string> AllowedOrigins);

    private sealed record RegistrationSnapshot(
        bool Exists,
        string? ManifestPath,
        bool HasExactValueShape);
}
