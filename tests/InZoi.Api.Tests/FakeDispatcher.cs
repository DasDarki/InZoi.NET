namespace InZoi.Api.Tests;

internal sealed class FakeDispatcher(string text, bool isSuccess = true) : ICommandDispatcher
{
    public string? Command { get; private set; }

    public IReadOnlyDictionary<string, string>? Arguments { get; private set; }

    public Task<CommandResult> DispatchAsync(string command, IReadOnlyDictionary<string, string> arguments)
    {
        Command = command;
        Arguments = arguments;
        return Task.FromResult(new CommandResult(isSuccess, text));
    }
}
