using UE4SS;
using Xunit;

namespace InZoi.Api.Tests;

public sealed class CommandTests
{
    [Fact]
    public async Task PassesTheZoiAndSkipsMissingArguments()
    {
        var dispatcher = new FakeDispatcher("");
        using var game = CreateGame(dispatcher);

        await game.GetZoi(42).Needs.SetFullAsync();

        Assert.Equal("needs.set_full", dispatcher.Command);
        Assert.Equal(new Dictionary<string, string> { ["entity_id"] = "42" }, dispatcher.Arguments);
    }

    [Fact]
    public async Task ReadsEntitiesFromResults()
    {
        var dispatcher = new FakeDispatcher("""{"household_id":7,"name":"Test","members":[{"entity_id":42,"first_name":"Ada"}]}""");
        using var game = CreateGame(dispatcher);

        var result = await game.GetHousehold(7).GetMembersAsync();

        Assert.Equal(game.GetHousehold(7), result.HouseholdId);
        Assert.Equal(game.GetZoi(42), Assert.Single(result.Members).EntityId);
    }

    [Fact]
    public async Task SkipsTextInFrontOfTheResult()
    {
        var dispatcher = new FakeDispatcher("""[Info] 1 found {"household_id":7,"name":"Test"}""");
        using var game = CreateGame(dispatcher);

        Assert.Equal("Test", (await game.GetHousehold(7).GetMembersAsync()).Name);
    }

    [Fact]
    public async Task ReportsGameErrors()
    {
        var dispatcher = new FakeDispatcher("No such Zoi", isSuccess: false);
        using var game = CreateGame(dispatcher);

        var exception = await Assert.ThrowsAsync<CommandException>(() => game.GetZoi(42).Needs.SetFullAsync());

        Assert.Equal("needs.set_full: No such Zoi", exception.Message);
    }

    [Fact]
    public async Task RefusesEntitiesOutsideOfTheSimulation()
    {
        var dispatcher = new FakeDispatcher("");
        using var game = CreateGame(dispatcher);

        await Assert.ThrowsAsync<ArgumentException>(() => game.GetZoi(-1).Needs.SetFullAsync());

        Assert.NotEqual("needs.set_full", dispatcher.Command);
    }

    private static InZoiGame CreateGame(FakeDispatcher dispatcher) => new(new Log("Test"), dispatcher);
}
