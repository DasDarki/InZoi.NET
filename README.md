# InZoi.NET

A C# API for inZOI mods, built on [UE4SS.NET](https://github.com/DasDarki/UE4SS.NET).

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

## Characters

`Character.Spawn` creates a character that does not belong to the simulation. It has no needs, no household and no autonomy, and it is invisible until it gets an appearance:

```csharp
var character = Character.Spawn(player.FindActor()!, new Vector(x, y, z), yaw);
character.ApplyAppearance(player.FindActor()!.ExportAppearance());
character.Destroy();
```

- `ExportAppearance` returns head, body, hair and clothes as text. `ApplyAppearance` also works on characters of the simulation.
- `Character.CreateRandomAppearance` returns an appearance of any age.
- Check appearances from untrusted sources before you apply them.
- Call these methods on the game thread, and destroy spawned characters when the mod is unloaded.

## Character creator

`game.Creator` opens the character creator of the game and controls how it ends:

```csharp
using var interception = game.Creator.Intercept(result =>
{
    result.SkipOriginal();
    _ = HandleAsync(game, result);
});
await game.Creator.OpenAsync();
```

- `Intercept` hooks the native completion function of the editor. `CreatorCompletion.IsConfirmed` is `true` after confirm and `false` after cancel or discard. Call `SkipOriginal` to prevent the game from loading, saving and applying; otherwise the game runs normal completion. Only one mod can intercept at a time.
- `OpenAsync` calls `ExecuteCharacterCustomize` and waits until the editor is open and loaded.
- `Read` returns `CreatorData` with the name, the stable ids `AgeId`, `TraitId`, `AmbitionId` and the appearance of the edited character. The age id is the growth step such as `Youth`, the trait and ambition ids are the names of the game such as `Peacemaker` and `BakingMaster`. The appearance comes from `BP_B1AppearanceCharacter_C`.
- `CloseAsync` closes the editor through the UI of the game and answers the save prompt with discard. It waits until the editor is closed. An interception that is still active calls the original completion while the editor closes.
- Dispose the interception when the mod unloads or before the normal close. The native pattern and the popup names can change with a game update; `EntryPointNotFoundException` means the version is not supported yet.
- Call these methods on the game thread. After an `await` the mod continues on the game thread.

## Objects

`GameObject.Create` places an object of the catalog anywhere in the world, without the build mode. Zois can use it like every other object:

```csharp
var sofa = GameObject.Create(game, "Sofa01", new Vector(x, y, z), yaw);
sofa?.Destroy();
```

- The result is `null` when the game does not know the id.
- Pass the entity of a site from `game.World.GetLoadedSitesAsync` to add the object to that site. Only then players can edit it in the build mode.
- `FindActor` returns the visible Unreal actor. It appears a few frames later, and it carries the scale.
- `FindLocation` returns the place of an object, even while it has no visible actor, and `null` when the object does not exist.
- The game may save created objects, also in automatic saves. Remember their ids and places if they must not stay in a save.
- Call `zoi.Movement.ResetZoiAsync(false)` for a Zoi that uses the object when you destroy it. Otherwise the Zoi keeps sitting in the air.
- An `EntryPointNotFoundException` means that the game version is not supported yet.
- Call these methods on the game thread, and destroy created objects when the mod is unloaded.

## Buildings

`SiteLayout` reads and replaces the walls, floors, roofs and their materials on a site as text:

```csharp
var layout = SiteLayout.Export("RedCity_Residence_Free03");
SiteLayout.Apply("RedCity_Residence_Free03", layout);
```

- Doors, windows, stairs, fences and roof parts are objects, so the text does not contain them. Create them with `GameObject.Create` and the entity of the site.
- `SiteLayout.Attach` connects an object that was created later with the building. Doors and windows cut their opening into the wall.
- `ObjectDesign.Export` and `ObjectDesign.Apply` do the same for the colors, materials and sizes of a single object.
- Check texts from untrusted sources before you apply them. The game does not validate them.
- Call these methods on the game thread, and never while the player is in the build mode.

## Money

`game.FindMoney()` returns the balance of the current household, and `game.Currency.AddMoneyAsync` changes it. Other currencies are listed in `CurrencyIds`.

## Saving, loading and rescues

`game.BlockSaving()` stops every way of saving, also automatic saves, until the result is disposed:

```csharp
using var blockade = game.BlockSaving();
```

- The game behaves as if saving is not possible at the moment.
- `game.BlockLoading()` does the same for loading a save. Leaving to the start screen still works.
- `game.HideCommandMessages()` hides the message that the game shows for every command.
- `game.FilterRescues` decides about every Zoi that the game wants to move to a safe place, for example after the build mode or when it is stuck. Only one mod can do that at a time. The game asks on its simulation thread, so only compare ids there and use `GameThread.Post` for everything else.
- Call these methods on the game thread, and dispose the result when the mod is unloaded.

## Interaction menu

Mods add their own entries to the menu that opens when a Zoi, an object or a vehicle is clicked:

```csharp
var entry = game.InteractionMenu.Add("Give a present", async selection =>
{
    await selection.Actor.Emotion.SetAsync(EmotionIds.Excited);
    await selection.Target.AsZoi().Emotion.SetAsync(EmotionIds.Excited);
});
entry.Targets = InteractionTargets.Characters;
entry.IsVisible = context => context.AreAdults && context.Relationship is { IsFamily: false, Friendship: > 20 };
```

- `Targets` is `Characters` by default, `IsAtTop` moves the entry to the start of the list.
- `IsVisible` runs whenever the menu opens. It knows the target, the active Zoi, the age of both and their relationship. For objects it also knows their id, category and tags.
- `Relationship` is refreshed once per second. It is `null` until the first answer of the game, and for everything that is not another Zoi. An unknown age never counts as adult.
- Check conditions that must hold again after the selection, because the game continues while the menu is open.
- Entries disappear when the mod is unloaded. Dispose an entry to remove it earlier.

## Rules

- Every method that talks to the game is asynchronous. Many answers arrive in a later tick, so blocking with `.Result` or `.Wait()` on the game thread freezes the game.
- After an `await` the mod continues on the game thread.
- When the game refuses a call, the method throws a `CommandException` with the message of the game.
- Event subscriptions end when the mod is unloaded. Dispose the returned object to end one earlier.

## How it talks to the game

`InZoi.Api` runs inside the game process and calls the native functions of the game directly:

- Commands go to the command dispatcher that the game uses for its own tools. The game moves simulation commands to the simulation thread and calls back when they are done, usually one tick later.
- Events come from the event bus of the game. They arrive on the simulation thread and are passed to mods on the game thread.

No server, script or file is involved. The functions are found by byte patterns in `NativeCommandDispatcher` and `NativeEventBus`. Menu entries use the interface through which the game asks its UI mods for entries, see `NativeInteractionMenu`. If a game update changes them, the log names the missing part and the pattern has to be updated.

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

## Package

```xml
<PackageReference Include="InZoi.NET" Version="VERSION" ExcludeAssets="runtime" />
```

`ExcludeAssets` keeps the assembly out of the mod folder, because the game already has it loaded. A tag such as `v1.2.3` publishes that version to NuGet.

## License

[MIT](LICENSE)
