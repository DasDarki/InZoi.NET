using System.Collections.Concurrent;
using System.Globalization;

namespace InZoi.Api;

internal static class InteractionMenuBridge
{
    public const string ModId = "InZoiNet";
    private const string TriggerPrefix = "Entry";

    private static readonly ConcurrentDictionary<int, InteractionMenuEntry> Entries = new();
    private static readonly ConcurrentQueue<(int Id, string Context)> Pending = new();
    private static int _lastId;

    public static bool HasConditions => Entries.Values.Any(entry => entry.IsVisible is not null);

    public static void Add(InteractionMenuEntry entry) => Entries[Interlocked.Increment(ref _lastId)] = entry;

    public static void Remove(InteractionMenuEntry entry)
    {
        foreach (var (id, candidate) in Entries)
        {
            if (candidate == entry)
            {
                Entries.TryRemove(id, out _);
            }
        }
    }

    public static bool HasEntries(string target)
    {
        var kind = InteractionMenuContext.ParseKind(target);
        return Entries.Values.Any(entry => (entry.Targets & kind) != 0);
    }

    public static IReadOnlyList<(string TriggerId, InteractionMenuEntry Entry)> GetEntries(InteractionMenuContext context) =>
    [
        .. Entries
            .OrderBy(entry => entry.Key)
            .Where(entry => entry.Value.IsAvailable(context))
            .Select(entry => (TriggerPrefix + entry.Key.ToString(CultureInfo.InvariantCulture), entry.Value))
    ];

    public static bool Select(string triggerId, string context)
    {
        if (!triggerId.StartsWith(TriggerPrefix, StringComparison.OrdinalIgnoreCase)
            || !int.TryParse(triggerId.AsSpan(TriggerPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var id)
            || !Entries.ContainsKey(id))
        {
            return false;
        }

        if (!Pending.Contains((id, context)))
        {
            Pending.Enqueue((id, context));
        }

        return true;
    }

    public static void DispatchPending()
    {
        for (var remaining = Pending.Count; remaining > 0 && Pending.TryDequeue(out var selection); remaining--)
        {
            if (Entries.TryGetValue(selection.Id, out var entry))
            {
                _ = entry.SelectAsync(selection.Context);
            }
        }
    }
}
