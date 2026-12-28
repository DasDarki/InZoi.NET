using InZoi.Api;
using UE4SS;
using UE4SS.Input;

namespace CheatMod;

public sealed class CheatMod : Mod
{
    private const KeyModifiers Modifiers = KeyModifiers.Control | KeyModifiers.Shift;
    private const int MoneyAmount = 100_000;

    private InZoiGame _game = null!;
    private bool _areNeedsFrozen;
    private bool _isConditionalEntryVisible;

    protected override void OnLoad()
    {
        _game = InZoiGame.For(this);
        Bind(Key.F1, "Add money", () => _game.Currency.AddMoneyAsync(MoneyAmount));
        Bind(Key.F2, "Fill needs", async () => await (await _game.GetPlayerAsync()).Needs.SetFullAsync());
        Bind(Key.F3, "Freeze or release needs", ToggleNeedsAsync);
        Bind(Key.F4, "Clean home", () => _game.Cleaning.InstantCleanAsync());
        Bind(Key.F5, "Cure illnesses", async () => await (await _game.GetPlayerAsync()).Health.CureIllnessAsync());
        AddMenuEntries();
    }

    private void AddMenuEntries()
    {
        _game.InteractionMenu.Add("Fill needs", selection => selection.Target.AsZoi().Needs.SetFullAsync());
        _game.InteractionMenu.Add("Log target", selection =>
            Log.Info($"{selection.Actor} selected {selection.Target} {selection.TargetName}")).Targets = InteractionTargets.All;
        var conditional = _game.InteractionMenu.Add("Conditional entry", _ => Log.Info("Conditional entry selected"));
        conditional.Targets = InteractionTargets.All;
        conditional.IsVisible = menu =>
        {
            Log.Info($"Visible={_isConditionalEntryVisible}, {menu.Kind} self={menu.IsSelf} {menu.Actor} ({menu.ActorGrowthStep}), {menu.Target} ({menu.TargetGrowthStep}), {menu.Relationship}");
            return _isConditionalEntryVisible;
        };
        _game.InteractionMenu.Add("Toggle conditional entry", _ =>
        {
            _isConditionalEntryVisible = !_isConditionalEntryVisible;
            Log.Info($"Conditional entry visible: {_isConditionalEntryVisible}");
        }).Targets = InteractionTargets.All;
    }

    private void Bind(Key key, string name, Func<Task> cheat)
    {
        Keyboard.Bind(key, Modifiers, () => _ = RunAsync(name, cheat));
        Log.Info($"Ctrl+Shift+{key}: {name}");
    }

    private async Task RunAsync(string name, Func<Task> cheat)
    {
        try
        {
            await cheat();
            Log.Info($"{name}: done");
        }
        catch (Exception exception)
        {
            Log.Warning($"{name}: {exception.Message}");
        }
    }

    private async Task ToggleNeedsAsync()
    {
        var player = await _game.GetPlayerAsync();
        await player.Needs.FreezeAllAsync(!_areNeedsFrozen);
        _areNeedsFrozen = !_areNeedsFrozen;
    }
}
