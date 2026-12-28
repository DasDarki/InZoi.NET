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
        var kind = InteractionMenuContext.ParseTarget(target);
        return Entries.Values.Any(entry => (entry.Targets & kind) != 0);
    }

    public static IReadOnlyList<(string TriggerId, InteractionMenuEntry Entry)> GetEntries(string target, string context)
    {
        if (!HasEntries(target))
        {
            return [];
        }

        var parsed = InteractionMenuContext.Parse(target, context);
        return
        [
            .. Entries
                .OrderBy(entry => entry.Key)
                .Where(entry => entry.Value.IsAvailable(parsed))
                .Select(entry => (TriggerPrefix + entry.Key.ToString(CultureInfo.InvariantCulture), entry.Value))
        ];
    }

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
