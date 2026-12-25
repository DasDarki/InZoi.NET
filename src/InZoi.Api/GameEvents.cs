using UE4SS;

namespace InZoi.Api;

public sealed partial class GameEvents : IDisposable
{
    private readonly InZoiGame _game;
    private readonly Log _log;
    private readonly Dictionary<string, List<Action<string>>> _handlers = [];

    internal GameEvents(InZoiGame game, Log log)
    {
        _game = game;
        _log = log;
        EventBridge.Received += Dispatch;
    }

    public void Dispose()
    {
        EventBridge.Received -= Dispatch;
        _handlers.Clear();
    }

    internal IDisposable Subscribe<T>(string name, Action<T> handler)
    {
        if (!_handlers.TryGetValue(name, out var handlers))
        {
            _handlers[name] = handlers = [];
        }

        Action<string> callback = payload => handler(_game.Commands.Read<T>(name, payload));
        handlers.Add(callback);
        return new Subscription(() => handlers.Remove(callback));
    }

    private void Dispatch(string name, string payload)
    {
        if (!_handlers.TryGetValue(name, out var handlers))
        {
            return;
        }

        foreach (var handler in handlers.ToArray())
        {
            try
            {
                handler(payload);
            }
            catch (Exception exception)
            {
                _log.Error($"A handler of {name} failed", exception);
            }
        }
    }

    private sealed class Subscription(Action remove) : IDisposable
    {
        public void Dispose() => remove();
    }
}
