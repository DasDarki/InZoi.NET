using System.Runtime.InteropServices;
using UE4SS.Interop;

namespace InZoi.Api;

internal sealed unsafe class VehicleAccess : IDisposable
{
    private const string StartPattern =
        "48 89 5C 24 08 48 89 6C 24 10 56 57 41 55 41 56 41 57 48 83 EC 30 0F B6 05 ?? ?? ?? ?? 4C 8B EA 4C 8B F9 84 C0 "
        + "0F 84 ?? ?? ?? ??";

    private const string DecisionPattern =
        "E8 ?? ?? ?? ?? 48 8B 08 48 85 C9 74 3A F6 41 08 03 74 34 48 8B 81 58 06 00 00 48 85 C0 7E 18 49 3B 47 08 75 12 "
        + "B0 01 EB 10 0F B6 44 24 70 C6 05 ?? ?? ?? ?? 00 EB 12 32 C0 41 0F B6 4D 04 80 F9 01 75 1D";

    private const int StartOffset = -0x305;
    private const int MovableSize = 18;
    private const byte IsEqual = 1;
    private const byte IsNotEqual = 2;

    private static readonly PatchedFunction IsOwned = new(
        DecisionPattern,
        MovableSize,
        (nint)(delegate* unmanaged<Participants*, Condition*, byte>)&ReceiveIsOwned,
        StartOffset);

    private static volatile VehicleAccess? _active;

    private readonly Func<long, long, bool> _isAllowed;

    public VehicleAccess(Func<long, long, bool> isAllowed)
    {
        if (_active is not null)
        {
            throw new InvalidOperationException("Another mod already decides about vehicles.");
        }

        if (!NativeCode.FindAll(StartPattern).Contains(NativeCode.FindFunction(DecisionPattern) + StartOffset))
        {
            throw new EntryPointNotFoundException("The vehicle conditions were not found. The game version may not be supported.");
        }

        _isAllowed = isAllowed;
        IsOwned.Prepare();
        _active = this;
        try
        {
            IsOwned.Apply();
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
            IsOwned.Restore();
            _active = null;
        }
    }

    [UnmanagedCallersOnly]
    private static byte ReceiveIsOwned(Participants* participants, Condition* condition)
    {
        if (condition->Comparison is IsEqual or IsNotEqual && IsAllowed(participants->Zoi, participants->Target))
        {
            return (byte)(condition->Comparison == IsEqual ? 1 : 0);
        }

        return ((delegate* unmanaged<Participants*, Condition*, byte>)IsOwned.Original)(participants, condition);
    }

    private static bool IsAllowed(long zoi, long vehicle)
    {
        try
        {
            return _active?._isAllowed(zoi, vehicle) ?? false;
        }
        catch (Exception)
        {
            return false;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct Participants
    {
        public readonly long Zoi;
        public readonly long Target;
    }

    [StructLayout(LayoutKind.Explicit)]
    private readonly struct Condition
    {
        [FieldOffset(4)]
        public readonly byte Comparison;
    }
}
