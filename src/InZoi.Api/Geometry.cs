using System.Text.Json.Serialization;

namespace InZoi.Api;

public readonly record struct Vector(
    [property: JsonPropertyName("x")] double X,
    [property: JsonPropertyName("y")] double Y,
    [property: JsonPropertyName("z")] double Z);

public readonly record struct Rotation(
    [property: JsonPropertyName("pitch")] double Pitch,
    [property: JsonPropertyName("yaw")] double Yaw,
    [property: JsonPropertyName("roll")] double Roll);
