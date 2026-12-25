using UE4SS;

namespace InZoi.Api;

public sealed class InZoiApiMod : Mod
{
    protected override void OnLoad()
    {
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

    protected override void OnTick(float deltaSeconds) => EventBridge.DispatchPending();
}
