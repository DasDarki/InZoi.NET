using System.Runtime.InteropServices;
using UE4SS.Interop;

namespace InZoi.Api;

internal sealed unsafe class NativeEventBus : IDisposable
{
    private const string SubscribePattern =
        "E8 ?? ?? ?? ?? 48 8B 54 24 30 4C 8D 44 24 20 48 8B C8 E8 ?? ?? ?? ?? 48 8B D0 48 8B CF FF 15 ?? ?? ?? ??";

    private const string UnsubscribePattern =
        "FF 15 ?? ?? ?? ?? 48 8B D8 E8 ?? ?? ?? ?? 48 8B 54 24 20 4C 8B C3 48 8B C8 E8 ?? ?? ?? ??";

    private const int GetBusCallOffset = 0;
    private const int SubscribeCallOffset = 18;
    private const int UnsubscribeCallOffset = 25;
    private const int ListenerSize = 64;
    private const int ListenerOwnerOffset = 40;
    private const int PermanentReferences = 1 << 30;

    private readonly List<(long Name, long Handle, NativeObject Listener)> _subscriptions = [];
    private readonly nint _bus;
    private readonly delegate* unmanaged<nint, long, SharedReference*, long> _subscribe;
    private readonly delegate* unmanaged<nint, long, long, void> _unsubscribe;

    public NativeEventBus()
    {
        var subscribing = FindCalls(SubscribePattern);
        var unsubscribing = FindCalls(UnsubscribePattern);
        _subscribe = (delegate* unmanaged<nint, long, SharedReference*, long>)GetTarget(subscribing, SubscribeCallOffset);
        _unsubscribe = (delegate* unmanaged<nint, long, long, void>)GetTarget(unsubscribing, UnsubscribeCallOffset);
        _bus = ((delegate* unmanaged<nint>)GetTarget(subscribing, GetBusCallOffset))();
    }

    public void Subscribe(string name, Action<string, string> handler)
    {
        var listener = new NativeObject(
            ListenerSize,
            (instance, _) => instance,
            (_, payload) =>
            {
                handler(name, ((NativeEventPayload*)payload)->ToJson());
                return 0;
            },
            (_, _) => 0,
            (instance, _) => instance + ListenerOwnerOffset);
        var counter = (ReferenceCounter*)NativeMemory.Alloc((nuint)sizeof(ReferenceCounter));
        *counter = new ReferenceCounter { Strong = PermanentReferences, Weak = PermanentReferences };
        var reference = new SharedReference { Listener = listener.Address, Counter = counter };
        var eventName = UnrealName.Create(name);
        _subscriptions.Add((eventName, _subscribe(_bus, eventName, &reference), listener));
    }

    public void Dispose()
    {
        foreach (var (name, handle, listener) in _subscriptions)
        {
            _unsubscribe(_bus, name, handle);
            listener.Dispose();
        }

        _subscriptions.Clear();
    }

    private static IReadOnlyList<nint> FindCalls(string pattern) =>
        NativeCode.FindAll(pattern) is { Count: > 0 } matches
            ? matches
            : throw new EntryPointNotFoundException("The event bus was not found. The game version may not be supported.");

    private static nint GetTarget(IReadOnlyList<nint> calls, int offset)
    {
        var targets = calls.Select(call => NativeCode.GetCallTarget(call + offset)).Distinct().ToArray();
        return targets.Length == 1
            ? targets[0]
            : throw new EntryPointNotFoundException("The event bus is ambiguous. The game version may not be supported.");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SharedReference
    {
        public nint Listener;
        public ReferenceCounter* Counter;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ReferenceCounter
    {
        public nint MethodTable;
        public int Strong;
        public int Weak;
    }
}
