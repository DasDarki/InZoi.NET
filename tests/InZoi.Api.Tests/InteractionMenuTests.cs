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
        var (triggerId, _) = Assert.Single(InteractionMenuBridge.GetEntries(InteractionMenuContext.Parse("character", "{}")));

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
        var (triggerId, _) = Assert.Single(InteractionMenuBridge.GetEntries(InteractionMenuContext.Parse("character", "{}")));

        Assert.True(InteractionMenuBridge.Select(triggerId, context));
        Assert.True(InteractionMenuBridge.Select(triggerId, context));
        InteractionMenuBridge.DispatchPending();
        Assert.Equal(1, count);

        InteractionMenuBridge.Select(triggerId, context);
        InteractionMenuBridge.DispatchPending();
        Assert.Equal(2, count);
    }

    [Fact]
    public async Task KnowsAgeAndRelationshipOfTheTarget()
    {
        InteractionMenuContext? seen = null;
        _game.InteractionMenu.Add("Flirt", _ => { }).IsVisible = context =>
        {
            seen = context;
            return context.AreAdults && context.Relationship is { IsFamily: false, Romance: > 10 };
        };
        var dispatcher = new FakeDispatcher("""
            {"entity_id":42,"relationships":[
                {"target_id":7,"is_family":false,"stats":{"Romance":{"value":20.5,"level":1}}},
                {"target_id":8,"is_family":true,"stats":{"Romance":{"value":20.5,"level":1}}}]}
            """);
        using var game = new InZoiGame(new Log("Test"), dispatcher);
        var tracker = new InteractionActorTracker(game, new Log("Test"), _ => null);
        await tracker.RefreshAsync();
        var actor = tracker.Current! with { GrowthStep = GrowthStep.Youth };

        Assert.Single(Show(7, GrowthStep.Elderly, actor));
        Assert.Equal(42, seen!.Actor!.Id);
        Assert.Equal(7, seen.Target!.Id);
        Assert.Same(_game, seen.Target.Game);
        Assert.Empty(Show(7, GrowthStep.HighTeen, actor));
        Assert.Empty(Show(7, GrowthStep.Unknown, actor));
        Assert.Empty(Show(8, GrowthStep.Adult, actor));
        Assert.Empty(Show(9, GrowthStep.Adult, actor));
        Assert.Empty(Show(7, GrowthStep.Adult, tracker.Current));
    }

    [Fact]
    public async Task ForgetsTheActorWhenTheGameRefuses()
    {
        using var game = new InZoiGame(new Log("Test"), new FakeDispatcher("No character", isSuccess: false));
        var tracker = new InteractionActorTracker(game, new Log("Test"), _ => null);
        await tracker.RefreshAsync();

        Assert.Null(tracker.Current);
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

    private static IReadOnlyList<(string TriggerId, InteractionMenuEntry Entry)> Show(long target, GrowthStep growthStep, InteractionActor? actor) =>
        InteractionMenuBridge.GetEntries(InteractionMenuContext.Parse("character", "{}").WithTarget(target, growthStep).WithActor(actor!));

    private static IEnumerable<string> GetLabels(string target, string context) =>
        InteractionMenuBridge.GetEntries(InteractionMenuContext.Parse(target, context)).Select(item => item.Entry.Label);
}
