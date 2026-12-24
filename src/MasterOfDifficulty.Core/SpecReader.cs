using System;
using System.Numerics;
using Newtonsoft.Json.Linq;

namespace MasterOfDifficulty.Core;

// Reads the values in a GameModeSpec object and keeps the first problem. A value that is not there is a problem
// unless mayBeMissing; one of the wrong type always is. A value with a problem is read as the fallback.
// label names the value in a problem, e.g. "DroughtDuration.Min".
internal sealed class SpecReader
{
    private readonly bool _mayBeMissing;

    public SpecReader(bool mayBeMissing) => _mayBeMissing = mayBeMissing;

    public string? Problem { get; private set; }

    public JObject? Object(JToken? token, string label) => token switch
    {
        JObject o => o,
        null => Missing<JObject?>(label, null),
        _ => Fail<JObject?>($"{label} is not an object", null),
    };

    // 9.0 is a whole number too.
    public int Whole(JToken? token, string label, int fallback) => token switch
    {
        null => Missing(label, fallback),
        JValue { Value: long and >= int.MinValue and <= int.MaxValue and var whole } => (int)(long)whole,
        JValue { Type: JTokenType.Integer } => Fail($"{label} is too large", fallback),
        JValue { Value: double number } when IsWhole(number) => (int)number,
        JValue { Value: double } => Fail($"{label} is not a whole number", fallback),
        _ => Fail($"{label} is not a number", fallback),
    };

    public float Fraction(JToken? token, string label, float fallback) => token switch
    {
        null => Missing(label, fallback),
        JValue { Value: long number } => Finite(number, label, fallback),
        JValue { Value: double number } => Finite(number, label, fallback),
        JValue { Value: BigInteger number } => Finite((double)number, label, fallback),
        _ => Fail($"{label} is not a number", fallback),
    };

    private static bool IsWhole(double number) => Math.Floor(number) == number && number is >= int.MinValue and <= int.MaxValue;

    private float Finite(double number, string label, float fallback)
    {
        var result = (float)number;
        return float.IsNaN(result) || float.IsInfinity(result) ? Fail($"{label} is not a finite number", fallback) : result;
    }

    private T Missing<T>(string label, T fallback) => _mayBeMissing ? fallback : Fail($"{label} is missing", fallback);

    private T Fail<T>(string problem, T fallback)
    {
        Problem ??= problem;
        return fallback;
    }
}
