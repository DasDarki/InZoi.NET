using UE4SS;
using Xunit;

namespace InZoi.Api.Tests;

public sealed class InteractionMenuTests : IDisposable
{
    private readonly InZoiGame _game = new(new Log("Test"), new FakeDispatcher(""));

    [Fact]
    public void ShowsEntriesForMatchingTargets()
    {
        _game.InteractionMenu.Add("Talk", _ => { }).IsVisible = context => !context.IsSelf;
        var sit = _game.InteractionMenu.Add("Sit", _ => { });
        sit.Targets = InteractionTargets.Objects;
        sit.IsVisible = context => context.Category == "Chair" && context.Tags.Contains("Seat");

        Assert.Equal(["Talk"], GetLabels("character", """{"isSelf":false}"""));
        Assert.Empty(GetLabels("character", """{"isSelf":true}"""));
        Assert.Equal(["Sit"], GetLabels("object", """{"isSelf":false,"objectCategory":"Chair","objectTags":["Seat"]}"""));
        Assert.False(InteractionMenuBridge.HasEntries("vehicle"));
    }

    [Fact]
    public void PassesSelectionsToTheEntry()
    {
        var selections = new List<InteractionSelection>();
        _game.InteractionMenu.Add("Talk", selections.Add);
        var (triggerId, _) = Assert.Single(InteractionMenuBridge.GetEntries("character", "{}"));

        Assert.True(InteractionMenuBridge.Select(triggerId, """{"targetEntityId":7,"selfEntityId":42}"""));
        Assert.Empty(selections);
        InteractionMenuBridge.DispatchPending();

        var selection = Assert.Single(selections);
        Assert.Equal(42, selection.Actor.Id);
        Assert.Equal(7, selection.Target.Id);
        Assert.False(InteractionMenuBridge.Select("Unknown", "{}"));
    }

    [Fact]
    public void IgnoresRepeatedReportsOfTheSameClick()
    {
        const string context = """{"targetEntityId":7,"selfEntityId":42}""";
        var count = 0;
        _game.InteractionMenu.Add("Talk", _ => { count++; });
        var (triggerId, _) = Assert.Single(InteractionMenuBridge.GetEntries("character", "{}"));

        Assert.True(InteractionMenuBridge.Select(triggerId, context));
        Assert.True(InteractionMenuBridge.Select(triggerId, context));
        InteractionMenuBridge.DispatchPending();
        Assert.Equal(1, count);

        InteractionMenuBridge.Select(triggerId, context);
        InteractionMenuBridge.DispatchPending();
        Assert.Equal(2, count);
    }

    [Fact]
    public void RemovesEntriesWithTheGame()
    {
        _game.InteractionMenu.Add("Talk", _ => { }).Dispose();
        _game.InteractionMenu.Add("Walk", _ => { });
        Assert.Equal(["Walk"], GetLabels("character", "{}"));

        _game.Dispose();
        Assert.False(InteractionMenuBridge.HasEntries("character"));
    }

    public void Dispose() => _game.Dispose();

    private static IEnumerable<string> GetLabels(string target, string context) =>
        InteractionMenuBridge.GetEntries(target, context).Select(item => item.Entry.Label);
}
