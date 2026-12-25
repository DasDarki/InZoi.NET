using System.Collections.Concurrent;

namespace InZoi.Api;

internal static class EventBridge
{
    private static readonly ConcurrentQueue<(string Name, string Payload)> Pending = new();

    public static event Action<string, string>? Received;

    public static void Enqueue(string name, string payload) => Pending.Enqueue((name, payload));

    public static void DispatchPending()
    {
        for (var remaining = Pending.Count; remaining > 0 && Pending.TryDequeue(out var message); remaining--)
        {
            Received?.Invoke(message.Name, message.Payload);
        }
    }
}
