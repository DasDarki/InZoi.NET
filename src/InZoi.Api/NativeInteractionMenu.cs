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
    private readonly InteractionActorTracker _actors;
    private readonly InteractionTargetResolver _targets = new();
    private readonly UObject _bridge;
    private readonly NativeMethodTable _methods;
    private readonly GetItemsMethod _getOriginalItems;
    private readonly SelectItemMethod _selectOriginalItem;
    private readonly HasItemsMethod _hasOriginalItems;

    private NativeInteractionMenu(Log log, InteractionActorTracker actors, UObject bridge, nint interfaceAddress)
    {
        _log = log;
        _actors = actors;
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

    public static NativeInteractionMenu? TryInstall(Log log, InteractionActorTracker actors)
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

        return new NativeInteractionMenu(log, actors, bridge, interfaceAddress);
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
            var targetName = UnrealName.GetText(target);
            if (!InteractionMenuBridge.HasEntries(targetName))
            {
                return hasItems;
            }

            foreach (var (triggerId, entry) in InteractionMenuBridge.GetEntries(CreateContext(targetName, context->ToString())))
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

    private InteractionMenuContext CreateContext(string target, string json)
    {
        var context = InteractionMenuContext.Parse(target, json);
        try
        {
            context = _targets.Resolve(context, json);
        }
        catch (Exception exception)
        {
            _log.Error("Reading the target of the interaction menu failed", exception);
        }

        return _actors.Current is { } actor ? context.WithActor(actor) : context;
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
