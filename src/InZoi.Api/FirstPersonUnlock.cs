using UE4SS.Interop;
using UE4SS.Objects;

namespace InZoi.Api;

internal sealed unsafe class FirstPersonUnlock : IDisposable
{
    private const string SubsystemClass = "B1FirstPersonCameraWorldSubsystem";
    private const string SwitchPattern = "48 8B C8 44 38 B6 40 03 00 00 74 07 E8 ?? ?? ?? ?? EB 05 E8 ?? ?? ?? ??";
    private const int EnableCall = 0x0C;
    private const int DisableCall = 0x13;

    private const string CheckPattern =
        "48 83 EC 28 E8 ?? ?? ?? ?? 84 C0 74 10 E8 ?? ?? ?? ?? 84 C0 74 07 B0 01 48 83 C4 28 C3 32 C0 48 83 C4 28 C3 "
        + "CC CC CC CC CC CC CC CC CC CC CC CC 48 8B C4 55 57 41 56";

    private static readonly byte[] ReturnTrue = [0xB0, 0x01, 0xC3];
    private static readonly CodePatch Check = new(CheckPattern);
    private static readonly Lazy<Functions> Native = new(FindFunctions);

    private static int _holders;
    private static bool _isEnabledByPlayer;

    private bool _isDisposed;

    public FirstPersonUnlock()
    {
        var functions = Native.Value;
        if (_holders == 0)
        {
            _isEnabledByPlayer = ((delegate* unmanaged<byte>)functions.Check)() != 0;
            if (!_isEnabledByPlayer)
            {
                Check.Apply(ReturnTrue);
                ForEachSubsystem(functions.Enable);
            }
        }

        _holders++;
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        if (--_holders > 0 || _isEnabledByPlayer)
        {
            return;
        }

        try
        {
            ForEachSubsystem(Native.Value.Disable);
        }
        finally
        {
            Check.Restore();
        }
    }

    private static void ForEachSubsystem(nint function)
    {
        foreach (var subsystem in UObject.FindAll(SubsystemClass))
        {
            if (subsystem.IsValid)
            {
                ((delegate* unmanaged<nint, void>)function)(subsystem.Address);
            }
        }
    }

    private static Functions FindFunctions()
    {
        var change = NativeCode.FindFunction(SwitchPattern);
        return new Functions(
            NativeCode.FindFunction(CheckPattern),
            NativeCode.GetCallTarget(change + EnableCall),
            NativeCode.GetCallTarget(change + DisableCall));
    }

    private readonly record struct Functions(nint Check, nint Enable, nint Disable);
}
