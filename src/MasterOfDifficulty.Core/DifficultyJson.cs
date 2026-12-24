using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MasterOfDifficulty.Core;

public sealed record CustomDifficulty(string Id, string Name, Difficulty Difficulty);

// The file and export format. Reading is explicit, setting by setting, so a missing,
// mistyped or non-finite value is reported by name instead of being silently defaulted.
public static class DifficultyJson
{
    // Version of every JSON this mod writes (difficulty files, _index.json, exports).
    // Bumping it needs a row in docs/json-versions.md and a new frozen sample in tests/golden.
    public const int Schema = 1;

    // True only for an integer "schema" equal to the current one (not 1.0, not a string).
    public static bool IsCurrentSchema(JToken? t) =>
        t is JValue { Type: JTokenType.Integer } v && Equals(v.Value, (long)Schema);

    // Values are the effective ones: a switched-off hazard is written as zeros.
    public static string Export(string name, Difficulty d) =>
        Write(name, d.DroughtsOn, d.BadtidesOn, DifficultyRules.Effective(d));

    // Values as they are, so numbers behind a switched-off hazard survive a save.
    public static string ToFile(CustomDifficulty c) =>
        Write(c.Name, c.Difficulty.DroughtsOn, c.Difficulty.BadtidesOn, c.Difficulty.Values);

    // Missing settings come from fallback. The name is returned as given (trimmed, at most
    // 40 characters), not made unique; unnamed is the name of an export that has none.
    public static bool TryImport(string json, GameModeValues fallback, string unnamed, out string name, out Difficulty d)
    {
        name = "";
        d = null!;
        if (!TryParseObject(json, out var root))
        {
            return false;
        }
        if (!(root["GameModeSpec"] is JObject spec) || !IsNumber(spec["StartingAdults"])
            || !(spec["TemperateWeatherDuration"] is JObject))
        {
            return false;
        }
        var reader = new SpecReader(fallback);
        var values = reader.Read(spec);
        if (reader.Problem != null)
        {
            return false;
        }
        var imported = root["name"] is JValue { Type: JTokenType.String } n ? Names.Clean((string?)n.Value) : "";
        name = imported.Length == 0 ? unnamed : imported;
        d = new Difficulty(
            !(root["droughtEnabled"] is JValue { Type: JTokenType.Boolean } dv) || (bool)dv.Value!,
            !(root["badtideEnabled"] is JValue { Type: JTokenType.Boolean } bv) || (bool)bv.Value!,
            DifficultyRules.Clamp(values));
        return true;
    }

    public static bool TryReadFile(string id, string json, out CustomDifficulty c, out string problem)
    {
        c = null!;
        problem = "";
        if (!TryParseObject(json, out var root))
        {
            problem = "not a JSON object";
            return false;
        }
        if (!IsCurrentSchema(root["schema"]))
        {
            problem = "unknown or missing schema";
            return false;
        }
        if (!(root["name"] is JValue { Type: JTokenType.String } n) || Names.Clean((string?)n.Value).Length == 0)
        {
            problem = "missing name";
            return false;
        }
        if (!(root["droughtEnabled"] is JValue { Type: JTokenType.Boolean } dv)
            || !(root["badtideEnabled"] is JValue { Type: JTokenType.Boolean } bv))
        {
            problem = "droughtEnabled or badtideEnabled is missing or not true/false";
            return false;
        }
        if (!(root["GameModeSpec"] is JObject spec))
        {
            problem = "missing GameModeSpec";
            return false;
        }
        var reader = new SpecReader(null);
        var values = reader.Read(spec);
        if (reader.Problem != null)
        {
            problem = reader.Problem;
            return false;
        }
        c = new CustomDifficulty(id, Names.Clean((string?)n.Value),
            new Difficulty((bool)dv.Value!, (bool)bv.Value!, DifficultyRules.Clamp(values)));
        return true;
    }

    private static bool TryParseObject(string json, out JObject root)
    {
        root = null!;
        try
        {
            using var text = new StringReader(json);
            using var reader = new JsonTextReader(text) { DateParseHandling = DateParseHandling.None };
            var token = JToken.ReadFrom(reader);
            // Anything after the first value (other than white space) makes it not one JSON document.
            while (reader.Read())
            {
                if (reader.TokenType != JsonToken.Comment)
                {
                    return false;
                }
            }
            if (token is JObject obj)
            {
                root = obj;
                return true;
            }
            return false;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool IsNumber(JToken? t) => t is JValue { Type: JTokenType.Integer or JTokenType.Float };

    private static string Write(string name, bool droughts, bool badtides, GameModeValues v)
    {
        var text = new StringWriter(CultureInfo.InvariantCulture);
        using (var w = new JsonTextWriter(text) { Formatting = Formatting.Indented, Culture = CultureInfo.InvariantCulture })
        {
            w.WriteStartObject();
            w.WritePropertyName("schema");
            w.WriteValue(Schema);
            w.WritePropertyName("name");
            w.WriteValue(name);
            w.WritePropertyName("droughtEnabled");
            w.WriteValue(droughts);
            w.WritePropertyName("badtideEnabled");
            w.WriteValue(badtides);
            w.WritePropertyName("GameModeSpec");
            w.WriteStartObject();
            Int(w, "StartingAdults", v.StartingAdults);
            Range(w, "AdultAgeProgress", v.AdultAgeProgress);
            Int(w, "StartingChildren", v.StartingChildren);
            Range(w, "ChildAgeProgress", v.ChildAgeProgress);
            Float(w, "FoodConsumption", v.FoodConsumption);
            Float(w, "WaterConsumption", v.WaterConsumption);
            Int(w, "StartingFood", v.StartingFood);
            Int(w, "StartingWater", v.StartingWater);
            Range(w, "TemperateWeatherDuration", v.TemperateWeatherDuration);
            Range(w, "DroughtDuration", v.DroughtDuration);
            Float(w, "DroughtDurationHandicapMultiplier", v.DroughtDurationHandicapMultiplier);
            Int(w, "DroughtDurationHandicapCycles", v.DroughtDurationHandicapCycles);
            Int(w, "CyclesBeforeRandomizingBadtide", v.CyclesBeforeRandomizingBadtide);
            Float(w, "ChanceForBadtide", v.ChanceForBadtide);
            Range(w, "BadtideDuration", v.BadtideDuration);
            Float(w, "BadtideDurationHandicapMultiplier", v.BadtideDurationHandicapMultiplier);
            Int(w, "BadtideDurationHandicapCycles", v.BadtideDurationHandicapCycles);
            Float(w, "InjuryChance", v.InjuryChance);
            Float(w, "DemolishableRecoveryRate", v.DemolishableRecoveryRate);
            w.WriteEndObject();
            w.WriteEndObject();
        }
        return text.ToString();
    }

    private static void Int(JsonWriter w, string key, int value)
    {
        w.WritePropertyName(key);
        w.WriteValue(value);
    }

    private static void Float(JsonWriter w, string key, float value)
    {
        w.WritePropertyName(key);
        w.WriteRawValue(ShortestText(value));
    }

    private static void Range(JsonWriter w, string key, Range<int> r)
    {
        w.WritePropertyName(key);
        w.WriteStartObject();
        Int(w, "Min", r.Min);
        Int(w, "Max", r.Max);
        w.WriteEndObject();
    }

    private static void Range(JsonWriter w, string key, Range<float> r)
    {
        w.WritePropertyName(key);
        w.WriteStartObject();
        Float(w, "Min", r.Min);
        Float(w, "Max", r.Max);
        w.WriteEndObject();
    }

    // The shortest text that reads back as the same float: 0.38, not 0.379999995.
    private static string ShortestText(float value)
    {
        if (float.IsNaN(value) || float.IsInfinity(value))
        {
            throw new ArgumentException("A difficulty with a non-finite number cannot be written.");
        }
        for (var digits = 1; digits < 9; digits++)
        {
            var text = value.ToString("G" + digits.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
            if (float.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture) == value)
            {
                return text;
            }
        }
        return value.ToString("G9", CultureInfo.InvariantCulture);
    }

    // Reads the 19 settings. With a fallback, a missing setting takes the fallback's value;
    // without one it is a problem. A present setting of the wrong type is always a problem.
    // Only the first problem is kept.
    private sealed class SpecReader
    {
        private readonly GameModeValues? _fallback;

        public SpecReader(GameModeValues? fallback) => _fallback = fallback;

        public string? Problem { get; private set; }

        public GameModeValues Read(JObject s)
        {
            var f = _fallback ?? new GameModeValues();
            return new GameModeValues
            {
                StartingAdults = Int(s, "StartingAdults", f.StartingAdults),
                AdultAgeProgress = FloatPair(s, "AdultAgeProgress", f.AdultAgeProgress),
                StartingChildren = Int(s, "StartingChildren", f.StartingChildren),
                ChildAgeProgress = FloatPair(s, "ChildAgeProgress", f.ChildAgeProgress),
                FoodConsumption = Float(s, "FoodConsumption", f.FoodConsumption),
                WaterConsumption = Float(s, "WaterConsumption", f.WaterConsumption),
                StartingFood = Int(s, "StartingFood", f.StartingFood),
                StartingWater = Int(s, "StartingWater", f.StartingWater),
                TemperateWeatherDuration = IntPair(s, "TemperateWeatherDuration", f.TemperateWeatherDuration),
                DroughtDuration = IntPair(s, "DroughtDuration", f.DroughtDuration),
                DroughtDurationHandicapMultiplier = Float(s, "DroughtDurationHandicapMultiplier", f.DroughtDurationHandicapMultiplier),
                DroughtDurationHandicapCycles = Int(s, "DroughtDurationHandicapCycles", f.DroughtDurationHandicapCycles),
                CyclesBeforeRandomizingBadtide = Int(s, "CyclesBeforeRandomizingBadtide", f.CyclesBeforeRandomizingBadtide),
                ChanceForBadtide = Float(s, "ChanceForBadtide", f.ChanceForBadtide),
                BadtideDuration = IntPair(s, "BadtideDuration", f.BadtideDuration),
                BadtideDurationHandicapMultiplier = Float(s, "BadtideDurationHandicapMultiplier", f.BadtideDurationHandicapMultiplier),
                BadtideDurationHandicapCycles = Int(s, "BadtideDurationHandicapCycles", f.BadtideDurationHandicapCycles),
                InjuryChance = Float(s, "InjuryChance", f.InjuryChance),
                DemolishableRecoveryRate = Float(s, "DemolishableRecoveryRate", f.DemolishableRecoveryRate),
            };
        }

        private Range<int> IntPair(JObject parent, string key, Range<int> fallback)
        {
            var o = Object(parent, key);
            return o == null ? fallback : new Range<int>(Int(o, "Min", fallback.Min, key), Int(o, "Max", fallback.Max, key));
        }

        private Range<float> FloatPair(JObject parent, string key, Range<float> fallback)
        {
            var o = Object(parent, key);
            return o == null ? fallback : new Range<float>(Float(o, "Min", fallback.Min, key), Float(o, "Max", fallback.Max, key));
        }

        // Null when absent (a problem too, if there is no fallback) or not an object.
        private JObject? Object(JObject parent, string key)
        {
            var t = parent[key];
            if (t == null)
            {
                Missing(key);
                return null;
            }
            if (t is JObject o)
            {
                return o;
            }
            Fail($"{key} is not an object");
            return null;
        }

        private int Int(JObject parent, string key, int fallback, string? owner = null)
        {
            var label = owner == null ? key : owner + "." + key;
            var t = parent[key];
            if (t == null)
            {
                Missing(label);
                return fallback;
            }
            if (t is JValue { Type: JTokenType.Integer } i)
            {
                if (i.Value is long l && l >= int.MinValue && l <= int.MaxValue)
                {
                    return (int)l;
                }
                Fail($"{label} is too large");
                return fallback;
            }
            if (t is JValue { Type: JTokenType.Float } f && f.Value is double d)
            {
                if (!double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d && d >= int.MinValue && d <= int.MaxValue)
                {
                    return (int)d;
                }
                Fail($"{label} is not a whole number");
                return fallback;
            }
            Fail($"{label} is not a number");
            return fallback;
        }

        private float Float(JObject parent, string key, float fallback, string? owner = null)
        {
            var label = owner == null ? key : owner + "." + key;
            var t = parent[key];
            if (t == null)
            {
                Missing(label);
                return fallback;
            }
            if (t is JValue { Type: JTokenType.Integer or JTokenType.Float } v)
            {
                double d;
                switch (v.Value)
                {
                    case long l: d = l; break;
                    case double x: d = x; break;
                    case BigInteger b: d = (double)b; break;
                    default: Fail($"{label} is not a number"); return fallback;
                }
                var result = (float)d;
                if (float.IsNaN(result) || float.IsInfinity(result))
                {
                    Fail($"{label} is not a finite number");
                    return fallback;
                }
                return result;
            }
            Fail($"{label} is not a number");
            return fallback;
        }

        private void Missing(string label)
        {
            if (_fallback == null)
            {
                Fail($"{label} is missing");
            }
        }

        private void Fail(string text) => Problem ??= text;
    }
}
