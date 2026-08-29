using System.Text.Json;

namespace MediaLock.Browser.Installation;

internal sealed record BrowserHostPackageConfiguration(string ExtensionId, string PipeName)
{
    private const int MaximumConfigurationBytes = 4096;

    public static BrowserHostPackageConfiguration Load(string configurationPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(configurationPath);
        var info = new FileInfo(configurationPath);
        if (!info.Exists || info.Length is <= 0 or > MaximumConfigurationBytes)
        {
            throw new InvalidDataException("The Browser Host configuration is missing or invalid.");
        }

        using var document = JsonDocument.Parse(File.ReadAllBytes(configurationPath), new JsonDocumentOptions
        {
            AllowTrailingCommas = false,
            CommentHandling = JsonCommentHandling.Disallow,
            MaxDepth = 4,
        });
        var root = document.RootElement;
        var fields = root.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal);
        if (!fields.SequenceEqual(new[] { "extensionId", "pipeName" }, StringComparer.Ordinal))
        {
            throw new InvalidDataException("The Browser Host configuration schema is invalid.");
        }

        var extensionId = root.GetProperty("extensionId").GetString();
        var pipeName = root.GetProperty("pipeName").GetString();
        if (!string.Equals(
                extensionId,
                BrowserMediaAdapterOptions.ProductionExtensionId,
                StringComparison.Ordinal) ||
            !string.Equals(
                pipeName,
                BrowserMediaBridgeServer.DefaultPipeName,
                StringComparison.Ordinal))
        {
            throw new InvalidDataException("The Browser Host configuration values are invalid.");
        }

        return new BrowserHostPackageConfiguration(extensionId!, pipeName!);
    }
}
