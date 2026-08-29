using MediaLock.Browser;
using MediaLock.Browser.Installation;

namespace MediaLock.BrowserHost;

public sealed record BrowserHostConfiguration(string ExtensionId, string PipeName)
{
    public static BrowserHostConfiguration Load(string executablePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        var directory = Path.GetDirectoryName(executablePath)
            ?? throw new InvalidDataException("The Browser Host executable directory is unavailable.");
        var path = Path.Combine(directory, "browser-host.json");
        var configuration = BrowserHostPackageConfiguration.Load(path);
        return new BrowserHostConfiguration(configuration.ExtensionId, configuration.PipeName);
    }

    public void ValidateLaunchOrigin(string origin)
    {
        if (!string.Equals(
                origin,
                $"chrome-extension://{ExtensionId}/",
                StringComparison.Ordinal))
        {
            throw new UnauthorizedAccessException("The Browser Host launch origin is not authorized.");
        }
    }
}
