using System.Runtime.InteropServices;

namespace InZoi.Api;

internal sealed unsafe class RescueFilter : IDisposable
{
    private static readonly PatchedFunction Teleport = new(
        "4C 8B DC 55 48 8D 6C 24 80 48 81 EC 80 01 00 00 48 63 41 08 49 89 5B F0 49 89 7B E0 4D 89 63 D8 4C 8B 21 4D 89 6B D0 4D 89 73 C8 45 33 F6",
        16,
        (nint)(delegate* unmanaged<EntityList*, void>)&ReceiveTeleport);

    private static readonly PatchedFunction LeaveBuilding = new(
        "48 8B C4 55 48 8D 68 C8 48 81 EC 30 01 00 00 48 89 58 08 48 89 70 F0 48 89 78 E8 4C 89 68 D8 4C 89 70 D0 45 33 F6 4C 89 78 C8 44 89 75 48 84 D2 74 14",
        15,
        (nint)(delegate* unmanaged<EntityList*, byte, void>)&ReceiveLeaveBuilding);

    private static readonly PatchedFunction Request = new(
        "88 54 24 10 48 89 4C 24 08 55 53 56 57 41 56 41 57 48 8D 6C 24 D1 48 81 EC 98 00 00 00 E8 ?? ?? ?? ?? 48 8B D0 48 8D 4D 07 E8 ?? ?? ?? ?? 48 8B 58 08 4C 8B 38 4C 89 7D D7 48 85 DB 74 04",
        12,
        (nint)(delegate* unmanaged<long, byte, void>)&ReceiveRequest);

    private static readonly PatchedFunction[] Functions = [Teleport, LeaveBuilding, Request];
    private static volatile RescueFilter? _active;

    private readonly Func<long, bool> _isAllowed;

    public RescueFilter(Func<long, bool> isAllowed)
    {
        if (_active is not null)
        {
            throw new InvalidOperationException("Another mod already decides about rescues.");
        }

        _isAllowed = isAllowed;
        try
        {
            foreach (var function in Functions)
            {
                function.Prepare();
            }

            _active = this;
            foreach (var function in Functions)
            {
                function.Apply();
            }
        }
        catch
        {
            Restore();
            throw;
        }
    }

    public void Dispose()
    {
        if (_active == this)
        {
            Restore();
        }
    }

    private static void Restore()
    {
        foreach (var function in Functions)
        {
            function.Restore();
        }

        _active = null;
    }

    [UnmanagedCallersOnly]
    private static void ReceiveTeleport(EntityList* entities)
    {
        var allowed = GetAllowed(entities);
        fixed (long* items = allowed)
        {
            if (allowed.Length > 0)
            {
                var list = new EntityList(items, allowed.Length);
                ((delegate* unmanaged<EntityList*, void>)Teleport.Original)(&list);
            }
        }
    }

    [UnmanagedCallersOnly]
    private static void ReceiveLeaveBuilding(EntityList* entities, byte includesCompanions)
    {
        var allowed = GetAllowed(entities);
        fixed (long* items = allowed)
        {
            if (allowed.Length > 0)
            {
                var list = new EntityList(items, allowed.Length);
                ((delegate* unmanaged<EntityList*, byte, void>)LeaveBuilding.Original)(&list, includesCompanions);
            }
        }
    }

    [UnmanagedCallersOnly]
    private static void ReceiveRequest(long entity, byte isVisible)
    {
        if (IsAllowed(entity))
        {
            ((delegate* unmanaged<long, byte, void>)Request.Original)(entity, isVisible);
        }
    }

    private static long[] GetAllowed(EntityList* entities) =>
        [.. new ReadOnlySpan<long>(entities->Items, entities->Count).ToArray().Where(IsAllowed)];

    private static bool IsAllowed(long entity)
    {
        try
        {
            return _active?._isAllowed(entity) ?? true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private sealed class PatchedFunction(string pattern, int movableSize, nint replacement)
    {
        private readonly CodePatch _patch = new(pattern);

        public nint Original { get; private set; }

        public void Prepare()
        {
            if (Original == 0)
            {
                Original = _patch.CreateEntry(movableSize);
            }
        }

        public void Apply() => _patch.Apply(CodePatch.CreateJump(replacement));

        public void Restore() => _patch.Restore();
    }

    private readonly struct EntityList(long* items, int count)
    {
        public readonly long* Items = items;
        public readonly int Count = count;
        public readonly int Capacity = count;
    }
}
