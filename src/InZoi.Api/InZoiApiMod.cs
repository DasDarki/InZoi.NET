using UE4SS;

namespace InZoi.Api;

public sealed class InZoiApiMod : Mod
{
    private const float InstallInterval = 1;

    private NativeInteractionMenu? _interactionMenu;
    private InteractionActorTracker? _actors;
    private bool _isInteractionMenuSupported = true;
    private float _secondsUntilInstall;

    protected override void OnLoad()
    {
        _actors = new InteractionActorTracker(InZoiGame.For(this), Log, Character.Find);
        try
        {
            var bus = Own(new NativeEventBus());
            foreach (var name in EventNames.All)
            {
                bus.Subscribe(name, EventBridge.Enqueue);
            }

            Log.Info($"Listening to {EventNames.All.Length} game events");
        }
        catch (EntryPointNotFoundException exception)
        {
            Log.Error($"Game events are not available. {exception.Message}");
        }
    }

    protected override void OnTick(float deltaSeconds)
    {
        EventBridge.DispatchPending();
        InteractionMenuBridge.DispatchPending();
        TrackActor(deltaSeconds);
        _secondsUntilInstall -= deltaSeconds;
        if (_isInteractionMenuSupported && _secondsUntilInstall <= 0)
        {
            _secondsUntilInstall = InstallInterval;
            InstallInteractionMenu();
        }
    }

    protected override void OnUnload() => _interactionMenu?.Dispose();

    private void TrackActor(float deltaSeconds)
    {
        if (_interactionMenu is not null && InteractionMenuBridge.HasConditions)
        {
            _actors!.Tick(deltaSeconds);
        }
        else
        {
            _actors!.Clear();
        }
    }

    private void InstallInteractionMenu()
    {
        if (_interactionMenu is { IsValid: true })
        {
            return;
        }

        try
        {
            _interactionMenu = NativeInteractionMenu.TryInstall(Log, _actors!);
            if (_interactionMenu is not null)
            {
                Log.Info("The interaction menu accepts entries");
            }
        }
        catch (Exception exception)
        {
            _isInteractionMenuSupported = false;
            Log.Error("Interaction menu entries are not available", exception);
        }
    }
}
