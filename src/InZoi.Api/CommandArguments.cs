using System.Globalization;

namespace InZoi.Api;

public sealed class CommandArguments
{
    private const string DecimalFormat = "0.################";

    private readonly Dictionary<string, string> _values = [];

    internal IReadOnlyDictionary<string, string> Values => _values;

    public CommandArguments Add(string name, string? value)
    {
        if (value is not null)
        {
            _values[name] = value;
        }

        return this;
    }

    public CommandArguments Add(string name, long? value) => Add(name, value?.ToString(CultureInfo.InvariantCulture));

    public CommandArguments Add(string name, double? value) => Add(name, value?.ToString(DecimalFormat, CultureInfo.InvariantCulture));

    public CommandArguments Add(string name, bool? value) => Add(name, value switch
    {
        true => "true",
        false => "false",
        null => null
    });

    public CommandArguments Add(string name, Entity? value) => Add(name, value is null ? null : GetId(value));

    public CommandArguments Add(string name, IEnumerable<Entity>? value) =>
        Add(name, value is null ? null : string.Join(',', value.Select(GetId)));

    private static long GetId(Entity entity) =>
        entity.Id > 0 ? entity.Id : throw new ArgumentException($"{entity} does not exist in the simulation. The game would use the own Zoi instead.", nameof(entity));
}
