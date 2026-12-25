namespace InZoi.Api;

internal interface ICommandDispatcher
{
    Task<CommandResult> DispatchAsync(string command, IReadOnlyDictionary<string, string> arguments);
}

internal readonly record struct CommandResult(bool IsSuccess, string Text);
