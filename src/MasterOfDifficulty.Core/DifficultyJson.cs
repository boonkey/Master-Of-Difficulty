using System;
using System.Globalization;
using System.IO;
using System.Linq;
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
        var values = ReadValues(spec, fallback, out var problem);
        if (problem.Length > 0)
        {
            return false;
        }
        var imported = root["name"] is JValue { Type: JTokenType.String } n ? Names.Clean((string?)n.Value) : "";
        name = imported.Length == 0 ? unnamed : imported;
        d = new Difficulty(
            !(root["droughtEnabled"] is JValue { Type: JTokenType.Boolean } dv) || (bool)dv.Value!,
            !(root["badtideEnabled"] is JValue { Type: JTokenType.Boolean } bv) || (bool)bv.Value!,
            values);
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
        var values = ReadValues(spec, null, out problem);
        if (problem.Length > 0)
        {
            return false;
        }
        c = new CustomDifficulty(id, Names.Clean((string?)n.Value),
            new Difficulty((bool)dv.Value!, (bool)bv.Value!, values));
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

    private static string Write(string name, bool droughts, bool badtides, GameModeValues values) => Document(w =>
    {
        w.WritePropertyName("name");
        w.WriteValue(name);
        w.WritePropertyName("droughtEnabled");
        w.WriteValue(droughts);
        w.WritePropertyName("badtideEnabled");
        w.WriteValue(badtides);
        w.WritePropertyName("GameModeSpec");
        w.WriteStartObject();
        foreach (var setting in GameModeSettings.All)
        {
            setting.Write(w, values);
        }
        w.WriteEndObject();
    });

    // The text of one JSON object that starts with our schema.
    internal static string Document(Action<JsonWriter> writeProperties)
    {
        var text = new StringWriter(CultureInfo.InvariantCulture);
        using (var w = new JsonTextWriter(text) { Formatting = Formatting.Indented, Culture = CultureInfo.InvariantCulture })
        {
            w.WriteStartObject();
            w.WritePropertyName("schema");
            w.WriteValue(Schema);
            writeProperties(w);
            w.WriteEndObject();
        }
        return text.ToString();
    }

    // The settings of a GameModeSpec, pulled into their limits, and the first problem or "". A missing setting comes
    // from fallback; without one it is a problem.
    private static GameModeValues ReadValues(JObject spec, GameModeValues? fallback, out string problem)
    {
        var reader = new SpecReader(mayBeMissing: fallback != null);
        var values = GameModeSettings.All.Aggregate(fallback ?? new GameModeValues(), (v, setting) => setting.Read(reader, spec, v));
        problem = reader.Problem ?? "";
        return DifficultyRules.Clamp(values);
    }
}
