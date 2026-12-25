namespace InZoi.Api;

public sealed class CommandException(string command, string message) : Exception($"{command}: {message}")
{
    public string Command { get; } = command;
}
