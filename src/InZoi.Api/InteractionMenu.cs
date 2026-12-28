using UE4SS;

namespace InZoi.Api;

public sealed class InteractionMenu : IDisposable
{
    private readonly List<InteractionMenuEntry> _entries = [];

    internal InteractionMenu(InZoiGame game, Log log, string groupName)
    {
        Game = game;
        Log = log;
        GroupName = groupName;
    }

    public string GroupName { get; set; }

    internal InZoiGame Game { get; }

    internal Log Log { get; }

    public InteractionMenuEntry Add(string label, Action<InteractionSelection> selected) => Add(label, selection =>
    {
        selected(selection);
        return Task.CompletedTask;
    });

    public InteractionMenuEntry Add(string label, Func<InteractionSelection, Task> selected)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(selected);
        var entry = new InteractionMenuEntry(this, label, selected);
        _entries.Add(entry);
        InteractionMenuBridge.Add(entry);
        return entry;
    }

    public void Dispose()
    {
        foreach (var entry in _entries)
        {
            entry.Dispose();
        }

        _entries.Clear();
    }
}
