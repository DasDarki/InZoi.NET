using UE4SS.Interop;

namespace InZoi.Api;

internal static unsafe class NativeCurrency
{
    private const string ComponentPattern =
        "E8 ?? ?? ?? ?? 48 8D 4D 90 E8 ?? ?? ?? ?? 4C 8B F8 48 85 C0 0F 84 ?? ?? ?? ?? F6 40 08 03 0F 84 ?? ?? ?? ??";

    private const string BalancePattern =
        "E8 ?? ?? ?? ?? 4C 8B C3 48 8D 54 24 70 49 8B CF E8 ?? ?? ?? ?? 48 8B 57 38 4C 8B E8";

    private const int ComponentCall = 0x09;
    private const int BalanceCall = 0x10;

    private static readonly Lazy<Functions> Native = new(FindFunctions);

    public static long FindHousehold()
    {
        long household = 0;
        ((delegate* unmanaged<long*, long*>)Native.Value.FindHousehold)(&household);
        return household;
    }

    public static long? FindBalance(string currencyId)
    {
        var household = FindHousehold();
        if (household <= 0)
        {
            return null;
        }

        var component = ((delegate* unmanaged<long*, nint>)Native.Value.FindComponent)(&household);
        if (component == 0)
        {
            return null;
        }

        var name = UnrealName.Create(currencyId);
        return ((delegate* unmanaged<nint, long*, long, long>)Native.Value.GetBalance)(component, &name, household);
    }

    private static Functions FindFunctions()
    {
        var component = NativeCode.FindAll(ComponentPattern);
        var balance = NativeCode.FindAll(BalancePattern);
        return new Functions(
            GetCommonTarget(component, 0),
            GetCommonTarget(component, ComponentCall),
            GetCommonTarget(balance, BalanceCall));
    }

    private static nint GetCommonTarget(IReadOnlyList<nint> places, int offset)
    {
        var targets = places.Select(place => NativeCode.GetCallTarget(place + offset)).Distinct().ToArray();
        return targets.Length == 1
            ? targets[0]
            : throw new EntryPointNotFoundException("The currency functions were not found. The game version may not be supported.");
    }

    private sealed record Functions(nint FindHousehold, nint FindComponent, nint GetBalance);
}
