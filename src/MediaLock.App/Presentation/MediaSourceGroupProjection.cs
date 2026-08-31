using MediaLock.App.ViewModels;

namespace MediaLock.App.Presentation;

internal static class MediaSourceGroupProjection
{
    public static IReadOnlyList<MediaSourceGroupViewModel> Create(
        IReadOnlyList<SessionItemViewModel> sessions,
        IReadOnlyList<BrowserTargetItemViewModel> browserTargets,
        IReadOnlyDictionary<string, bool>? expandedState = null)
    {
        var builders = new List<GroupBuilder>();
        var groupsByKey = new Dictionary<string, GroupBuilder>(StringComparer.Ordinal);

        foreach (var session in sessions)
        {
            var key = SessionGroupKey(session.SourceApplication);
            var group = GetOrAdd(
                builders,
                groupsByKey,
                key,
                session.SourceApplicationDisplayName);
            group.SourceApplication ??= session.SourceApplication;
            group.Sessions.Add(session);
        }

        foreach (var target in browserTargets)
        {
            var sourceGroup = target.SourceGroup;
            var sourceGroupDisplayName = sourceGroup?.DisplayName;
            GroupBuilder? group = null;
            if (sourceGroup is not null &&
                IsSupportedBrowserFamilyGroup(sourceGroup.Key) &&
                groupsByKey.TryGetValue(sourceGroup.Key, out var matchingSessionGroup) &&
                matchingSessionGroup.Sessions.Count > 0)
            {
                group = matchingSessionGroup;
            }

            if (group is null)
            {
                var key = target.SourceGroup?.Key ?? $"browser-target:{target.Id}";
                var displayName = sourceGroupDisplayName ?? target.SourceDisplayName;
                group = GetOrAdd(builders, groupsByKey, key, displayName);
            }

            group.BrowserTargets.Add(target);
        }

        return builders
            .Select(builder => new MediaSourceGroupViewModel(
                builder.Key,
                builder.DisplayName,
                builder.SourceApplication,
                builder.BrowserTargets,
                builder.Sessions,
                expandedState?.GetValueOrDefault(builder.Key) ?? true))
            .ToArray();
    }

    private static string SessionGroupKey(string sourceApplication) => sourceApplication switch
    {
        "Brave" => "browser-family:brave",
        "Chrome" => "browser-family:chrome",
        _ => $"gsmtc-application:{sourceApplication}",
    };

    private static bool IsSupportedBrowserFamilyGroup(string key) => key is
        "browser-family:brave" or
        "browser-family:chrome";

    private static GroupBuilder GetOrAdd(
        ICollection<GroupBuilder> builders,
        IDictionary<string, GroupBuilder> groupsByKey,
        string key,
        string displayName)
    {
        if (groupsByKey.TryGetValue(key, out var existing))
        {
            return existing;
        }

        var created = new GroupBuilder(key, displayName);
        builders.Add(created);
        groupsByKey.Add(key, created);
        return created;
    }

    private sealed class GroupBuilder(string key, string displayName)
    {
        public string Key { get; } = key;

        public string DisplayName { get; } = displayName;

        public string? SourceApplication { get; set; }

        public List<BrowserTargetItemViewModel> BrowserTargets { get; } = [];

        public List<SessionItemViewModel> Sessions { get; } = [];
    }
}
