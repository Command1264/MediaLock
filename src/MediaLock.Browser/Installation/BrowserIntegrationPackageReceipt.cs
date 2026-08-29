using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MediaLock.Browser.Installation;

internal sealed record BrowserIntegrationPackageReceipt(
    int SchemaVersion,
    string Product,
    string AppId,
    string Version,
    string SourceCommit,
    string ExtensionId,
    string HostSha256,
    string ConfigurationSha256,
    int ExtensionFileCount,
    string ExtensionSha256)
{
    private const int MaximumReceiptBytes = 8192;
    private const string ExpectedProduct = "Media Lock Browser Integration";
    private const string ExpectedAppId = "f52fcb56-6161-4695-89e7-00ee59069827";

    public static BrowserIntegrationPackageReceipt Load(string receiptPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(receiptPath);
        var info = new FileInfo(receiptPath);
        if (!info.Exists || info.Length is <= 0 or > MaximumReceiptBytes)
        {
            throw new InvalidDataException("The Browser Integration package receipt is missing or invalid.");
        }

        using var document = JsonDocument.Parse(File.ReadAllBytes(receiptPath), new JsonDocumentOptions
        {
            AllowTrailingCommas = false,
            CommentHandling = JsonCommentHandling.Disallow,
            MaxDepth = 3,
        });
        var root = document.RootElement;
        var fields = root.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal);
        var expectedFields = new[]
        {
            "appId",
            "configurationSha256",
            "extensionFileCount",
            "extensionId",
            "extensionSha256",
            "hostSha256",
            "product",
            "schemaVersion",
            "sourceCommit",
            "version",
        };
        if (!fields.SequenceEqual(expectedFields, StringComparer.Ordinal))
        {
            throw new InvalidDataException("The Browser Integration package receipt schema is invalid.");
        }

        var receipt = new BrowserIntegrationPackageReceipt(
            root.GetProperty("schemaVersion").GetInt32(),
            root.GetProperty("product").GetString() ?? string.Empty,
            root.GetProperty("appId").GetString() ?? string.Empty,
            root.GetProperty("version").GetString() ?? string.Empty,
            root.GetProperty("sourceCommit").GetString() ?? string.Empty,
            root.GetProperty("extensionId").GetString() ?? string.Empty,
            root.GetProperty("hostSha256").GetString() ?? string.Empty,
            root.GetProperty("configurationSha256").GetString() ?? string.Empty,
            root.GetProperty("extensionFileCount").GetInt32(),
            root.GetProperty("extensionSha256").GetString() ?? string.Empty);

        if (receipt.SchemaVersion != 1 ||
            !string.Equals(receipt.Product, ExpectedProduct, StringComparison.Ordinal) ||
            !string.Equals(receipt.AppId, ExpectedAppId, StringComparison.Ordinal) ||
            !string.Equals(
                receipt.ExtensionId,
                BrowserMediaAdapterOptions.ProductionExtensionId,
                StringComparison.Ordinal) ||
            string.IsNullOrWhiteSpace(receipt.Version) ||
            !IsLowerHex(receipt.SourceCommit, 40) ||
            !IsLowerHex(receipt.HostSha256, 64) ||
            !IsLowerHex(receipt.ConfigurationSha256, 64) ||
            receipt.ExtensionFileCount <= 0 ||
            !IsLowerHex(receipt.ExtensionSha256, 64))
        {
            throw new InvalidDataException("The Browser Integration package receipt identity is invalid.");
        }

        return receipt;
    }

    public bool MatchesPayload(BrowserIntegrationPackageDescriptor package)
    {
        ArgumentNullException.ThrowIfNull(package);
        if (!File.Exists(package.HostExecutablePath) ||
            !File.Exists(package.HostConfigurationPath) ||
            !Directory.Exists(package.ExtensionRoot))
        {
            return false;
        }

        var extensionFiles = Directory
            .EnumerateFiles(package.ExtensionRoot, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .ToArray();
        if (extensionFiles.Length != ExtensionFileCount)
        {
            return false;
        }

        var fingerprintLines = extensionFiles.Select(path =>
        {
            var relativePath = Path.GetRelativePath(package.ExtensionRoot, path).Replace('\\', '/');
            return $"{relativePath}:{HashFile(path)}";
        });
        var extensionFingerprint = string.Join('\n', fingerprintLines);
        var extensionHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(extensionFingerprint))).ToLowerInvariant();

        return string.Equals(HashFile(package.HostExecutablePath), HostSha256, StringComparison.Ordinal) &&
            string.Equals(
                HashFile(package.HostConfigurationPath),
                ConfigurationSha256,
                StringComparison.Ordinal) &&
            string.Equals(extensionHash, ExtensionSha256, StringComparison.Ordinal);
    }

    private static string HashFile(string path) =>
        Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();

    private static bool IsLowerHex(string value, int expectedLength) =>
        value.Length == expectedLength &&
        value.All(character => character is >= '0' and <= '9' or >= 'a' and <= 'f');
}
