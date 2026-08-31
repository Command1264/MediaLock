using MediaLock.Core.Media;
using MediaLock.Windows.Gsmtc;
using Xunit;

namespace MediaLock.Windows.Tests;

public sealed class GsmtcMediaPresentationSourceTests
{
    [Fact]
    public async Task ChangedMetadataCreatesANewGenerationWithoutAnInvalidationEvent()
    {
        var artworkLoads = 0;
        using var source = new GsmtcMediaPresentationSource();
        var initial = CreateObservation("Initial", 0x01, () => artworkLoads++);
        var replacement = CreateObservation("Replacement", 0x02, () => artworkLoads++);

        var first = await source.ReadAsync(initial, CancellationToken.None);
        var second = await source.ReadAsync(replacement, CancellationToken.None);

        Assert.Equal("Initial", first.Metadata.Title);
        Assert.Equal(0x01, first.Artwork!.Bytes[^1]);
        Assert.Equal("Replacement", second.Metadata.Title);
        Assert.Equal(0x02, second.Artwork!.Bytes[^1]);
        Assert.Equal(2, artworkLoads);
    }

    [Fact]
    public async Task ConcurrentReadsAfterInvalidationShareOneCompletePresentation()
    {
        var replacementArtwork = CreateArtwork(0x02);
        var replacementLoad = new TaskCompletionSource<MediaArtwork?>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var artworkLoads = 0;
        using var source = new GsmtcMediaPresentationSource();

        await source.ReadAsync(
            CreateObservation("Initial", 0x01, () => artworkLoads++),
            CancellationToken.None);
        source.Invalidate();
        var replacement = new GsmtcMediaPropertiesObservation(
            new MediaMetadata("Replacement", "Artist", null, null),
            MediaPlaybackType.Music,
            _ =>
            {
                artworkLoads++;
                return new ValueTask<MediaArtwork?>(replacementLoad.Task);
            });

        var firstRead = source.ReadAsync(replacement, CancellationToken.None).AsTask();
        var secondRead = source.ReadAsync(replacement, CancellationToken.None).AsTask();
        Assert.False(firstRead.IsCompleted);
        Assert.False(secondRead.IsCompleted);
        Assert.Equal(2, artworkLoads);

        replacementLoad.SetResult(replacementArtwork);

        var first = await firstRead;
        var second = await secondRead;
        Assert.Same(first, second);
        Assert.Equal("Replacement", second.Metadata.Title);
        Assert.Equal(0x02, second.Artwork!.Bytes[^1]);
    }

    [Fact]
    public async Task FailedGenerationCanBeRetriedWithoutAnInvalidationEvent()
    {
        var recoveredArtwork = CreateArtwork(0x03);
        var artworkLoads = 0;
        using var source = new GsmtcMediaPresentationSource();
        var observation = new GsmtcMediaPropertiesObservation(
            new MediaMetadata("Recovered", "Artist", null, null),
            MediaPlaybackType.Music,
            _ =>
            {
                artworkLoads++;
                return artworkLoads == 1
                    ? ValueTask.FromException<MediaArtwork?>(
                        new IOException("Transient artwork failure."))
                    : ValueTask.FromResult<MediaArtwork?>(recoveredArtwork);
            });

        await Assert.ThrowsAsync<IOException>(() =>
            source.ReadAsync(observation, CancellationToken.None).AsTask());

        var recovered = await source.ReadAsync(observation, CancellationToken.None);
        Assert.Same(recoveredArtwork, recovered.Artwork);
        Assert.Equal(2, artworkLoads);
    }

    [Fact]
    public async Task OlderGenerationCompletingLateCannotReplaceTheCurrentPresentation()
    {
        var middleArtwork = new TaskCompletionSource<MediaArtwork?>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var latestArtwork = new TaskCompletionSource<MediaArtwork?>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var source = new GsmtcMediaPresentationSource();

        await source.ReadAsync(
            CreateObservation("Initial", 0x01, static () => { }),
            CancellationToken.None);
        source.Invalidate();
        var middle = new GsmtcMediaPropertiesObservation(
            new MediaMetadata("Middle", "Artist", null, null),
            MediaPlaybackType.Music,
            _ => new ValueTask<MediaArtwork?>(middleArtwork.Task));
        var middleRead = source.ReadAsync(middle, CancellationToken.None).AsTask();
        source.Invalidate();
        var latest = new GsmtcMediaPropertiesObservation(
            new MediaMetadata("Latest", "Artist", null, null),
            MediaPlaybackType.Music,
            _ => new ValueTask<MediaArtwork?>(latestArtwork.Task));
        var latestRead = source.ReadAsync(latest, CancellationToken.None).AsTask();

        latestArtwork.SetResult(CreateArtwork(0x03));
        Assert.Equal("Latest", (await latestRead).Metadata.Title);
        middleArtwork.SetResult(CreateArtwork(0x02));
        Assert.Equal("Middle", (await middleRead).Metadata.Title);

        var current = await source.ReadAsync(latest, CancellationToken.None);
        Assert.Equal("Latest", current.Metadata.Title);
        Assert.Equal(0x03, current.Artwork!.Bytes[^1]);
    }

    [Fact]
    public async Task NewPresentationWithoutArtworkDoesNotReuseThePreviousArtwork()
    {
        using var source = new GsmtcMediaPresentationSource();
        var initial = await source.ReadAsync(
            CreateObservation("Initial", 0x01, static () => { }),
            CancellationToken.None);
        var withoutArtwork = new GsmtcMediaPropertiesObservation(
            new MediaMetadata("No artwork", "Artist", null, null),
            MediaPlaybackType.Music,
            _ => ValueTask.FromResult<MediaArtwork?>(null));

        var actual = await source.ReadAsync(withoutArtwork, CancellationToken.None);

        Assert.NotNull(initial.Artwork);
        Assert.Equal("No artwork", actual.Metadata.Title);
        Assert.Null(actual.Artwork);
    }

    [Fact]
    public async Task ExplicitInvalidationReloadsArtworkWhenMetadataIsUnchanged()
    {
        using var source = new GsmtcMediaPresentationSource();
        var initial = await source.ReadAsync(
            CreateObservation("Same", 0x01, static () => { }),
            CancellationToken.None);
        source.Invalidate();

        var replacement = await source.ReadAsync(
            CreateObservation("Same", 0x02, static () => { }),
            CancellationToken.None);

        Assert.Equal("Same", replacement.Metadata.Title);
        Assert.Equal(0x01, initial.Artwork!.Bytes[^1]);
        Assert.Equal(0x02, replacement.Artwork!.Bytes[^1]);
    }

    [Fact]
    public async Task ObservationStartedBeforeInvalidationCannotPopulateTheNewGeneration()
    {
        using var source = new GsmtcMediaPresentationSource();
        var staleToken = source.CaptureObservationToken();
        var staleObservation = CreateObservation("Same", 0x01, static () => { });
        source.Invalidate();

        var stale = await source.ReadAsync(
            staleToken,
            staleObservation,
            CancellationToken.None);
        var current = await source.ReadAsync(
            source.CaptureObservationToken(),
            CreateObservation("Same", 0x02, static () => { }),
            CancellationToken.None);

        Assert.Equal(0x01, stale.Artwork!.Bytes[^1]);
        Assert.Equal(0x02, current.Artwork!.Bytes[^1]);
    }

    private static GsmtcMediaPropertiesObservation CreateObservation(
        string title,
        byte marker,
        Action onArtworkLoad)
    {
        var artwork = CreateArtwork(marker);
        return new GsmtcMediaPropertiesObservation(
            new MediaMetadata(title, "Artist", null, null),
            MediaPlaybackType.Music,
            _ =>
            {
                onArtworkLoad();
                return ValueTask.FromResult<MediaArtwork?>(artwork);
            });
    }

    private static MediaArtwork CreateArtwork(byte marker)
    {
        Assert.True(MediaArtwork.TryCreate([0xFF, 0xD8, 0xFF, marker], out var artwork));
        return artwork!;
    }
}
