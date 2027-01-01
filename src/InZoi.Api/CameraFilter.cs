using System.Runtime.InteropServices;

namespace InZoi.Api;

internal sealed unsafe class CameraFilter : IDisposable
{
    private const int CurrentModeOffset = 0xB7A;

    private static readonly PatchedFunction Change = new(
        "48 8B C4 44 88 48 20 44 88 40 18 88 50 10 55 57 41 54 48 8D 68 A1 48 81 EC B0 00 00 00 80 B9 78 0B 00 00 00 45 0F B6 E0 48 8B F9 0F 85 ?? ?? ?? ?? 38 91 7A 0B 00 00",
        14,
        (nint)(delegate* unmanaged<byte*, byte, byte, byte, void>)&Receive);

    private static volatile CameraFilter? _active;

    private readonly Func<CameraModeType, CameraModeType, CameraModeType> _choose;

    public CameraFilter(Func<CameraModeType, CameraModeType, CameraModeType> choose)
    {
        if (_active is not null)
        {
            throw new InvalidOperationException("Another mod already decides about the camera.");
        }

        _choose = choose;
        Change.Prepare();
        _active = this;
        try
        {
            Change.Apply();
        }
        catch
        {
            _active = null;
            throw;
        }
    }

    public void Dispose()
    {
        if (_active == this)
        {
            Change.Restore();
            _active = null;
        }
    }

    [UnmanagedCallersOnly]
    private static void Receive(byte* controller, byte mode, byte hasTransition, byte opensWidget)
    {
        var chosen = Choose((CameraModeType)controller[CurrentModeOffset], (CameraModeType)mode);
        ((delegate* unmanaged<byte*, byte, byte, byte, void>)Change.Original)(controller, (byte)chosen, hasTransition, opensWidget);
    }

    private static CameraModeType Choose(CameraModeType current, CameraModeType requested)
    {
        try
        {
            return _active?._choose(current, requested) ?? requested;
        }
        catch (Exception)
        {
            return requested;
        }
    }
}
