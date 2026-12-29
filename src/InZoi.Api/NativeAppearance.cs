using UE4SS.Interop;

namespace InZoi.Api;

internal static unsafe class NativeAppearance
{
    private const string CopyPattern =
        "48 8B D0 48 8B CB E8 ?? ?? ?? ?? 48 8D 8B 40 01 00 00 E8 ?? ?? ?? ?? 40 84 ED 75 13 "
        + "48 8D 93 D0 07 00 00 48 8D 8B 40 01 00 00 E8 ?? ?? ?? ?? 48 8B CB E8 ?? ?? ?? ??";

    private const int PrepareCall = 18;
    private const int RefreshCall = 50;
    private const int SettingOffset = 0x140;

    private static readonly Lazy<(nint Prepare, nint Refresh)> Functions = new(FindFunctions);

    public static void Refresh(nint component)
    {
        var (prepare, refresh) = Functions.Value;
        ((delegate* unmanaged<nint, void>)prepare)(component + SettingOffset);
        ((delegate* unmanaged<nint, void>)refresh)(component);
    }

    private static (nint Prepare, nint Refresh) FindFunctions()
    {
        var functions = NativeCode.FindAll(CopyPattern)
            .Select(code => (NativeCode.GetCallTarget(code + PrepareCall), NativeCode.GetCallTarget(code + RefreshCall)))
            .Distinct()
            .ToArray();
        return functions.Length == 1
            ? functions[0]
            : throw new EntryPointNotFoundException($"{functions.Length} appearance functions were found instead of one. The game version may not be supported.");
    }
}
