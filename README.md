# InZoi.NET

A C# API for inZOI mods, built on [UE4SS.NET](../UE4SS.NET).

```csharp
public sealed class MyMod : Mod
{
    protected override void OnLoad()
    {
        var game = InZoiGame.For(this);
        game.Events.OnZoiMarried(payload => Log.Info($"{payload.EntityId} married"));
        Keyboard.Bind(Key.F6, KeyModifiers.Control | KeyModifiers.Shift, () => _ = HelpAsync(game));
    }

    private static async Task HelpAsync(InZoiGame game)
    {
        var player = await game.GetPlayerAsync();
        await player.Needs.SetFullAsync();
        await player.Emotion.SetAsync(EmotionIds.Excited);
        player.Events.OnSkillLevelChanged(payload => _ = game.Currency.AddMoneyAsync(1000));
    }
}
```

## Objects

- `InZoiGame` is the entry point. It holds everything that does not belong to one entity, for example `Weather`, `Currency` or `World`.
- `Zoi`, `GameObject`, `Vehicle`, `Household` and `Business` are thin references to an id. Creating one costs nothing, and two references to the same id are equal.
- Related methods are grouped: `zoi.Needs`, `zoi.Skills`, `zoi.Relationships`.
- `SkillIds`, `EmotionIds`, `TraitIds` and similar classes contain the ids of the game data.
- `zoi.FindActor()` returns the Unreal actor of a Zoi. Call it on the game thread.

## Rules

- Every method that talks to the game is asynchronous. Many answers arrive in a later tick, so blocking with `.Result` or `.Wait()` on the game thread freezes the game.
- After an `await` the mod continues on the game thread.
- When the game refuses a call, the method throws a `CommandException` with the message of the game.
- Event subscriptions end when the mod is unloaded. Dispose the returned object to end one earlier.

## How it talks to the game

`InZoi.Api` runs inside the game process and calls the native functions of the game directly:

- Commands go to the command dispatcher that the game uses for its own tools. The game moves simulation commands to the simulation thread and calls back when they are done, usually one tick later.
- Events come from the event bus of the game. They arrive on the simulation thread and are passed to mods on the game thread.

No server, script or file is involved. The functions are found by byte patterns in `NativeCommandDispatcher` and `NativeEventBus`. If a game update changes them, the log names the missing part and the pattern has to be updated.

## Projects

| Path | Content |
| --- | --- |
| `src/InZoi.Api` | The API. `Generated` is written by the generator. |
| `src/InZoi.Sdk` | Unreal types of the game, generated from a type dump. |
| `mods/CheatMod` | Example mod. |
| `definitions` | Commands and events of the game, and the rules that turn them into classes. |
| `tools/InZoi.Generator` | Writes the API from the definitions. |

## After a game update

The generator reads the command definitions from the MCP server of the game. Press Ctrl+Shift+M in the game to open its settings, load a save, then run:

```sh
dotnet run --project tools/InZoi.Generator -- fetch definitions/configuration.json http://127.0.0.1:11212/mcp
```

## Build and test

```sh
dotnet run --project tests/InZoi.Api.Tests
INZOI_ADDRESS=http://127.0.0.1:11212/mcp dotnet run --project tests/InZoi.Api.Tests
tools/package.sh
```

The second command also calls every reading method without required parameters in the running game and compares the results with the generated types.
