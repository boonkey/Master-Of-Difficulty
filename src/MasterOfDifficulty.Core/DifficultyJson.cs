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
        if (ParseObject(json) is not { } root || !LooksLikeAnExport(root["GameModeSpec"]))
        {
            return false;
        }
        var values = ReadValues(root, fallback, out var problem);
        if (problem.Length > 0)
        {
            return false;
        }
        var imported = NameIn(root);
        name = imported.Length == 0 ? unnamed : imported;
        d = DifficultyIn(root, values);
        return true;
    }

    // A switch that is missing counts as on. Only an export can lack one: FileRules refuses such a file.
    private static Difficulty DifficultyIn(JObject root, GameModeValues values) =>
        new(Flag(root, "droughtEnabled") ?? true, Flag(root, "badtideEnabled") ?? true, values);

    private static bool LooksLikeAnExport(JToken? spec) =>
        spec is JObject
        && spec["StartingAdults"] is JValue { Type: JTokenType.Integer or JTokenType.Float }
        && spec["TemperateWeatherDuration"] is JObject;

    // What is wrong with a file before its settings are read. The first rule that is broken is the one reported.
    private static readonly (string Problem, Func<JObject, bool> IsBroken)[] FileRules =
    {
        ("unknown or missing schema", root => !IsCurrentSchema(root["schema"])),
        ("missing name", root => NameIn(root).Length == 0),
        ("droughtEnabled or badtideEnabled is missing or not true/false",
            root => Flag(root, "droughtEnabled") is null || Flag(root, "badtideEnabled") is null),
        ("missing GameModeSpec", root => root["GameModeSpec"] is not JObject),
    };

    public static bool TryReadFile(string id, string json, out CustomDifficulty c, out string problem)
    {
        c = null!;
        var root = ParseObject(json);
        problem = root == null ? "not a JSON object" : FileRules.FirstOrDefault(rule => rule.IsBroken(root)).Problem ?? "";
        if (problem.Length > 0)
        {
            return false;
        }
        var values = ReadValues(root!, null, out problem);
        c = new CustomDifficulty(id, NameIn(root!), DifficultyIn(root!, values));
        return problem.Length == 0;
    }

    // Null when the text is not exactly one JSON object.
    private static JObject? ParseObject(string json)
    {
        try
        {
            using var text = new StringReader(json);
            using var reader = new JsonTextReader(text) { DateParseHandling = DateParseHandling.None };
            var token = JToken.ReadFrom(reader);
            return OnlyCommentsFollow(reader) ? token as JObject : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool OnlyCommentsFollow(JsonReader reader)
    {
        while (reader.Read())
        {
            if (reader.TokenType != JsonToken.Comment)
            {
                return false;
            }
        }
        return true;
    }

    // As it would be stored; "" when there is none.
    private static string NameIn(JObject root) =>
        root["name"] is JValue { Type: JTokenType.String, Value: string name } ? Names.Clean(name) : "";

    private static bool? Flag(JObject root, string key) =>
        root[key] is JValue { Type: JTokenType.Boolean, Value: bool value } ? value : null;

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

    // The settings in GameModeSpec, pulled into their limits, and the first problem or "". A missing setting comes
    // from fallback; without one it is a problem.
    private static GameModeValues ReadValues(JObject root, GameModeValues? fallback, out string problem)
    {
        var spec = (JObject)root["GameModeSpec"]!;
        var reader = new SpecReader(mayBeMissing: fallback != null);
        var values = GameModeSettings.All.Aggregate(fallback ?? new GameModeValues(), (v, setting) => setting.Read(reader, spec, v));
        problem = reader.Problem ?? "";
        return DifficultyRules.Clamp(values);
    }
}
