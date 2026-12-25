using System.Runtime.InteropServices;
using UE4SS;
using UE4SS.Interop;

namespace InZoi.Api;

internal sealed unsafe class NativeCommandDispatcher : ICommandDispatcher
{
    private const string DispatchPattern =
        "48 89 4C 24 08 55 53 56 57 41 56 41 57 48 8D 6C 24 F8 48 81 EC 08 01 00 00 48 8B 05 ?? ?? ?? ?? 48 33 C4 "
        + "48 89 45 F0 49 8B F1 45 0F B6 F8 4C 8B F2 E8 ?? ?? ?? ?? 48 8B 55 40 48 8B C8 E8 ?? ?? ?? ?? 48 8B F8 48 85 C0";

    private const byte ToolSource = 0;

    private static readonly Lazy<nint> DispatchFunction = new(() => NativeCode.FindFunction(DispatchPattern));

    public Task<CommandResult> DispatchAsync(string command, IReadOnlyDictionary<string, string> arguments)
    {
        if (!GameThread.IsCurrent)
        {
            return GameThread.InvokeAsync(() => DispatchAsync(command, arguments)).Unwrap();
        }

        var dispatch = (delegate* unmanaged<long, nint, byte, nint, void>)DispatchFunction.Value;
        var completion = new TaskCompletionSource<CommandResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var nativeArguments = new NativeCommandArguments(arguments);
        using var callback = new NativeCallback(
            result => completion.TrySetResult(((NativeResult*)result)->Read()),
            () => completion.TrySetResult(new CommandResult(false, "The game dropped the command without an answer.")));
        dispatch(UnrealName.Create(command), nativeArguments.Address, ToolSource, callback.Address);
        return completion.Task;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeResult
    {
        public byte IsSuccess;
        public NativeString Message;
        public NativeString Data;

        public readonly CommandResult Read()
        {
            var data = Data.ToString();
            return new CommandResult(IsSuccess != 0, IsSuccess != 0 && data.Length > 0 ? data : Message.ToString());
        }
    }
}
