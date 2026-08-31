using MediaLock.Core.Media;

namespace MediaLock.Windows.Gsmtc;

internal sealed record GsmtcMediaPresentation(
    MediaMetadata Metadata,
    MediaPlaybackType PlaybackType,
    MediaArtwork? Artwork);

internal sealed record GsmtcMediaPropertiesObservation(
    MediaMetadata Metadata,
    MediaPlaybackType PlaybackType,
    Func<CancellationToken, ValueTask<MediaArtwork?>> LoadArtworkAsync);

internal sealed class GsmtcMediaPresentationSource : IDisposable
{
    private readonly Lock sync = new();
    private readonly CancellationTokenSource lifetimeCancellation = new();
    private PresentationGeneration? currentGeneration;
    private long invalidationRevision;
    private bool disposed;

    public ValueTask<GsmtcMediaPresentation> ReadAsync(
        GsmtcMediaPropertiesObservation observation,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(observation);
        cancellationToken.ThrowIfCancellationRequested();
        Task<GsmtcMediaPresentation> load;
        lock (sync)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            var key = new PresentationGenerationKey(
                invalidationRevision,
                observation.Metadata,
                observation.PlaybackType);
            if (currentGeneration is null || currentGeneration.Key != key)
            {
                load = LoadAsync(observation, lifetimeCancellation.Token).AsTask();
                var generation = new PresentationGeneration(key, load);
                currentGeneration = generation;
                _ = ResetFailedGenerationAsync(generation);
            }
            else
            {
                load = currentGeneration.Load;
            }
        }

        return load.IsCompletedSuccessfully
            ? ValueTask.FromResult(load.Result)
            : new ValueTask<GsmtcMediaPresentation>(load.WaitAsync(cancellationToken));
    }

    public void Invalidate()
    {
        lock (sync)
        {
            if (!disposed)
            {
                invalidationRevision++;
                currentGeneration = null;
            }
        }
    }

    public void Dispose()
    {
        lock (sync)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            currentGeneration = null;
        }

        lifetimeCancellation.Cancel();
        lifetimeCancellation.Dispose();
    }

    private static async ValueTask<GsmtcMediaPresentation> LoadAsync(
        GsmtcMediaPropertiesObservation observation,
        CancellationToken cancellationToken)
    {
        var artwork = await observation.LoadArtworkAsync(cancellationToken);
        return new GsmtcMediaPresentation(
            observation.Metadata,
            observation.PlaybackType,
            artwork);
    }

    private async Task ResetFailedGenerationAsync(PresentationGeneration generation)
    {
        try
        {
            await generation.Load.ConfigureAwait(false);
        }
        catch (Exception)
        {
            lock (sync)
            {
                if (!disposed && ReferenceEquals(currentGeneration, generation))
                {
                    currentGeneration = null;
                }
            }
        }
    }

    private sealed record PresentationGenerationKey(
        long InvalidationRevision,
        MediaMetadata Metadata,
        MediaPlaybackType PlaybackType);

    private sealed record PresentationGeneration(
        PresentationGenerationKey Key,
        Task<GsmtcMediaPresentation> Load);
}
