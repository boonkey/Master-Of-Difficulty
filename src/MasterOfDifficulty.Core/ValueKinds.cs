using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MasterOfDifficulty.Core;

// What settings of one type do in their own way.
internal interface IValueKind<T>
{
    // The boxes that edit the value. prefix is "Min" or "Max" for the ends of a range.
    IEnumerable<InputDef> Inputs(Setting setting, string prefix, Func<GameModeValues, T> get, Func<GameModeValues, T, GameModeValues> with);

    // limits are in display units.
    T Clamp(T value, Range<int> limits);

    void Write(JsonWriter writer, T value);

    T Read(SpecReader reader, JToken? token, string label, T fallback);
}

internal static class ValueKinds
{
    public static readonly IValueKind<int> Whole = new WholeKind();
    public static readonly IValueKind<float> Percent = new PercentKind();
    public static readonly IValueKind<Range<int>> WholeRange = new RangeKind<int>(Whole);
    public static readonly IValueKind<Range<float>> PercentRange = new RangeKind<float>(Percent);
}

internal sealed class WholeKind : IValueKind<int>
{
    public IEnumerable<InputDef> Inputs(Setting setting, string prefix, Func<GameModeValues, int> get, Func<GameModeValues, int, GameModeValues> with)
    {
        yield return new InputDef(prefix + setting.Name, setting, false, get, with);
    }

    public int Clamp(int value, Range<int> limits) => Math.Clamp(value, limits.Min, limits.Max);

    public void Write(JsonWriter writer, int value) => writer.WriteValue(value);

    public int Read(SpecReader reader, JToken? token, string label, int fallback) => reader.Whole(token, label, fallback);
}

// Stored as a fraction, shown as a whole percent: 0.38 is 38.
internal sealed class PercentKind : IValueKind<float>
{
    public IEnumerable<InputDef> Inputs(Setting setting, string prefix, Func<GameModeValues, float> get, Func<GameModeValues, float, GameModeValues> with)
    {
        yield return new InputDef(prefix + setting.Name, setting, true, v => ToPercent(get(v)), (v, percent) => with(v, Fraction(percent)));
    }

    // NaN counts as the minimum.
    public float Clamp(float value, Range<int> limits) =>
        float.IsNaN(value) ? Fraction(limits.Min) : Math.Clamp(value, Fraction(limits.Min), Fraction(limits.Max));

    public void Write(JsonWriter writer, float value) => writer.WriteRawValue(ShortestText(value));

    public float Read(SpecReader reader, JToken? token, string label, float fallback) => reader.Fraction(token, label, fallback);

    // Same conversion as the game's controller: round to the nearest whole percent.
    private static int ToPercent(float fraction) => (int)Math.Round(fraction * 100f);

    private static float Fraction(int percent) => percent / 100f;

    // The shortest text that reads back as the same float: 0.38, not 0.379999995. Nine digits always do.
    private static string ShortestText(float value)
    {
        if (float.IsNaN(value) || float.IsInfinity(value))
        {
            throw new ArgumentException("A difficulty with a non-finite number cannot be written.");
        }
        return Enumerable.Range(1, 9)
            .Select(digits => value.ToString("G" + digits.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture))
            .First(text => ReadsBackAs(text, value));
    }

    private static bool ReadsBackAs(string text, float value) =>
        float.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture) == value;
}

// Two values of another kind.
internal sealed class RangeKind<T> : IValueKind<Range<T>>
{
    private readonly IValueKind<T> _end;

    public RangeKind(IValueKind<T> end) => _end = end;

    public IEnumerable<InputDef> Inputs(Setting setting, string prefix, Func<GameModeValues, Range<T>> get, Func<GameModeValues, Range<T>, GameModeValues> with) =>
        _end.Inputs(setting, "Min", v => get(v).Min, (v, x) => with(v, get(v) with { Min = x }))
            .Concat(_end.Inputs(setting, "Max", v => get(v).Max, (v, x) => with(v, get(v) with { Max = x })));

    // Each end on its own: min above max is a problem the screen reports, not something to repair silently.
    public Range<T> Clamp(Range<T> range, Range<int> limits) => new(_end.Clamp(range.Min, limits), _end.Clamp(range.Max, limits));

    public void Write(JsonWriter writer, Range<T> range)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("Min");
        _end.Write(writer, range.Min);
        writer.WritePropertyName("Max");
        _end.Write(writer, range.Max);
        writer.WriteEndObject();
    }

    public Range<T> Read(SpecReader reader, JToken? token, string label, Range<T> fallback) =>
        reader.Object(token, label) is { } ends
            ? new(_end.Read(reader, ends["Min"], label + ".Min", fallback.Min), _end.Read(reader, ends["Max"], label + ".Max", fallback.Max))
            : fallback;
}
