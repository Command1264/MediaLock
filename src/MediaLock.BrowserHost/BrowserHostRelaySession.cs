using MediaLock.Browser;

namespace MediaLock.BrowserHost;

public static class BrowserHostRelaySession
{
    public static async Task RunAsync(
        Stream browserInput,
        Stream browserOutput,
        Stream desktopInput,
        Stream desktopOutput,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(browserInput);
        ArgumentNullException.ThrowIfNull(browserOutput);
        ArgumentNullException.ThrowIfNull(desktopInput);
        ArgumentNullException.ThrowIfNull(desktopOutput);

        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var browserToDesktop = RelayAsync(
            browserInput,
            desktopOutput,
            lifetime.Token);
        var desktopToBrowser = RelayAsync(
            desktopInput,
            browserOutput,
            lifetime.Token);
        var completed = await Task.WhenAny(browserToDesktop, desktopToBrowser)
            .ConfigureAwait(false);

        await lifetime.CancelAsync().ConfigureAwait(false);
        ObserveFailure(completed == browserToDesktop ? desktopToBrowser : browserToDesktop);
        await completed.ConfigureAwait(false);
    }

    private static async Task RelayAsync(
        Stream input,
        Stream output,
        CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            var payload = await BrowserNativeMessageFrame.ReadAsync(input, cancellationToken)
                .ConfigureAwait(false);
            await BrowserNativeMessageFrame.WriteAsync(output, payload, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private static void ObserveFailure(Task pending) =>
        _ = pending.ContinueWith(
            static task => _ = task.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
}
