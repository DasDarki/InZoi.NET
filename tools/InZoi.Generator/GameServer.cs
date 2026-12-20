using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;

namespace InZoi.Generator;

internal sealed class GameServer(Uri address) : IDisposable
{
    private readonly HttpClient _client = new() { Timeout = TimeSpan.FromSeconds(30) };
    private int _requestId;

    public async Task<GameResponse> CallToolAsync(string name, JsonObject arguments)
    {
        var request = new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = ++_requestId,
            ["method"] = "tools/call",
            ["params"] = new JsonObject { ["name"] = name, ["arguments"] = arguments }
        };
        using var response = await _client.PostAsync(address, new StringContent(request.ToJsonString(), Encoding.UTF8, "application/json"));
        response.EnsureSuccessStatusCode();
        var result = (await response.Content.ReadFromJsonAsync<JsonObject>())?["result"]
            ?? throw new InvalidDataException($"{name} returned no result.");
        return new GameResponse((bool)result["isError"]!, (string)result["content"]![0]!["text"]!);
    }

    public Task<GameResponse> ExecuteAsync(string command, JsonObject? arguments = null) =>
        CallToolAsync("cli_call", new JsonObject { ["command"] = command, ["arguments"] = arguments ?? [] });

    public void Dispose() => _client.Dispose();
}

internal sealed record GameResponse(bool IsError, string Text)
{
    public JsonNode? ReadJson()
    {
        for (var index = Text.AsSpan().IndexOfAny('{', '['); index >= 0 && index < Text.Length;)
        {
            try
            {
                return JsonNode.Parse(Text[index..]);
            }
            catch (System.Text.Json.JsonException)
            {
                var next = Text.AsSpan(index + 1).IndexOfAny('{', '[');
                index = next < 0 ? -1 : index + 1 + next;
            }
        }

        return null;
    }
}
