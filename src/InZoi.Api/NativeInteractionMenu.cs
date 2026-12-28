using System.Runtime.InteropServices;
using UE4SS;
using UE4SS.Interop;
using UE4SS.Objects;

namespace InZoi.Api;

internal sealed unsafe class NativeInteractionMenu : IDisposable
{
    private const string HubClassPath = "/Script/BlueClient.B1UIModHub";
    private const string HubClassName = "B1UIModHub";
    private const string BridgePropertyName = "InteractionBridge";
    private const string ItemPath = "/Script/BlueClient.B1UIModInteractionItem";
    private const string TopPosition = "top";
    private const int BridgeObjectOffset = 48;
    private const int BridgeInterfaceOffset = 56;
    private const int MaximumInterfaceOffset = 256;
    private const int MethodCount = 5;
    private const int GetItemsIndex = 2;
    private const int SelectItemIndex = 3;
    private const int HasItemsIndex = 4;

    private readonly Log _log;
    private readonly UObject _bridge;
    private readonly NativeMethodTable _methods;
    private readonly GetItemsMethod _getOriginalItems;
    private readonly SelectItemMethod _selectOriginalItem;
    private readonly HasItemsMethod _hasOriginalItems;

    private NativeInteractionMenu(Log log, UObject bridge, nint interfaceAddress)
    {
        _log = log;
        _bridge = bridge;
        _methods = new NativeMethodTable(interfaceAddress, MethodCount);
        _getOriginalItems = Marshal.GetDelegateForFunctionPointer<GetItemsMethod>(_methods[GetItemsIndex]);
        _selectOriginalItem = Marshal.GetDelegateForFunctionPointer<SelectItemMethod>(_methods[SelectItemIndex]);
        _hasOriginalItems = Marshal.GetDelegateForFunctionPointer<HasItemsMethod>(_methods[HasItemsIndex]);
        _methods.Replace<GetItemsMethod>(GetItemsIndex, GetItems);
        _methods.Replace<SelectItemMethod>(SelectItemIndex, SelectItem);
        _methods.Replace<HasItemsMethod>(HasItemsIndex, HasItems);
    }

    private delegate byte GetItemsMethod(nint instance, long target, NativeString* context, nint items);

    private delegate byte SelectItemMethod(nint instance, long modId, long triggerId, long subItemId, NativeString* context);

    private delegate byte HasItemsMethod(nint instance, long target);

    public bool IsValid => _bridge.IsValid;

    public static NativeInteractionMenu? TryInstall(Log log)
    {
        if (UObject.Find(HubClassPath) is null
            || UObject.FindFirst(HubClassName) is not { } hub
            || hub.Get<UObject?>(BridgePropertyName) is not { } bridge)
        {
            return null;
        }

        var interfaceAddress = *(nint*)(hub.Address + BridgeInterfaceOffset);
        var interfaceOffset = interfaceAddress - bridge.Address;
        if (*(nint*)(hub.Address + BridgeObjectOffset) != bridge.Address || interfaceOffset is <= 0 or > MaximumInterfaceOffset)
        {
            throw new NotSupportedException("The interaction menu has an unknown layout. The game version may not be supported.");
        }

        return new NativeInteractionMenu(log, bridge, interfaceAddress);
    }

    public void Dispose()
    {
        if (IsValid)
        {
            _methods.Dispose();
        }
    }

    private byte GetItems(nint instance, long target, NativeString* context, nint items)
    {
        var hasItems = _getOriginalItems(instance, target, context, items);
        try
        {
            foreach (var (triggerId, entry) in InteractionMenuBridge.GetEntries(UnrealName.GetText(target), context->ToString()))
            {
                var item = NativeArray.Append(items, ItemPath);
                hasItems = 1;
                item.Set("ModId", InteractionMenuBridge.ModId);
                item.Set("TriggerId", triggerId);
                item.Set("DisplayText", entry.Label);
                item.Set("ModDisplayName", entry.GroupName);
                item.Set("Position", entry.IsAtTop ? TopPosition : "");
            }
        }
        catch (Exception exception)
        {
            _log.Error("Adding interaction menu entries failed", exception);
        }

        return hasItems;
    }

    private byte SelectItem(nint instance, long modId, long triggerId, long subItemId, NativeString* context)
    {
        try
        {
            if (UnrealName.GetText(modId).Equals(InteractionMenuBridge.ModId, StringComparison.OrdinalIgnoreCase))
            {
                return (byte)(InteractionMenuBridge.Select(UnrealName.GetText(triggerId), context->ToString()) ? 1 : 0);
            }
        }
        catch (Exception exception)
        {
            _log.Error("Selecting an interaction menu entry failed", exception);
            return 0;
        }

        return _selectOriginalItem(instance, modId, triggerId, subItemId, context);
    }

    private byte HasItems(nint instance, long target)
    {
        try
        {
            if (InteractionMenuBridge.HasEntries(UnrealName.GetText(target)))
            {
                return 1;
            }
        }
        catch (Exception exception)
        {
            _log.Error("Looking for interaction menu entries failed", exception);
        }

        return _hasOriginalItems(instance, target);
    }
}
