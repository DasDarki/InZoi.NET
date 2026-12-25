using System.Reflection;
using UE4SS;
using Xunit;

namespace InZoi.Api.Tests;

public sealed class LiveTests(ITestOutputHelper output)
{
    private static readonly string[] ReadingPrefixes = ["Get", "List", "Scan", "Find", "Is", "Can", "Search"];

    [Fact]
    public async Task EveryReadingMethodMatchesTheRunningGame()
    {
        if (Environment.GetEnvironmentVariable("INZOI_ADDRESS") is not { } address)
        {
            return;
        }

        using var dispatcher = new ServerDispatcher(new Uri(address));
        using var game = new InZoiGame(new Log("Test"), dispatcher);
        var player = await game.GetPlayerAsync();
        var household = game.GetHousehold((await game.World.ListCharactersAsync(limit: 1)).Characters[0].HouseholdId!.Id);
        var mismatches = new List<string>();
        foreach (var owner in new object[] { game, player, household })
        {
            foreach (var target in GetTargets(owner))
            {
                foreach (var method in target.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Where(IsReading))
                {
                    var name = $"{target.GetType().Name}.{method.Name}";
                    try
                    {
                        await (Task)method.Invoke(target, [.. method.GetParameters().Select(_ => (object?)null)])!;
                        output.WriteLine($"ok {name}");
                    }
                    catch (CommandException exception) when (!exception.Message.Contains("Unexpected result"))
                    {
                        output.WriteLine($"refused {exception.Message}");
                    }
                    catch (Exception exception)
                    {
                        mismatches.Add($"{name}: {exception.Message[..Math.Min(400, exception.Message.Length)]}");
                    }
                }
            }
        }

        Assert.True(mismatches.Count == 0, string.Join(Environment.NewLine, mismatches));
    }

    private static IEnumerable<object> GetTargets(object owner) => owner.GetType()
        .GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(property => property.PropertyType.IsValueType && property.PropertyType.Name.StartsWith(owner.GetType().Name, StringComparison.Ordinal))
        .Select(property => property.GetValue(owner)!)
        .Prepend(owner);

    private static bool IsReading(MethodInfo method) =>
        method.ReturnType.IsGenericType
        && method.Name != nameof(InZoiGame.GetPlayerAsync)
        && ReadingPrefixes.Any(prefix => method.Name.StartsWith(prefix, StringComparison.Ordinal))
        && method.GetParameters().All(parameter => parameter.IsOptional);
}
