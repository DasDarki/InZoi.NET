using System.Text;
using System.Text.Json;

namespace InZoi.Api.Tests;

internal sealed class ServerDispatcher(Uri address) : ICommandDispatcher, IDisposable
{
    private readonly HttpClient _client = new();

    public async Task<CommandResult> DispatchAsync(string command, IReadOnlyDictionary<string, string> arguments)
    {
        var request = JsonSerializer.Serialize(new
        {
            jsonrpc = "2.0",
            id = 1,
            method = "tools/call",
            @params = new { name = "cli_call", arguments = new { command, arguments } }
        });
        using var content = new StringContent(request, Encoding.UTF8, "application/json");
        using var response = await _client.PostAsync(address, content);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var result = document.RootElement.GetProperty("result");
        return new CommandResult(!result.GetProperty("isError").GetBoolean(), result.GetProperty("content")[0].GetProperty("text").GetString()!);
    }

    public void Dispose() => _client.Dispose();
}
