using System.IO.Pipes;
using MediaLock.BrowserHost;

try
{
    if (args.Length < 1)
    {
        throw new UnauthorizedAccessException("The browser did not provide a Native Messaging launch origin.");
    }

    var executablePath = Environment.ProcessPath
        ?? throw new InvalidOperationException("The Browser Host executable path is unavailable.");
    var configuration = BrowserHostConfiguration.Load(executablePath);
    configuration.ValidateLaunchOrigin(args[0]);

    await using var pipe = new NamedPipeClientStream(
        ".",
        configuration.PipeName,
        PipeDirection.InOut,
        PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
    using var connectTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
    await pipe.ConnectAsync(connectTimeout.Token);

    await BrowserHostRelaySession.RunAsync(
        Console.OpenStandardInput(),
        Console.OpenStandardOutput(),
        pipe,
        pipe,
        CancellationToken.None);
    return 0;
}
catch (OperationCanceledException)
{
    return 0;
}
catch (Exception exception)
{
    Console.Error.WriteLine(
        $"Media Lock Browser Host rejected the connection: {exception.GetType().Name}");
    return 1;
}
