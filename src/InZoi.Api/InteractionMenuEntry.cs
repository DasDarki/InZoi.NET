using System.Text.Json.Nodes;
using UE4SS;

namespace InZoi.Api;

public sealed class InteractionMenuEntry : IDisposable
{
    private readonly InteractionMenu _menu;
    private readonly Func<InteractionSelection, Task> _selected;

    internal InteractionMenuEntry(InteractionMenu menu, string label, Func<InteractionSelection, Task> selected)
    {
        _menu = menu;
        _selected = selected;
        Label = label;
    }

    public string Label { get; set; }

    public InteractionTargets Targets { get; set; } = InteractionTargets.Characters;

    public bool IsAtTop { get; set; }

    public Func<InteractionMenuContext, bool>? IsVisible { get; set; }

    internal string GroupName => _menu.GroupName;

    public void Dispose() => InteractionMenuBridge.Remove(this);

    internal bool IsAvailable(InteractionMenuContext context)
    {
        if ((Targets & context.Kind) == 0)
        {
            return false;
        }

        try
        {
            return IsVisible?.Invoke(context.For(_menu.Game)) ?? true;
        }
        catch (Exception exception)
        {
            _menu.Log.Error($"The visibility check of the menu entry '{Label}' failed", exception);
            return false;
        }
    }

    internal async Task SelectAsync(string json)
    {
        try
        {
            var values = JsonNode.Parse(json)!;
            await _selected(new InteractionSelection(
                _menu.Game.GetZoi(values["selfEntityId"]!.GetValue<long>()),
                new Entity(_menu.Game, values["targetEntityId"]!.GetValue<long>()),
                values["targetName"]?.GetValue<string>()));
        }
        catch (Exception exception)
        {
            _menu.Log.Error($"The menu entry '{Label}' failed", exception);
        }
    }
}
