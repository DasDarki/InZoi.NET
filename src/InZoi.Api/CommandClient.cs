using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace InZoi.Api;

public sealed class CommandClient
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private readonly ICommandDispatcher _dispatcher;
    private readonly JsonSerializerOptions _options;

    internal CommandClient(InZoiGame game, ICommandDispatcher dispatcher)
    {
        _dispatcher = dispatcher;
        _options = new JsonSerializerOptions
        {
            TypeInfoResolver = GameJsonContext.Default,
            Converters =
            {
                new EntityConverter<Entity>(id => new Entity(game, id)),
                new EntityConverter<Zoi>(id => new Zoi(game, id)),
                new EntityConverter<GameObject>(id => new GameObject(game, id)),
                new EntityConverter<Vehicle>(id => new Vehicle(game, id)),
                new EntityConverter<Household>(id => new Household(game, id)),
                new EntityConverter<Business>(id => new Business(game, id))
            }
        };
    }

    public async Task<string> ExecuteAsync(string command, CommandArguments? arguments = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var dispatching = _dispatcher.DispatchAsync(command, arguments?.Values ?? new Dictionary<string, string>());
        var result = dispatching.IsCompleted
            ? await dispatching.ConfigureAwait(false)
            : await dispatching.WaitAsync(Timeout, cancellationToken).ConfigureAwait(false);
        return result.IsSuccess ? result.Text : throw new CommandException(command, result.Text);
    }

    public async Task<T> ExecuteAsync<T>(string command, CommandArguments? arguments = null, CancellationToken cancellationToken = default)
    {
        var text = await ExecuteAsync(command, arguments, cancellationToken).ConfigureAwait(false);
        return Read<T>(command, text);
    }

    internal T Read<T>(string source, string text)
    {
        var typeInfo = (JsonTypeInfo<T>)_options.GetTypeInfo(typeof(T));
        JsonException? failure = null;
        for (var index = FindJson(text, 0); index >= 0; index = FindJson(text, index + 1))
        {
            try
            {
                return JsonSerializer.Deserialize(text.AsSpan(index), typeInfo) ?? throw new CommandException(source, "The result is empty.");
            }
            catch (JsonException exception)
            {
                failure ??= exception;
            }
        }

        throw new CommandException(source, $"Unexpected result '{text}'. {failure?.Message}");
    }

    private static int FindJson(string text, int start) => text.IndexOfAny(['{', '['], start);
}
