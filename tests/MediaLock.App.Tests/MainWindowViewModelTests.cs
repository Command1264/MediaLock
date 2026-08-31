using MediaLock.App.Localization;
using MediaLock.App.Presentation;
using MediaLock.App.ViewModels;
using MediaLock.Application;
using MediaLock.Core.Configuration;
using MediaLock.Core.Media;
using MediaLock.Core.Playback;
using MediaLock.Core.Routing;
using Xunit;

namespace MediaLock.App.Tests;

public sealed class MainWindowViewModelTests
{
    [Fact]
    public void AddingBrowserAuthorizationKeepsTheExistingOrdinaryBrowserGroupIdentity()
    {
        var session = new SessionItemViewModel(
            new SessionKey("brave-group-stability"),
            "Brave",
            "Brave",
            "Brave",
            "Big Buck Bunny",
            "Nuevo",
            "Playing",
            MediaCommandCapabilities.Play,
            PlaybackStatus.Playing,
            null,
            null);
        var targetId = MediaTargetId.FromBrowserPageBinding("page-binding-group-stability");
        var browserTarget = new BrowserTargetItemViewModel(
            targetId,
            "Nuevo",
            "Big Buck Bunny",
            "Nuevo",
            "Playing",
            targetId.ToString(),
            MediaCommandCapabilities.Play,
            new MediaSourceGroupHint("browser-family:brave", "Brave"));
        var before = Assert.Single(MediaSourceGroupProjection.Create([session], []));

        var after = Assert.Single(MediaSourceGroupProjection.Create(
            [session],
            [browserTarget],
            new Dictionary<string, bool>(StringComparer.Ordinal)
            {
                [before.Key] = before.IsExpanded,
            }));

        Assert.Equal(before.Key, after.Key);
        Assert.Equal(before.IsExpanded, after.IsExpanded);
        Assert.Same(browserTarget, Assert.Single(after.BrowserTargets));
        Assert.Same(session, Assert.Single(after.Sessions));
    }

    [Fact]
    public void ChromeBrowserPageGroupsWithItsOrdinaryGsmtcApplicationIdentity()
    {
        var session = new SessionItemViewModel(
            new SessionKey("chrome-group"),
            "Chrome",
            "Google Chrome",
            "Chrome",
            "Big Buck Bunny",
            "Unknown artist",
            "Playing",
            MediaCommandCapabilities.Play,
            PlaybackStatus.Playing,
            null,
            null);
        var targetId = MediaTargetId.FromBrowserPageBinding("chrome-page-binding");
        var browserTarget = new BrowserTargetItemViewModel(
            targetId,
            "Big Buck Bunny",
            "Big Buck Bunny",
            "Unknown artist",
            "Playing",
            targetId.ToString(),
            MediaCommandCapabilities.Play,
            new MediaSourceGroupHint("browser-family:chrome", "Google Chrome"));

        var group = Assert.Single(MediaSourceGroupProjection.Create(
            [session],
            [browserTarget]));

        Assert.Equal("browser-family:chrome", group.Key);
        Assert.Equal("Google Chrome", group.DisplayName);
        Assert.Same(browserTarget, Assert.Single(group.BrowserTargets));
        Assert.Same(session, Assert.Single(group.Sessions));
    }

    [Theory]
    [InlineData("MSEdge", "Microsoft Edge")]
    [InlineData("Vivaldi", "Vivaldi")]
    [InlineData("Opera", "Opera")]
    public void ChromeBrowserPageDoesNotGroupUnsupportedChromiumGsmtcApplications(
        string sourceApplication,
        string displayName)
    {
        var session = new SessionItemViewModel(
            new SessionKey($"unsupported-{sourceApplication}"),
            sourceApplication,
            displayName,
            sourceApplication,
            "Unrelated media",
            "Unknown artist",
            "Playing",
            MediaCommandCapabilities.Play,
            PlaybackStatus.Playing,
            null,
            null);
        var targetId = MediaTargetId.FromBrowserPageBinding(
            $"chrome-page-binding-{sourceApplication}");
        var browserTarget = new BrowserTargetItemViewModel(
            targetId,
            "Big Buck Bunny",
            "Big Buck Bunny",
            "Unknown artist",
            "Playing",
            targetId.ToString(),
            MediaCommandCapabilities.Play,
            new MediaSourceGroupHint("browser-family:chrome", "Google Chrome"));

        var groups = MediaSourceGroupProjection.Create([session], [browserTarget]);

        Assert.Equal(2, groups.Count);
        Assert.Contains(groups, group =>
            group.Sessions.Count == 1 &&
            group.Sessions[0].SourceApplication == sourceApplication &&
            group.BrowserTargets.Count == 0);
        Assert.Contains(groups, group =>
            group.BrowserTargets.Count == 1 &&
            group.BrowserTargets[0].Id == targetId &&
            group.Sessions.Count == 0);
    }

    [Fact]
    public void MediaSourcesGroupBrowserPagesWithOnlyTheMatchingOrdinaryGsmtcApplication()
    {
        var observedAt = DateTimeOffset.Parse("2026-08-28T00:00:00Z");
        var browserTarget = MediaTargetSnapshot.FromBrowserPageBinding(
            "page-binding-grouped-source",
            new MediaTargetPresentation(
                "Nuevo Big Buck Bunny",
                PlaybackStatus.Playing,
                MediaCommandCapabilities.Play,
                observedAt,
                SourceGroup: new MediaSourceGroupHint("browser-family:brave", "Brave")));
        var brave = new MediaSessionSnapshot(
            new SessionKey("brave-session"),
            "Brave",
            PlaybackStatus.Playing,
            MediaCommandCapabilities.Play,
            observedAt,
            Metadata: new MediaMetadata("Big Buck Bunny", null, null, null));
        var music = new MediaSessionSnapshot(
            new SessionKey("music-session"),
            "Brave._crx_music",
            PlaybackStatus.Playing,
            MediaCommandCapabilities.Play,
            observedAt,
            Metadata: new MediaMetadata("YouTube Music", null, null, null));
        var application = new FakeApplication(MediaLockApplicationState.Initial with
        {
            Router = RouterState.Initial with
            {
                Sessions = [brave, music],
                Targets =
                [
                    MediaTargetSnapshot.FromGsmtc(brave),
                    MediaTargetSnapshot.FromGsmtc(music),
                    browserTarget,
                ],
            },
        });

        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);

        Assert.Collection(
            viewModel.MediaSourceGroups,
            group =>
            {
                Assert.Equal("Brave", group.DisplayName);
                Assert.Single(group.BrowserTargets);
                Assert.Equal(brave.Key, Assert.Single(group.Sessions).Key);
            },
            group =>
            {
                Assert.Empty(group.BrowserTargets);
                Assert.Equal(music.Key, Assert.Single(group.Sessions).Key);
            });
    }

    [Fact]
    public async Task MediaSourceSelectionIsExclusiveAndGroupSelectionLocksItsGsmtcApplication()
    {
        var observedAt = DateTimeOffset.Parse("2026-08-28T00:00:00Z");
        var browserTarget = MediaTargetSnapshot.FromBrowserPageBinding(
            "page-binding-exclusive-selection",
            new MediaTargetPresentation(
                "Nuevo Big Buck Bunny",
                PlaybackStatus.Playing,
                MediaCommandCapabilities.Play,
                observedAt,
                SourceGroup: new MediaSourceGroupHint("browser-family:brave", "Brave")));
        var brave = new MediaSessionSnapshot(
            new SessionKey("brave-exclusive-session"),
            "Brave",
            PlaybackStatus.Playing,
            MediaCommandCapabilities.Play,
            observedAt);
        var application = new FakeApplication(MediaLockApplicationState.Initial with
        {
            Router = RouterState.Initial with
            {
                Sessions = [brave],
                Targets = [MediaTargetSnapshot.FromGsmtc(brave), browserTarget],
            },
        });
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);
        var group = Assert.Single(viewModel.MediaSourceGroups);
        var browserItem = Assert.Single(group.BrowserTargets);
        var sessionItem = Assert.Single(group.Sessions);

        viewModel.SelectedBrowserTarget = browserItem;
        Assert.Null(viewModel.SelectedSession);
        Assert.Null(viewModel.SelectedMediaSourceGroup);

        viewModel.SelectedSession = sessionItem;
        Assert.Null(viewModel.SelectedBrowserTarget);
        Assert.Null(viewModel.SelectedMediaSourceGroup);

        await viewModel.SelectMediaSourceGroupCommand.ExecuteAsync(group);
        Assert.Same(group, viewModel.SelectedMediaSourceGroup);
        Assert.Null(viewModel.SelectedBrowserTarget);
        Assert.Null(viewModel.SelectedSession);
        Assert.True(viewModel.AppLockCommand.CanExecute(null));

        await viewModel.AppLockCommand.ExecuteAsync(null);

        var intent = Assert.IsType<ApplicationIntent.LockApplication>(Assert.Single(application.Intents));
        Assert.Equal("Brave", intent.SourceAppUserModelId);
    }

    [Fact]
    public async Task BrowserPageTargetUsesTheSharedLockCommandAndCanRevokeItsOwnAuthorization()
    {
        var target = MediaTargetSnapshot.FromBrowserPageBinding(
            "page-binding-7",
            new MediaTargetPresentation(
                "Nuevo Big Buck Bunny",
                PlaybackStatus.Playing,
                MediaCommandCapabilities.Play |
                    MediaCommandCapabilities.Pause |
                    MediaCommandCapabilities.SeekAbsolute,
                DateTimeOffset.Parse("2026-08-27T00:00:00Z"),
                new MediaMetadata("Big Buck Bunny", "Nuevo", null, null),
                new MediaTimeline(
                    TimeSpan.Zero,
                    TimeSpan.FromMinutes(10),
                    TimeSpan.FromMinutes(2),
                    DateTimeOffset.Parse("2026-08-27T00:00:00Z"))));
        var state = MediaLockApplicationState.Initial with
        {
            Router = RouterState.Initial with
            {
                Targets = [target],
                Revision = 1,
            },
        };
        var application = new FakeApplication(state);
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);

        var item = Assert.Single(viewModel.BrowserTargets);
        Assert.Equal("Nuevo Big Buck Bunny", item.SourceDisplayName);
        Assert.Contains("browser:", item.TargetDetails, StringComparison.Ordinal);
        viewModel.SelectedBrowserTarget = item;

        Assert.True(viewModel.LockCommand.CanExecute(null));
        Assert.True(viewModel.RevokeBrowserTargetAuthorizationCommand.CanExecute(item));
        await viewModel.LockCommand.ExecuteAsync(null);

        viewModel.SelectedBrowserTarget = null;
        Assert.True(viewModel.RevokeBrowserTargetAuthorizationCommand.CanExecute(item));
        await viewModel.RevokeBrowserTargetAuthorizationCommand.ExecuteAsync(item);

        Assert.Collection(
            application.Intents,
            intent => Assert.Equal(target.Id, Assert.IsType<ApplicationIntent.LockTarget>(intent).Target),
            intent => Assert.Equal(
                target.Id,
                Assert.IsType<ApplicationIntent.RevokeTargetAuthorization>(intent).Target));
    }

    [Fact]
    public async Task BrowserToggleCommandUsesTheExactLockedTargetCapability()
    {
        var target = MediaTargetSnapshot.FromBrowserPageBinding(
            "page-binding-toggle",
            new MediaTargetPresentation(
                "Nuevo Big Buck Bunny",
                PlaybackStatus.Playing,
                MediaCommandCapabilities.TogglePlayPause,
                DateTimeOffset.Parse("2026-08-28T00:00:00Z")));
        var application = new FakeApplication(MediaLockApplicationState.Initial with
        {
            Router = RouterState.Initial with
            {
                Mode = RoutingMode.SessionLock,
                Status = RouterStatus.Locked,
                Targets = [target],
                LockedMediaTarget = target.Id,
            },
        });
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);

        Assert.True(viewModel.TogglePlayPauseCommand.CanExecute(null));
        Assert.False(viewModel.NextCommand.CanExecute(null));

        await viewModel.TogglePlayPauseCommand.ExecuteAsync(null);

        var intent = Assert.IsType<ApplicationIntent.Route>(Assert.Single(application.Intents));
        Assert.Equal(MediaCommand.TogglePlayPause, intent.Command);
    }

    [Fact]
    public void PlayAndPauseCommandsFollowTheResolvedTargetsPlaybackState()
    {
        static MediaTargetSnapshot BrowserTarget(PlaybackStatus playbackStatus) =>
            MediaTargetSnapshot.FromBrowserPageBinding(
                "page-binding-transport-state",
                new MediaTargetPresentation(
                    "Nuevo Big Buck Bunny",
                    playbackStatus,
                    MediaCommandCapabilities.Play |
                        MediaCommandCapabilities.Pause |
                        MediaCommandCapabilities.TogglePlayPause,
                    DateTimeOffset.Parse("2026-08-28T00:00:00Z")));

        var target = BrowserTarget(PlaybackStatus.Playing);
        var initial = MediaLockApplicationState.Initial with
        {
            Router = RouterState.Initial with
            {
                Mode = RoutingMode.SessionLock,
                Status = RouterStatus.Locked,
                Targets = [target],
                LockedMediaTarget = target.Id,
            },
        };
        var application = new FakeApplication(initial);
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);

        Assert.False(viewModel.PlayCommand.CanExecute(null));
        Assert.True(viewModel.PauseCommand.CanExecute(null));
        Assert.True(viewModel.TogglePlayPauseCommand.CanExecute(null));

        var paused = BrowserTarget(PlaybackStatus.Paused);
        application.Publish(initial with
        {
            Router = initial.Router with { Targets = [paused], Revision = 1 },
        });

        Assert.True(viewModel.PlayCommand.CanExecute(null));
        Assert.False(viewModel.PauseCommand.CanExecute(null));
        Assert.True(viewModel.TogglePlayPauseCommand.CanExecute(null));

        var unknown = BrowserTarget(PlaybackStatus.Unknown);
        application.Publish(initial with
        {
            Router = initial.Router with { Targets = [unknown], Revision = 2 },
        });

        Assert.True(viewModel.PlayCommand.CanExecute(null));
        Assert.True(viewModel.PauseCommand.CanExecute(null));
        Assert.True(viewModel.TogglePlayPauseCommand.CanExecute(null));
    }

    [Fact]
    public async Task KeepPlayingCanBeEnabledForThePlayingRoutedTarget()
    {
        var session = new MediaSessionSnapshot(
            new SessionKey("music"),
            "music",
            PlaybackStatus.Playing,
            MediaCommandCapabilities.All,
            DateTimeOffset.Parse("2026-08-24T00:00:00Z"));
        var application = new FakeApplication(StateWith(session));
        using var viewModel = new MainWindowViewModel(
            application,
            synchronizationContext: null);

        Assert.True(viewModel.KeepPlayingCommand.CanExecute(null));
        await viewModel.KeepPlayingCommand.ExecuteAsync(null);

        var intent = Assert.IsType<ApplicationIntent.SetPlaybackStateLock>(
            Assert.Single(application.Intents));
        Assert.Equal(PlaybackStateLockMode.KeepPlaying, intent.Mode);
    }

    [Fact]
    public async Task KeepPlayingCanBeEnabledForAPlayingBrowserTarget()
    {
        var target = MediaTargetSnapshot.FromBrowserPageBinding(
            "keep-playing-page",
            new MediaTargetPresentation(
                "Nuevo Big Buck Bunny",
                PlaybackStatus.Playing,
                MediaCommandCapabilities.Play |
                    MediaCommandCapabilities.Pause |
                    MediaCommandCapabilities.TogglePlayPause,
                DateTimeOffset.Parse("2026-08-28T00:00:00Z")));
        var application = new FakeApplication(MediaLockApplicationState.Initial with
        {
            Router = RouterState.Initial with
            {
                Mode = RoutingMode.SessionLock,
                Status = RouterStatus.Locked,
                Targets = [target],
                LockedMediaTarget = target.Id,
            },
        });
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);

        Assert.True(viewModel.KeepPlayingCommand.CanExecute(null));
        await viewModel.KeepPlayingCommand.ExecuteAsync(null);

        var intent = Assert.IsType<ApplicationIntent.SetPlaybackStateLock>(
            Assert.Single(application.Intents));
        Assert.Equal(PlaybackStateLockMode.KeepPlaying, intent.Mode);
    }

    [Fact]
    public async Task ActiveKeepPlayingCanBeTurnedOffExplicitly()
    {
        var session = new MediaSessionSnapshot(
            new SessionKey("music"),
            "music",
            PlaybackStatus.Playing,
            MediaCommandCapabilities.All,
            DateTimeOffset.Parse("2026-08-24T00:00:00Z"));
        var application = new FakeApplication(StateWith(session) with
        {
            PlaybackStateLock = new PlaybackStateLockState(
                PlaybackStateLockMode.KeepPlaying,
                PlaybackStateLockStatus.Ready,
                session.Key),
        });
        using var viewModel = new MainWindowViewModel(
            application,
            synchronizationContext: null);

        Assert.True(viewModel.IsKeepPlaying);
        Assert.True(viewModel.PlaybackStateLockOffCommand.CanExecute(null));
        await viewModel.PlaybackStateLockOffCommand.ExecuteAsync(null);

        var intent = Assert.IsType<ApplicationIntent.SetPlaybackStateLock>(
            Assert.Single(application.Intents));
        Assert.Equal(PlaybackStateLockMode.Off, intent.Mode);
    }

    [Fact]
    public void FailedKeepPlayingHasAnActionableLocalizedNotice()
    {
        var problem = MediaLockProblem.Warning(MediaLockProblemId.PlaybackCorrectionFailed);
        var application = new FakeApplication(MediaLockApplicationState.Initial with
        {
            PlaybackStateLock = new PlaybackStateLockState(
                PlaybackStateLockMode.KeepPlaying,
                PlaybackStateLockStatus.Failed,
                new SessionKey("music"),
                problem),
        });
        using var viewModel = new MainWindowViewModel(
            application,
            synchronizationContext: null);

        Assert.True(viewModel.HasPlaybackStateLockNotice);
        Assert.Equal(
            ProblemPresentation.Describe(problem),
            viewModel.PlaybackStateLockNotice);
    }

    [Fact]
    public async Task RepeatedPauseReleasePlaysOneSoundAndShowsATransientNotice()
    {
        var application = new FakeApplication(MediaLockApplicationState.Initial);
        var feedback = new RecordingPlaybackStateLockFeedback();
        using var viewModel = new MainWindowViewModel(
            application,
            synchronizationContext: null,
            playbackStateLockFeedback: feedback,
            playbackStateLockNoticeDuration: TimeSpan.FromMilliseconds(50));
        var released = application.State with
        {
            PlaybackStateLock = new PlaybackStateLockState(
                PlaybackStateLockMode.Off,
                PlaybackStateLockStatus.Released,
                ArmedTarget: null),
        };

        application.Publish(released);
        application.Publish(released with { Router = released.Router with { Revision = 1 } });

        Assert.Equal(1, feedback.PlayCount);
        Assert.True(viewModel.HasPlaybackStateLockNotice);
        Assert.Equal(UiText.Get("Main_KeepPlayingReleased"), viewModel.PlaybackStateLockNotice);
        await Task.Delay(100);
        Assert.False(viewModel.HasPlaybackStateLockNotice);
    }

    [Fact]
    public void RepeatedPauseReleaseRespectsTheSoundSetting()
    {
        var application = new FakeApplication(MediaLockApplicationState.Initial with
        {
            Settings = MediaLockSettings.Default with
            {
                PlaybackStateLock = MediaLockSettings.Default.PlaybackStateLock! with
                {
                    PlayOverrideSound = false,
                },
            },
        });
        var feedback = new RecordingPlaybackStateLockFeedback();
        using var viewModel = new MainWindowViewModel(
            application,
            synchronizationContext: null,
            playbackStateLockFeedback: feedback);

        application.Publish(application.State with
        {
            PlaybackStateLock = new PlaybackStateLockState(
                PlaybackStateLockMode.Off,
                PlaybackStateLockStatus.Released,
                ArmedTarget: null),
        });

        Assert.Equal(0, feedback.PlayCount);
        Assert.True(viewModel.HasPlaybackStateLockNotice);
    }

    [Fact]
    public void NowPlayingUsesTheRoutedTargetAndInterpolatesOnlyWhilePlaying()
    {
        var observedAt = DateTimeOffset.Parse("2026-08-23T06:00:00Z");
        var clock = new TestTimeProvider(observedAt.AddSeconds(5));
        Assert.True(MediaArtwork.TryCreate([0xFF, 0xD8, 0xFF, 0x01], out var artwork));
        var routed = new MediaSessionSnapshot(
            new SessionKey("music"),
            "Brave.Music",
            PlaybackStatus.Playing,
            MediaCommandCapabilities.All,
            observedAt,
            Metadata: new MediaMetadata("Song", "Artist", null, null),
            Timeline: new MediaTimeline(
                TimeSpan.Zero,
                TimeSpan.FromMinutes(3),
                TimeSpan.FromSeconds(30),
                observedAt),
            Artwork: artwork);
        var selectedOnly = new MediaSessionSnapshot(
            new SessionKey("video"),
            "Brave",
            PlaybackStatus.Paused,
            MediaCommandCapabilities.All,
            observedAt,
            Metadata: new MediaMetadata("Other", "Publisher", null, null));
        var application = new FakeApplication(new MediaLockApplicationState(
            RouterState.Initial with
            {
                Sessions = [routed, selectedOnly],
                WindowsCurrentSession = routed.Key,
                Revision = 1,
            }));
        using var viewModel = new MainWindowViewModel(
            application,
            synchronizationContext: null,
            timeProvider: clock);
        viewModel.SelectedSession = Assert.Single(viewModel.Sessions, item => item.Key == selectedOnly.Key);

        viewModel.RefreshTimeline();

        Assert.Equal("Song", viewModel.NowPlayingTitle);
        Assert.Equal("Artist", viewModel.NowPlayingArtist);
        Assert.Same(artwork, viewModel.NowPlayingArtwork);
        Assert.True(viewModel.HasNowPlayingTimeline);
        Assert.Equal("0:35", viewModel.NowPlayingElapsed);
        Assert.Equal("3:00", viewModel.NowPlayingDuration);
        Assert.Equal(35d / 180d, viewModel.NowPlayingProgress, precision: 6);

        application.Publish(new MediaLockApplicationState(
            application.State.Router with
            {
                Sessions = [routed with { PlaybackStatus = PlaybackStatus.Paused }],
                Revision = 2,
            }));
        clock.Advance(TimeSpan.FromSeconds(20));
        viewModel.RefreshTimeline();

        Assert.Equal("0:30", viewModel.NowPlayingElapsed);
    }

    [Fact]
    public void BrowserNowPlayingTimelineUsesTheObservedPlaybackRate()
    {
        var observedAt = DateTimeOffset.Parse("2026-08-28T00:00:00Z");
        var clock = new TestTimeProvider(observedAt.AddSeconds(4));
        var target = MediaTargetSnapshot.FromBrowserPageBinding(
            "page-binding-rate",
            new MediaTargetPresentation(
                "Nuevo Big Buck Bunny",
                PlaybackStatus.Playing,
                MediaCommandCapabilities.SeekAbsolute,
                observedAt,
                Timeline: new MediaTimeline(
                    TimeSpan.Zero,
                    TimeSpan.FromMinutes(4),
                    TimeSpan.FromSeconds(30),
                    observedAt),
                ReportedPlaybackRate: 1.75));
        var application = new FakeApplication(MediaLockApplicationState.Initial with
        {
            Router = RouterState.Initial with
            {
                Mode = RoutingMode.SessionLock,
                Status = RouterStatus.Locked,
                Targets = [target],
                LockedMediaTarget = target.Id,
                Revision = 1,
            },
        });
        using var viewModel = new MainWindowViewModel(
            application,
            synchronizationContext: null,
            timeProvider: clock);

        viewModel.RefreshTimeline();

        Assert.True(viewModel.CanSeek);
        Assert.Equal("0:37", viewModel.NowPlayingElapsed);
        Assert.Equal(37d / 240d, viewModel.NowPlayingProgress, precision: 6);
    }

    [Theory]
    [InlineData(0.5, 500)]
    [InlineData(1, 500)]
    [InlineData(2, 500)]
    [InlineData(3, 1000d / 3d)]
    [InlineData(10, 100)]
    [InlineData(16, 62.5)]
    public void TimelineRefreshIntervalAdaptsToTheEffectivePlaybackRate(
        double playbackRate,
        double expectedMilliseconds)
    {
        var observedAt = DateTimeOffset.Parse("2026-08-28T00:00:00Z");
        var target = MediaTargetSnapshot.FromBrowserPageBinding(
            "page-binding-refresh-cadence",
            new MediaTargetPresentation(
                "Big Buck Bunny",
                PlaybackStatus.Playing,
                MediaCommandCapabilities.None,
                observedAt,
                Timeline: new MediaTimeline(
                    TimeSpan.Zero,
                    TimeSpan.FromMinutes(10),
                    TimeSpan.FromSeconds(30),
                    observedAt),
                ReportedPlaybackRate: playbackRate));
        var application = new FakeApplication(MediaLockApplicationState.Initial with
        {
            Router = RouterState.Initial with
            {
                Mode = RoutingMode.SessionLock,
                Status = RouterStatus.Locked,
                Targets = [target],
                LockedMediaTarget = target.Id,
                Revision = 1,
            },
        });
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);

        Assert.InRange(
            Math.Abs(expectedMilliseconds - viewModel.TimelineRefreshInterval.TotalMilliseconds),
            0,
            0.001);
    }

    [Fact]
    public void TimelineRefreshIntervalTracksRateChangesAndReturnsToIdleWhenPaused()
    {
        var observedAt = DateTimeOffset.Parse("2026-08-28T00:00:00Z");
        MediaTargetSnapshot Target(PlaybackStatus status, double rate) =>
            MediaTargetSnapshot.FromBrowserPageBinding(
                "page-binding-changing-refresh-cadence",
                new MediaTargetPresentation(
                    "Big Buck Bunny",
                    status,
                    MediaCommandCapabilities.None,
                    observedAt,
                    Timeline: new MediaTimeline(
                        TimeSpan.Zero,
                        TimeSpan.FromMinutes(10),
                        TimeSpan.FromSeconds(30),
                        observedAt),
                    ReportedPlaybackRate: rate));
        var initial = Target(PlaybackStatus.Playing, 1);
        var application = new FakeApplication(MediaLockApplicationState.Initial with
        {
            Router = RouterState.Initial with
            {
                Mode = RoutingMode.SessionLock,
                Status = RouterStatus.Locked,
                Targets = [initial],
                LockedMediaTarget = initial.Id,
                Revision = 1,
            },
        });
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);

        Assert.Equal(500, viewModel.TimelineRefreshInterval.TotalMilliseconds);

        application.Publish(application.State with
        {
            Router = application.State.Router with
            {
                Targets = [Target(PlaybackStatus.Playing, 10)],
                Revision = 2,
            },
        });
        Assert.Equal(100, viewModel.TimelineRefreshInterval.TotalMilliseconds);

        application.Publish(application.State with
        {
            Router = application.State.Router with
            {
                Targets = [Target(PlaybackStatus.Paused, 10)],
                Revision = 3,
            },
        });
        Assert.Equal(500, viewModel.TimelineRefreshInterval.TotalMilliseconds);
    }

    [Fact]
    public void TimelineRefreshIntervalUsesAnEstimatedPlaybackRate()
    {
        var observedAt = DateTimeOffset.Parse("2026-08-28T00:00:00Z");
        var targetId = MediaTargetId.FromBrowserPageBinding("page-binding-estimated-refresh-cadence");
        var estimator = new PlaybackRateEstimator();
        PlaybackRateResolution resolution = default;
        foreach (var second in new[] { 0, 2, 4 })
        {
            resolution = estimator.Observe(new PlaybackRateObservation(
                targetId,
                PlaybackStatus.Playing,
                new MediaTimeline(
                    TimeSpan.Zero,
                    TimeSpan.FromMinutes(10),
                    TimeSpan.FromSeconds(second * 3),
                    observedAt.AddSeconds(second)),
                TimeSpan.FromSeconds(second)));
        }
        var target = MediaTargetSnapshot.FromBrowserPageBinding(
            targetId.Value,
            new MediaTargetPresentation(
                "Big Buck Bunny",
                PlaybackStatus.Playing,
                MediaCommandCapabilities.None,
                observedAt,
                Timeline: new MediaTimeline(
                    TimeSpan.Zero,
                    TimeSpan.FromMinutes(10),
                    TimeSpan.FromSeconds(12),
                    observedAt.AddSeconds(4)))
                .WithPlaybackRateProjection(resolution, null));
        var application = new FakeApplication(MediaLockApplicationState.Initial with
        {
            Router = RouterState.Initial with
            {
                Mode = RoutingMode.SessionLock,
                Status = RouterStatus.Locked,
                Targets = [target],
                LockedMediaTarget = target.Id,
                Revision = 1,
            },
        });
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);

        Assert.Equal(PlaybackRateResolutionSource.Estimated, resolution.Source);
        Assert.InRange(
            Math.Abs((1000d / 3d) - viewModel.TimelineRefreshInterval.TotalMilliseconds),
            0,
            0.001);
    }

    [Fact]
    public void MonotonicTimelineAnchorIgnoresUtcClockAdjustment()
    {
        var observedAt = DateTimeOffset.Parse("2026-08-28T00:00:00Z");
        var clock = new TestTimeProvider(observedAt);
        var target = MediaTargetSnapshot.FromBrowserPageBinding(
            "monotonic-timeline",
            new MediaTargetPresentation(
                "Monotonic media",
                PlaybackStatus.Playing,
                MediaCommandCapabilities.None,
                observedAt,
                Timeline: new MediaTimeline(
                    TimeSpan.Zero,
                    TimeSpan.FromMinutes(4),
                    TimeSpan.FromSeconds(30),
                    observedAt),
                ReportedPlaybackRate: 1d).WithPlaybackRateProjection(
                    PlaybackRateResolution.FromReported(1d),
                    new MonotonicTimestamp(0, TimeSpan.TicksPerSecond)));
        var application = new FakeApplication(MediaLockApplicationState.Initial with
        {
            Router = RouterState.Initial with
            {
                Mode = RoutingMode.SessionLock,
                Status = RouterStatus.Locked,
                Targets = [target],
                LockedMediaTarget = target.Id,
                Revision = 1,
            },
            Targets = [target],
        });
        using var viewModel = new MainWindowViewModel(
            application,
            synchronizationContext: null,
            timeProvider: clock);
        clock.Advance(TimeSpan.FromSeconds(4));
        viewModel.RefreshTimeline();
        var beforeClockAdjustment = viewModel.NowPlayingPositionSeconds;

        clock.AdjustUtc(TimeSpan.FromHours(1));
        viewModel.RefreshTimeline();

        Assert.Equal(34d, beforeClockAdjustment, precision: 6);
        Assert.Equal(beforeClockAdjustment, viewModel.NowPlayingPositionSeconds, precision: 6);
    }

    [Fact]
    public void BrowserSeekAvailabilityUpdatesWhenTheSameTargetGainsTheCapability()
    {
        var observedAt = DateTimeOffset.Parse("2026-08-28T00:00:00Z");
        var timeline = new MediaTimeline(
            TimeSpan.Zero,
            TimeSpan.FromMinutes(4),
            TimeSpan.FromSeconds(30),
            observedAt);
        var initial = MediaTargetSnapshot.FromBrowserPageBinding(
            "page-binding-dynamic-seek",
            new MediaTargetPresentation(
                "Big Buck Bunny",
                PlaybackStatus.Playing,
                MediaCommandCapabilities.Play,
                observedAt,
                Timeline: timeline));
        var updated = MediaTargetSnapshot.FromBrowserPageBinding(
            "page-binding-dynamic-seek",
            initial.Presentation with
            {
                Capabilities = MediaCommandCapabilities.Play |
                    MediaCommandCapabilities.SeekAbsolute,
                ObservedAt = observedAt.AddSeconds(1),
            });
        var application = new FakeApplication(MediaLockApplicationState.Initial with
        {
            Router = RouterState.Initial with
            {
                Mode = RoutingMode.SessionLock,
                Status = RouterStatus.Locked,
                Targets = [initial],
                LockedMediaTarget = initial.Id,
                Revision = 1,
            },
        });
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);

        Assert.False(viewModel.CanSeek);

        application.Publish(application.State with
        {
            Router = application.State.Router with
            {
                Targets = [updated],
                Revision = 2,
            },
        });

        Assert.True(viewModel.CanSeek);
    }

    [Fact]
    public void InvalidOrMissingTimelineIsHiddenAndCannotRetainThePreviousTarget()
    {
        var observedAt = DateTimeOffset.Parse("2026-08-23T06:00:00Z");
        var session = new MediaSessionSnapshot(
            new SessionKey("music"),
            "Brave.Music",
            PlaybackStatus.Playing,
            MediaCommandCapabilities.All,
            observedAt,
            Timeline: new MediaTimeline(
                TimeSpan.FromMinutes(1),
                TimeSpan.FromMinutes(1),
                TimeSpan.FromMinutes(2),
                observedAt));
        var application = new FakeApplication(StateWith(session));
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);

        Assert.False(viewModel.HasNowPlayingTimeline);

        application.Publish(MediaLockApplicationState.Initial);

        Assert.Null(viewModel.NowPlayingArtwork);
        Assert.False(viewModel.HasNowPlayingTimeline);
        Assert.Equal(string.Empty, viewModel.NowPlayingElapsed);
    }

    [Fact]
    public async Task CompletedSeekPreviewCommitsOneAbsoluteMediaCommand()
    {
        var observedAt = DateTimeOffset.Parse("2026-08-23T06:00:00Z");
        var session = new MediaSessionSnapshot(
            new SessionKey("music"),
            "Brave.Music",
            PlaybackStatus.Playing,
            MediaCommandCapabilities.All,
            observedAt,
            Timeline: new MediaTimeline(
                TimeSpan.FromSeconds(10),
                TimeSpan.FromSeconds(190),
                TimeSpan.FromSeconds(40),
                observedAt));
        var application = new FakeApplication(StateWith(session))
        {
            Decision = new RouteDecision(
                RouteDecisionKind.Routed,
                RouteReason.WindowsCurrentSession,
                Target: session.Key,
                ControlOutcome: MediaCommandOutcome.Succeeded),
        };
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);

        viewModel.BeginSeekPreview();
        viewModel.PreviewSeek(TimeSpan.FromSeconds(60));
        viewModel.PreviewSeek(TimeSpan.FromSeconds(75));
        await viewModel.CommitSeekPreviewAsync();

        var intent = Assert.IsType<ApplicationIntent.Route>(Assert.Single(application.Intents));
        Assert.Equal(MediaCommandKind.SeekAbsolute, intent.Command.Kind);
        Assert.Equal(TimeSpan.FromSeconds(85), intent.Command.AbsolutePosition);
    }

    [Fact]
    public async Task AcceptedSeekKeepsPreviewUntilATimelineSnapshotConfirmsIt()
    {
        var observedAt = DateTimeOffset.Parse("2026-08-23T06:00:00Z");
        var session = new MediaSessionSnapshot(
            new SessionKey("music"),
            "Brave.Music",
            PlaybackStatus.Paused,
            MediaCommandCapabilities.All,
            observedAt,
            Timeline: new MediaTimeline(
                TimeSpan.FromSeconds(10),
                TimeSpan.FromSeconds(190),
                TimeSpan.FromSeconds(40),
                observedAt));
        var application = new FakeApplication(StateWith(session))
        {
            Decision = new RouteDecision(
                RouteDecisionKind.Routed,
                RouteReason.WindowsCurrentSession,
                Target: session.Key,
                ControlOutcome: MediaCommandOutcome.Succeeded),
        };
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);
        viewModel.BeginSeekPreview();
        viewModel.PreviewSeek(TimeSpan.FromSeconds(75));

        await viewModel.CommitSeekPreviewAsync();

        Assert.Equal("1:15", viewModel.NowPlayingElapsed);
        application.Publish(new MediaLockApplicationState(
            application.State.Router with
            {
                Sessions =
                [
                    session with
                    {
                        Timeline = session.Timeline! with
                        {
                            Position = TimeSpan.FromSeconds(85),
                            LastUpdatedAt = observedAt.AddSeconds(1),
                        },
                    },
                ],
                Revision = 2,
            }));
        application.Publish(new MediaLockApplicationState(
            application.State.Router with
            {
                Sessions =
                [
                    session with
                    {
                        Timeline = session.Timeline! with
                        {
                            Position = TimeSpan.FromSeconds(100),
                            LastUpdatedAt = observedAt.AddSeconds(2),
                        },
                    },
                ],
                Revision = 3,
            }));

        Assert.Equal("1:30", viewModel.NowPlayingElapsed);
    }

    [Fact]
    public async Task UnconfirmedSeekReturnsToTheObservedTimelineAfterItsBoundedTimeout()
    {
        var observedAt = DateTimeOffset.Parse("2026-08-23T06:00:00Z");
        var clock = new TestTimeProvider(observedAt);
        var session = new MediaSessionSnapshot(
            new SessionKey("music"),
            "Brave.Music",
            PlaybackStatus.Paused,
            MediaCommandCapabilities.All,
            observedAt,
            Timeline: new MediaTimeline(
                TimeSpan.FromSeconds(10),
                TimeSpan.FromSeconds(190),
                TimeSpan.FromSeconds(40),
                observedAt));
        var application = new FakeApplication(StateWith(session))
        {
            Decision = new RouteDecision(
                RouteDecisionKind.Routed,
                RouteReason.WindowsCurrentSession,
                Target: session.Key,
                ControlOutcome: MediaCommandOutcome.Succeeded),
        };
        using var viewModel = new MainWindowViewModel(
            application,
            synchronizationContext: null,
            timeProvider: clock);
        viewModel.BeginSeekPreview();
        viewModel.PreviewSeek(TimeSpan.FromSeconds(75));
        await viewModel.CommitSeekPreviewAsync();
        clock.Advance(TimeSpan.FromSeconds(2.1));

        viewModel.RefreshTimeline();

        Assert.Equal("0:30", viewModel.NowPlayingElapsed);
        Assert.True(viewModel.HasError);
        Assert.Contains("ML-CMD-008", viewModel.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SeekAvailabilityBelongsToTheRoutedTargetAndStopsDuringRecovery()
    {
        var observedAt = DateTimeOffset.Parse("2026-08-23T06:00:00Z");
        var routed = new MediaSessionSnapshot(
            new SessionKey("music"),
            "Brave.Music",
            PlaybackStatus.Paused,
            MediaCommandCapabilities.All,
            observedAt,
            Timeline: new MediaTimeline(
                TimeSpan.Zero,
                TimeSpan.FromMinutes(3),
                TimeSpan.FromSeconds(30),
                observedAt));
        var selectedOnly = new MediaSessionSnapshot(
            new SessionKey("video"),
            "Brave",
            PlaybackStatus.Paused,
            MediaCommandCapabilities.TogglePlayPause,
            observedAt,
            Timeline: routed.Timeline);
        var application = new FakeApplication(new MediaLockApplicationState(
            RouterState.Initial with
            {
                Sessions = [routed, selectedOnly],
                WindowsCurrentSession = routed.Key,
                Revision = 1,
            }))
        {
            Decision = new RouteDecision(
                RouteDecisionKind.Routed,
                RouteReason.WindowsCurrentSession,
                Target: routed.Key,
                ControlOutcome: MediaCommandOutcome.Succeeded),
        };
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);
        viewModel.SelectedSession = Assert.Single(
            viewModel.Sessions,
            session => session.Key == selectedOnly.Key);

        Assert.True(viewModel.CanSeek);
        Assert.Equal(180, viewModel.NowPlayingDurationSeconds);
        viewModel.BeginSeekPreview();
        viewModel.PreviewSeek(TimeSpan.FromSeconds(75));
        await viewModel.CommitSeekPreviewAsync();
        application.Publish(application.State with
        {
            Router = application.State.Router with
            {
                Mode = RoutingMode.SessionLock,
                Status = RouterStatus.Recovering,
                WindowsCurrentSession = null,
                LockedTarget = new LockedTarget(
                    SessionFingerprint.From(routed),
                    ResolvedSession: null),
                RecoveryEpoch = 1,
                Revision = 2,
            },
        });

        Assert.False(viewModel.CanSeek);
        Assert.True(viewModel.HasError);
        Assert.Contains("ML-CMD-009", viewModel.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void NegativeAbsoluteTimelineCannotEnableSeek()
    {
        var observedAt = DateTimeOffset.Parse("2026-08-23T06:00:00Z");
        var session = new MediaSessionSnapshot(
            new SessionKey("music"),
            "Brave.Music",
            PlaybackStatus.Paused,
            MediaCommandCapabilities.All,
            observedAt,
            Timeline: new MediaTimeline(
                TimeSpan.FromSeconds(-10),
                TimeSpan.FromMinutes(3),
                TimeSpan.Zero,
                observedAt));
        var application = new FakeApplication(StateWith(session));
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);

        Assert.False(viewModel.CanSeek);
    }

    [Fact]
    public async Task RejectedSeekImmediatelyReturnsToTheObservedTimeline()
    {
        var observedAt = DateTimeOffset.Parse("2026-08-23T06:00:00Z");
        var session = new MediaSessionSnapshot(
            new SessionKey("music"),
            "Brave.Music",
            PlaybackStatus.Paused,
            MediaCommandCapabilities.All,
            observedAt,
            Timeline: new MediaTimeline(
                TimeSpan.Zero,
                TimeSpan.FromMinutes(3),
                TimeSpan.FromSeconds(30),
                observedAt));
        var application = new FakeApplication(StateWith(session))
        {
            Decision = new RouteDecision(
                RouteDecisionKind.Skipped,
                RouteReason.ControlRejected,
                MediaCommand.SeekAbsolute(TimeSpan.FromSeconds(75)),
                session.Key,
                MediaCommandOutcome.Rejected),
        };
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);
        viewModel.BeginSeekPreview();
        viewModel.PreviewSeek(TimeSpan.FromSeconds(75));

        await viewModel.CommitSeekPreviewAsync();

        Assert.Equal("0:30", viewModel.NowPlayingElapsed);
        Assert.True(viewModel.HasError);
    }

    [Fact]
    public async Task SkippedSeekReturnsToTheObservedTimelineWithAnActionableError()
    {
        var observedAt = DateTimeOffset.Parse("2026-08-23T06:00:00Z");
        var session = new MediaSessionSnapshot(
            new SessionKey("music"),
            "Brave.Music",
            PlaybackStatus.Paused,
            MediaCommandCapabilities.All,
            observedAt,
            Timeline: new MediaTimeline(
                TimeSpan.Zero,
                TimeSpan.FromMinutes(3),
                TimeSpan.FromSeconds(30),
                observedAt));
        var application = new FakeApplication(StateWith(session))
        {
            Decision = new RouteDecision(
                RouteDecisionKind.Skipped,
                RouteReason.SeekTimelineUnavailable,
                MediaCommand.SeekAbsolute(TimeSpan.FromSeconds(75)),
                session.Key),
        };
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);
        viewModel.BeginSeekPreview();
        viewModel.PreviewSeek(TimeSpan.FromSeconds(75));

        await viewModel.CommitSeekPreviewAsync();

        Assert.Equal("0:30", viewModel.NowPlayingElapsed);
        Assert.True(viewModel.HasError);
        Assert.Contains("ML-CMD-006", viewModel.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TargetChangeCannotRetainAPendingSeekPreview()
    {
        var observedAt = DateTimeOffset.Parse("2026-08-23T06:00:00Z");
        var original = new MediaSessionSnapshot(
            new SessionKey("music"),
            "Brave.Music",
            PlaybackStatus.Paused,
            MediaCommandCapabilities.All,
            observedAt,
            Timeline: new MediaTimeline(
                TimeSpan.Zero,
                TimeSpan.FromMinutes(3),
                TimeSpan.FromSeconds(30),
                observedAt));
        var replacement = original with
        {
            Key = new SessionKey("video"),
            SourceAppUserModelId = "Brave",
            Timeline = original.Timeline! with { Position = TimeSpan.FromSeconds(20) },
        };
        var application = new FakeApplication(StateWith(original))
        {
            Decision = new RouteDecision(
                RouteDecisionKind.Routed,
                RouteReason.WindowsCurrentSession,
                Target: original.Key,
                ControlOutcome: MediaCommandOutcome.Succeeded),
        };
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);
        viewModel.BeginSeekPreview();
        viewModel.PreviewSeek(TimeSpan.FromSeconds(75));
        await viewModel.CommitSeekPreviewAsync();

        application.Publish(StateWith(replacement));

        Assert.Equal("0:20", viewModel.NowPlayingElapsed);
        Assert.True(viewModel.HasError);
        Assert.Contains("ML-CMD-009", viewModel.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SettingsCommandUsesTheDesktopNavigationSeam()
    {
        var application = new FakeApplication(MediaLockApplicationState.Initial);
        var opened = 0;
        using var viewModel = new MainWindowViewModel(
            application,
            synchronizationContext: null,
            showSettings: () => opened++);

        await viewModel.SettingsCommand.ExecuteAsync(null);

        Assert.Equal(1, opened);
    }

    [Fact]
    public async Task SessionSelectionCanBeLockedThroughTheApplicationSeam()
    {
        var session = new MediaSessionSnapshot(
            new SessionKey("music"),
            "Brave",
            PlaybackStatus.Playing,
            MediaCommandCapabilities.All,
            DateTimeOffset.Parse("2026-08-22T00:00:00Z"),
            Metadata: new MediaMetadata("Song", "Artist", null, null));
        var application = new FakeApplication(StateWith(session));
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);

        var item = Assert.Single(viewModel.Sessions);
        viewModel.SelectedSession = item;
        await viewModel.LockCommand.ExecuteAsync(null);

        Assert.Equal("Brave", item.SourceApplication);
        Assert.Equal("Song", item.Title);
        var intent = Assert.IsType<ApplicationIntent.LockSession>(Assert.Single(application.Intents));
        Assert.Equal(session.Key, intent.Session);
    }

    [Fact]
    public async Task SelectedApplicationCanBeLockedThroughTheApplicationSeam()
    {
        var session = new MediaSessionSnapshot(
            new SessionKey("music"),
            "Brave._crx_music",
            PlaybackStatus.Playing,
            MediaCommandCapabilities.All,
            DateTimeOffset.Parse("2026-08-22T00:00:00Z"));
        var application = new FakeApplication(StateWith(session));
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);
        viewModel.SelectedSession = Assert.Single(viewModel.Sessions);

        await viewModel.AppLockCommand.ExecuteAsync(null);

        var intent = Assert.IsType<ApplicationIntent.LockApplication>(
            Assert.Single(application.Intents));
        Assert.Equal("Brave._crx_music", intent.SourceAppUserModelId);
    }

    [Fact]
    public void RecoveringStateShowsAnActionableEmptyState()
    {
        var application = new FakeApplication(MediaLockApplicationState.Initial);
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);

        application.Publish(new MediaLockApplicationState(
            RouterState.Initial with
            {
                Mode = RoutingMode.SessionLock,
                Status = RouterStatus.Recovering,
                RecoveryEpoch = 7,
                Revision = 2,
            }));

        Assert.Equal("Recovering", viewModel.RoutingStatus);
        Assert.Equal("Waiting for the locked Media Session to return.", viewModel.EmptyStateText);
        Assert.False(viewModel.HasSessions);
        Assert.False(viewModel.NextCommand.CanExecute(null));
    }

    [Theory]
    [InlineData(RoutingMode.WindowsAuto)]
    [InlineData(RoutingMode.PriorityRules)]
    [InlineData(RoutingMode.AppLock)]
    [InlineData(RoutingMode.SessionLock)]
    public void ExactlyOneRoutingModeSelectionIsProjectedFromRouterMode(RoutingMode mode)
    {
        var application = new FakeApplication(new MediaLockApplicationState(
            RouterState.Initial with
            {
                Mode = mode,
                Status = mode is RoutingMode.AppLock or RoutingMode.SessionLock
                    ? RouterStatus.Recovering
                    : RouterStatus.Ready,
                Revision = 1,
            }));
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);

        Assert.Equal(mode == RoutingMode.WindowsAuto, viewModel.IsWindowsAutoMode);
        Assert.Equal(mode == RoutingMode.PriorityRules, viewModel.IsPriorityRulesMode);
        Assert.Equal(mode == RoutingMode.AppLock, viewModel.IsAppLockMode);
        Assert.Equal(mode == RoutingMode.SessionLock, viewModel.IsSessionLockMode);
    }

    [Fact]
    public async Task WindowsAutoCanPersistAFallbackWhenTheStartupModeDiffers()
    {
        var application = new FakeApplication(new MediaLockApplicationState(
            RouterState.Initial,
            MediaLockProblem.Warning(MediaLockProblemId.DefaultAppLockTargetInvalid),
            MediaLockSettings.Default with
            {
                DefaultRoutingMode = RoutingMode.AppLock,
            }));
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);

        Assert.True(viewModel.IsWindowsAutoMode);
        Assert.True(viewModel.WindowsAutoCommand.CanExecute(null));

        await viewModel.WindowsAutoCommand.ExecuteAsync(null);

        Assert.IsType<ApplicationIntent.UseWindowsAuto>(Assert.Single(application.Intents));
    }

    [Theory]
    [InlineData(RoutingMode.AppLock)]
    [InlineData(RoutingMode.SessionLock)]
    public void LockedTargetSelectionReturnsAfterRecoveryWithANewSessionKey(RoutingMode mode)
    {
        var observedAt = DateTimeOffset.Parse("2026-08-23T10:00:00Z");
        var brave = new MediaSessionSnapshot(
            new SessionKey("video"),
            "Brave",
            PlaybackStatus.Paused,
            MediaCommandCapabilities.All,
            observedAt);
        var music = new MediaSessionSnapshot(
            new SessionKey("music-old"),
            "Brave._crx_music",
            PlaybackStatus.Playing,
            MediaCommandCapabilities.All,
            observedAt);
        var fingerprint = SessionFingerprint.From(music);
        var application = new FakeApplication(new MediaLockApplicationState(
            RouterState.Initial with
            {
                Mode = mode,
                Status = RouterStatus.Locked,
                Sessions = [brave, music],
                LockedTarget = new LockedTarget(fingerprint, music.Key),
                Revision = 1,
            }));
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);
        viewModel.SelectedSession = Assert.Single(
            viewModel.Sessions,
            session => session.Key == music.Key);

        application.Publish(application.State with
        {
            Router = application.State.Router with
            {
                Status = RouterStatus.Recovering,
                Sessions = [brave],
                LockedTarget = new LockedTarget(fingerprint, ResolvedSession: null),
                RecoveryEpoch = 2,
                Revision = 2,
            },
        });
        application.Publish(application.State with
        {
            Router = application.State.Router with { Revision = 3 },
        });

        Assert.Null(viewModel.SelectedSession);
        Assert.False(viewModel.LockCommand.CanExecute(null));
        Assert.False(viewModel.AppLockCommand.CanExecute(null));
        Assert.Equal("Brave._crx_music", viewModel.CurrentTargetSourceDetails);

        var recovered = music with { Key = new SessionKey("music-new") };
        application.Publish(application.State with
        {
            Router = application.State.Router with
            {
                Status = RouterStatus.Locked,
                Sessions = [brave, recovered],
                LockedTarget = new LockedTarget(fingerprint, recovered.Key),
                RecoveryEpoch = null,
                Revision = 4,
            },
        });

        Assert.Equal(recovered.Key, viewModel.SelectedSession?.Key);
    }

    [Fact]
    public void ExplicitSelectionDuringRecoveryIsNotOverriddenByTheRecoveredTarget()
    {
        var observedAt = DateTimeOffset.Parse("2026-08-23T10:00:00Z");
        var brave = new MediaSessionSnapshot(
            new SessionKey("video"),
            "Brave",
            PlaybackStatus.Paused,
            MediaCommandCapabilities.All,
            observedAt);
        var music = new MediaSessionSnapshot(
            new SessionKey("music-old"),
            "Brave._crx_music",
            PlaybackStatus.Playing,
            MediaCommandCapabilities.All,
            observedAt);
        var fingerprint = SessionFingerprint.From(music);
        var application = new FakeApplication(new MediaLockApplicationState(
            RouterState.Initial with
            {
                Mode = RoutingMode.AppLock,
                Status = RouterStatus.Locked,
                Sessions = [brave, music],
                LockedTarget = new LockedTarget(fingerprint, music.Key),
                Revision = 1,
            }));
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);
        viewModel.SelectedSession = Assert.Single(
            viewModel.Sessions,
            session => session.Key == music.Key);
        application.Publish(application.State with
        {
            Router = application.State.Router with
            {
                Status = RouterStatus.Recovering,
                Sessions = [brave],
                LockedTarget = new LockedTarget(fingerprint, ResolvedSession: null),
                RecoveryEpoch = 2,
                Revision = 2,
            },
        });
        viewModel.SelectedSession = Assert.Single(viewModel.Sessions);

        var recovered = music with { Key = new SessionKey("music-new") };
        application.Publish(application.State with
        {
            Router = application.State.Router with
            {
                Status = RouterStatus.Locked,
                Sessions = [brave, recovered],
                LockedTarget = new LockedTarget(fingerprint, recovered.Key),
                RecoveryEpoch = null,
                Revision = 3,
            },
        });

        Assert.Equal(brave.Key, viewModel.SelectedSession?.Key);
    }

    [Theory]
    [InlineData(RoutingMode.WindowsAuto)]
    [InlineData(RoutingMode.PriorityRules)]
    public void AutomaticModesRestoreTheSelectionBookmarkInsteadOfFallingBackToTheFirstRow(
        RoutingMode mode)
    {
        var observedAt = DateTimeOffset.Parse("2026-08-23T10:00:00Z");
        var brave = new MediaSessionSnapshot(
            new SessionKey("video"),
            "Brave",
            PlaybackStatus.Paused,
            MediaCommandCapabilities.All,
            observedAt);
        var music = new MediaSessionSnapshot(
            new SessionKey("music"),
            "Brave._crx_music",
            PlaybackStatus.Playing,
            MediaCommandCapabilities.All,
            observedAt);
        var application = new FakeApplication(new MediaLockApplicationState(
            RouterState.Initial with
            {
                Mode = mode,
                Status = RouterStatus.Ready,
                Sessions = [brave, music],
                WindowsCurrentSession = brave.Key,
                Revision = 1,
            }));
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);
        viewModel.SelectedSession = Assert.Single(
            viewModel.Sessions,
            session => session.Key == music.Key);

        application.Publish(application.State with
        {
            Router = application.State.Router with
            {
                Sessions = [brave],
                Revision = 2,
            },
        });
        Assert.Null(viewModel.SelectedSession);

        application.Publish(application.State with
        {
            Router = application.State.Router with { Revision = 3 },
        });
        Assert.Null(viewModel.SelectedSession);

        var recovered = music with { Key = new SessionKey("music-new") };
        application.Publish(application.State with
        {
            Router = application.State.Router with
            {
                Sessions = [brave, recovered],
                Revision = 4,
            },
        });

        Assert.Equal(recovered.Key, viewModel.SelectedSession?.Key);
    }

    [Theory]
    [InlineData(RoutingMode.WindowsAuto)]
    [InlineData(RoutingMode.PriorityRules)]
    public void ExpiredSelectionBookmarkStaysUnselectedWhenTheSessionReturns(RoutingMode mode)
    {
        var observedAt = DateTimeOffset.Parse("2026-08-23T10:00:00Z");
        var clock = new TestTimeProvider(observedAt);
        var brave = new MediaSessionSnapshot(
            new SessionKey("video"),
            "Brave",
            PlaybackStatus.Paused,
            MediaCommandCapabilities.All,
            observedAt);
        var music = new MediaSessionSnapshot(
            new SessionKey("music"),
            "Brave._crx_music",
            PlaybackStatus.Playing,
            MediaCommandCapabilities.All,
            observedAt);
        var application = new FakeApplication(new MediaLockApplicationState(
            RouterState.Initial with
            {
                Mode = mode,
                Status = RouterStatus.Ready,
                Sessions = [brave, music],
                WindowsCurrentSession = brave.Key,
                Revision = 1,
            }));
        using var viewModel = new MainWindowViewModel(
            application,
            synchronizationContext: null,
            timeProvider: clock);
        viewModel.SelectedSession = Assert.Single(
            viewModel.Sessions,
            session => session.Key == music.Key);
        application.Publish(application.State with
        {
            Router = application.State.Router with
            {
                Sessions = [brave],
                Revision = 2,
            },
        });
        clock.Advance(TimeSpan.FromSeconds(15.1));

        viewModel.RefreshTimeline();
        var recovered = music with { Key = new SessionKey("music-new") };
        application.Publish(application.State with
        {
            Router = application.State.Router with
            {
                Sessions = [brave, recovered],
                Revision = 3,
            },
        });

        Assert.Null(viewModel.SelectedSession);
    }

    [Theory]
    [InlineData(RoutingMode.WindowsAuto)]
    [InlineData(RoutingMode.PriorityRules)]
    public void ExplicitSelectionReplacesTheAutomaticModeBookmark(RoutingMode mode)
    {
        var observedAt = DateTimeOffset.Parse("2026-08-23T10:00:00Z");
        var brave = new MediaSessionSnapshot(
            new SessionKey("video"),
            "Brave",
            PlaybackStatus.Paused,
            MediaCommandCapabilities.All,
            observedAt);
        var music = new MediaSessionSnapshot(
            new SessionKey("music"),
            "Brave._crx_music",
            PlaybackStatus.Playing,
            MediaCommandCapabilities.All,
            observedAt);
        var application = new FakeApplication(new MediaLockApplicationState(
            RouterState.Initial with
            {
                Mode = mode,
                Status = RouterStatus.Ready,
                Sessions = [brave, music],
                WindowsCurrentSession = brave.Key,
                Revision = 1,
            }));
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);
        viewModel.SelectedSession = Assert.Single(
            viewModel.Sessions,
            session => session.Key == music.Key);
        application.Publish(application.State with
        {
            Router = application.State.Router with
            {
                Sessions = [brave],
                Revision = 2,
            },
        });
        viewModel.SelectedSession = Assert.Single(viewModel.Sessions);

        var recovered = music with { Key = new SessionKey("music-new") };
        application.Publish(application.State with
        {
            Router = application.State.Router with
            {
                Sessions = [brave, recovered],
                Revision = 3,
            },
        });

        Assert.Equal(brave.Key, viewModel.SelectedSession?.Key);
    }

    [Fact]
    public void UnlockedSelectionDoesNotGuessBetweenSameSourceSuccessors()
    {
        var observedAt = DateTimeOffset.Parse("2026-08-23T10:00:00Z");
        var selected = new MediaSessionSnapshot(
            new SessionKey("brave-old"),
            "Brave",
            PlaybackStatus.Paused,
            MediaCommandCapabilities.All,
            observedAt);
        var application = new FakeApplication(new MediaLockApplicationState(
            RouterState.Initial with
            {
                Sessions = [selected],
                WindowsCurrentSession = selected.Key,
                Revision = 1,
            }));
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);
        viewModel.SelectedSession = Assert.Single(viewModel.Sessions);

        application.Publish(application.State with
        {
            Router = application.State.Router with
            {
                Sessions =
                [
                    selected with { Key = new SessionKey("brave-new-1") },
                    selected with { Key = new SessionKey("brave-new-2") },
                ],
                WindowsCurrentSession = new SessionKey("brave-new-1"),
                Revision = 2,
            },
        });

        Assert.Null(viewModel.SelectedSession);
    }

    [Fact]
    public void AppLockIsExplicitInTheRoutingStatus()
    {
        var application = new FakeApplication(MediaLockApplicationState.Initial);
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);

        application.Publish(MediaLockApplicationState.Initial with
        {
            Router = RouterState.Initial with
            {
                Mode = RoutingMode.AppLock,
                Status = RouterStatus.Locked,
                Revision = 1,
            },
        });

        Assert.Equal("App Locked", viewModel.RoutingStatus);
    }

    [Fact]
    public async Task PriorityRulesCanBeActivatedThroughTheApplicationSeam()
    {
        var application = new FakeApplication(MediaLockApplicationState.Initial);
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);

        await viewModel.PriorityRulesCommand.ExecuteAsync(null);

        Assert.IsType<ApplicationIntent.UsePriorityRules>(Assert.Single(application.Intents));
    }

    [Fact]
    public void PriorityRulesAreExplicitInTheRoutingStatus()
    {
        var application = new FakeApplication(MediaLockApplicationState.Initial);
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);

        application.Publish(MediaLockApplicationState.Initial with
        {
            Router = RouterState.Initial with
            {
                Mode = RoutingMode.PriorityRules,
                Revision = 1,
            },
        });

        Assert.Equal("Priority Rules", viewModel.RoutingStatus);
    }

    [Fact]
    public void PriorityRulesWithoutATargetDoNotClaimALockedTarget()
    {
        var application = new FakeApplication(MediaLockApplicationState.Initial);
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);

        application.Publish(MediaLockApplicationState.Initial with
        {
            Router = RouterState.Initial with
            {
                Mode = RoutingMode.PriorityRules,
                Revision = 1,
            },
        });

        Assert.Equal(
            "No Priority Rule or Windows Current Session is available.",
            viewModel.TargetDescription);
    }

    [Fact]
    public void CatalogReacquisitionOverridesRoutingStatusWithActionableState()
    {
        var application = new FakeApplication(MediaLockApplicationState.Initial);
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);

        application.Publish(MediaLockApplicationState.Initial with
        {
            CatalogStatus = MediaSessionCatalogStatus.Reacquiring,
        });

        Assert.Equal("Reacquiring", viewModel.RoutingStatus);
        Assert.Equal(
            "Reacquiring media sessions after Windows resumed.",
            viewModel.EmptyStateText);
        Assert.False(viewModel.NextCommand.CanExecute(null));
    }

    [Fact]
    public async Task ManualCommandUsesResolvedTargetCapabilities()
    {
        var session = new MediaSessionSnapshot(
            new SessionKey("music"),
            "Brave",
            PlaybackStatus.Playing,
            MediaCommandCapabilities.Next,
            DateTimeOffset.Parse("2026-08-22T00:00:00Z"));
        var application = new FakeApplication(new MediaLockApplicationState(
            StateWith(session).Router with
            {
                Mode = RoutingMode.SessionLock,
                Status = RouterStatus.Locked,
                LockedTarget = new LockedTarget(
                    new SessionFingerprint(
                        session.Descriptor,
                        session.PlaybackStatus,
                        session.ObservedAt,
                        session.PlaybackType,
                        session.Metadata?.Title,
                        session.Metadata?.Artist),
                    session.Key),
            }));
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);

        Assert.True(viewModel.NextCommand.CanExecute(null));
        Assert.False(viewModel.PauseCommand.CanExecute(null));
        await viewModel.NextCommand.ExecuteAsync(null);

        var intent = Assert.IsType<ApplicationIntent.Route>(Assert.Single(application.Intents));
        Assert.Equal(MediaCommand.Next, intent.Command);
    }

    [Fact]
    public async Task FriendlySourceNameNeverChangesTheAppLockIdentity()
    {
        var session = new MediaSessionSnapshot(
            new SessionKey("music"),
            "Brave._crx_music",
            PlaybackStatus.Playing,
            MediaCommandCapabilities.All,
            DateTimeOffset.Parse("2026-08-26T00:00:00Z"),
            Metadata: new MediaMetadata("Song", "Artist", null, null));
        var application = new FakeApplication(StateWith(session));
        var metadata = new Dictionary<string, SourceApplicationMetadata>
        {
            [session.SourceAppUserModelId] = new("YouTube Music", "Brave Browser"),
        };
        using var viewModel = new MainWindowViewModel(
            application,
            synchronizationContext: null,
            sourceApplicationMetadataResolver: new FakeSourceApplicationMetadataResolver(metadata));

        var presented = Assert.Single(viewModel.Sessions);
        Assert.Equal("Brave._crx_music", presented.SourceApplication);
        Assert.Equal("YouTube Music — Brave Browser", presented.SourceApplicationDisplayName);
        Assert.Equal("Brave._crx_music", presented.SourceApplicationDetails);
        Assert.Equal("YouTube Music — Brave Browser — Song", viewModel.TargetDescription);

        await viewModel.AppLockCommand.ExecuteAsync(null);

        var intent = Assert.IsType<ApplicationIntent.LockApplication>(
            Assert.Single(application.Intents));
        Assert.Equal("Brave._crx_music", intent.SourceAppUserModelId);
    }

    [Fact]
    public void MainAndSettingsUsePersistedRulesToDisambiguateFriendlyNames()
    {
        var session = new MediaSessionSnapshot(
            new SessionKey("active-player"),
            "Player.Alpha",
            PlaybackStatus.Playing,
            MediaCommandCapabilities.All,
            DateTimeOffset.Parse("2026-08-26T00:00:00Z"));
        var state = StateWith(session) with
        {
            Settings = MediaLockSettings.Default with
            {
                PriorityRules = [new PriorityRule("Player.Beta")],
            },
        };
        var metadata = new Dictionary<string, SourceApplicationMetadata>
        {
            ["Player.Alpha"] = new("Player"),
            ["Player.Beta"] = new("Player"),
        };
        using var viewModel = new MainWindowViewModel(
            new FakeApplication(state),
            synchronizationContext: null,
            sourceApplicationMetadataResolver: new FakeSourceApplicationMetadataResolver(metadata));

        Assert.Equal(
            "Player — Player.Alpha",
            Assert.Single(viewModel.Sessions).SourceApplicationDisplayName);
        Assert.Equal(
            "Player — Player.Beta",
            Assert.Single(viewModel.Settings.PriorityRules).DisplayName);
    }

    [Fact]
    public void ApplicationFailureIsPresentedAsAnActionableErrorState()
    {
        var application = new FakeApplication(MediaLockApplicationState.Initial);
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);

        application.Publish(new MediaLockApplicationState(
            RouterState.Initial,
            MediaLockProblem.Error(MediaLockProblemId.CatalogUnavailable)));

        Assert.True(viewModel.HasError);
        Assert.Contains("ML-CAT-002", viewModel.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void VisibleApplicationProblemImmediatelyFollowsTheUiLanguage()
    {
        UiText.Apply(UiLanguagePreference.EnglishUnitedStates);
        try
        {
            var problem = MediaLockProblem.Error(MediaLockProblemId.RuntimeStateSaveFailed);
            var application = new FakeApplication(
                new MediaLockApplicationState(RouterState.Initial, problem));
            using var viewModel = new MainWindowViewModel(
                application,
                synchronizationContext: null);

            Assert.Contains("runtime state", viewModel.ErrorMessage, StringComparison.OrdinalIgnoreCase);
            UiText.Apply(UiLanguagePreference.TraditionalChinese);

            Assert.Contains("執行期狀態", viewModel.ErrorMessage, StringComparison.Ordinal);
            Assert.Contains("ML-CFG-009", viewModel.ErrorMessage, StringComparison.Ordinal);
        }
        finally
        {
            UiText.Apply(UiLanguagePreference.EnglishUnitedStates);
        }
    }

    [Fact]
    public async Task PresentedErrorCanBeExplicitlyDismissed()
    {
        var application = new FakeApplication(MediaLockApplicationState.Initial);
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);
        application.Publish(new MediaLockApplicationState(
            RouterState.Initial,
            MediaLockProblem.Error(MediaLockProblemId.CatalogUnavailable)));

        await viewModel.DismissErrorCommand.ExecuteAsync(null);

        Assert.False(viewModel.HasError);
        Assert.Null(viewModel.ErrorMessage);
    }

    [Fact]
    public async Task DismissedApplicationErrorDoesNotReturnUntilItClearsAndRecurs()
    {
        var warning = MediaLockProblem.Warning(MediaLockProblemId.DefaultAppLockTargetInvalid);
        var initial = new MediaLockApplicationState(RouterState.Initial, warning);
        var application = new FakeApplication(initial);
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);

        await viewModel.DismissErrorCommand.ExecuteAsync(null);
        application.Publish(initial with
        {
            Router = initial.Router with { Revision = 1 },
        });

        Assert.False(viewModel.HasError);
        Assert.Null(viewModel.ErrorMessage);

        application.Publish(initial with
        {
            Router = initial.Router with { Revision = 2 },
            Problem = null,
        });
        application.Publish(initial with
        {
            Router = initial.Router with { Revision = 3 },
            Problem = MediaLockProblem.Warning(MediaLockProblemId.DefaultAppLockTargetInvalid),
        });

        Assert.True(viewModel.HasError);
        Assert.Contains("ML-CFG-004", viewModel.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FailedManualControlIsPresentedInsteadOfBeingSwallowed()
    {
        var session = new MediaSessionSnapshot(
            new SessionKey("music"),
            "Brave",
            PlaybackStatus.Playing,
            MediaCommandCapabilities.Next,
            DateTimeOffset.Parse("2026-08-22T00:00:00Z"));
        var application = new FakeApplication(StateWith(session))
        {
            Decision = new RouteDecision(
                RouteDecisionKind.Failed,
                RouteReason.ControlFailed,
                MediaCommand.Next,
                session.Key,
                ExceptionType: typeof(InvalidOperationException).FullName),
        };
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);

        await viewModel.NextCommand.ExecuteAsync(null);

        Assert.True(viewModel.HasError);
        Assert.Contains("ML-CMD-001", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.DoesNotContain("GSMTC control failed", viewModel.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ApplicationExceptionBecomesUiErrorInsteadOfEscapingTheCommand()
    {
        var session = new MediaSessionSnapshot(
            new SessionKey("music"),
            "Brave",
            PlaybackStatus.Playing,
            MediaCommandCapabilities.Next,
            DateTimeOffset.Parse("2026-08-22T00:00:00Z"));
        var application = new FakeApplication(StateWith(session))
        {
            DispatchException = new InvalidOperationException("Session changed before lock."),
        };
        using var viewModel = new MainWindowViewModel(application, synchronizationContext: null);

        await viewModel.NextCommand.ExecuteAsync(null);

        Assert.True(viewModel.HasError);
        Assert.Contains("ML-APP-003", viewModel.ErrorMessage, StringComparison.Ordinal);
        Assert.DoesNotContain("Session changed before lock", viewModel.ErrorMessage, StringComparison.Ordinal);
    }

    private static MediaLockApplicationState StateWith(MediaSessionSnapshot session) => new(
        RouterState.Initial with
        {
            Sessions = [session],
            WindowsCurrentSession = session.Key,
            Revision = 1,
        });

    private sealed class FakeApplication(MediaLockApplicationState state) : IMediaLockApplication
    {
        public event EventHandler<MediaLockApplicationStateChangedEventArgs>? StateChanged;

        public List<ApplicationIntent> Intents { get; } = [];

        public RouteDecision Decision { get; set; } = RouteDecision.StateUpdated;

        public Exception? DispatchException { get; set; }

        public MediaLockApplicationState State { get; private set; } = state;

        public string? LastReportedProblemCode { get; private set; }

        public ValueTask StartAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask<ApplicationResult> DispatchAsync(
            ApplicationIntent intent,
            CancellationToken cancellationToken)
        {
            if (DispatchException is not null)
            {
                throw DispatchException;
            }

            Intents.Add(intent);
            return ValueTask.FromResult(new ApplicationResult(State, Decision));
        }

        public ValueTask ReportProblemAsync(
            MediaLockProblem problem,
            CancellationToken cancellationToken)
        {
            LastReportedProblemCode = problem.Code;
            return ValueTask.CompletedTask;
        }

        public void Publish(MediaLockApplicationState next)
        {
            State = next;
            StateChanged?.Invoke(this, new MediaLockApplicationStateChangedEventArgs(next));
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class TestTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        private DateTimeOffset current = utcNow;
        private long timestamp;

        public override DateTimeOffset GetUtcNow() => current;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => timestamp;

        public void Advance(TimeSpan amount)
        {
            current += amount;
            timestamp += amount.Ticks;
        }

        public void AdjustUtc(TimeSpan amount) => current += amount;
    }

    private sealed class RecordingPlaybackStateLockFeedback : IPlaybackStateLockFeedback
    {
        public int PlayCount { get; private set; }

        public void PlayOverrideReleasedSound() => PlayCount++;
    }

}
